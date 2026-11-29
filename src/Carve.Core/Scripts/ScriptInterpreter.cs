using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Carve.Core.Scripts;

/// <summary>
/// Runs a <see cref="ScriptProgram"/> (D-8, <i>The language</i>) against an <see cref="IScriptHost"/>, deterministically: the same
/// program, params and host answers make the same calls with the same argument text. Values are immutable numbers (doubles that keep
/// a literal's raw text until arithmetic touches them), strings, bools, null, lists and objects. The reader has already checked
/// scope, arity and where a tool call may stand; what is left (types, fields, the budget, depth) is checked here, by line.
/// </summary>
public static class ScriptInterpreter
{
    /// <summary>The fixed step budget of a run (the person's ruling of 2026-11-28): one statement executed or one expression node evaluated is one step.</summary>
    public const int StepBudget = 1_000_000;

    /// <summary>How deep fn calls may nest; the call past it is refused.</summary>
    public const int MaxDepth = 64;

    /// <summary>
    /// Runs <paramref name="program"/>. <paramref name="parameters"/> overrides params by name; an unknown name, or a value whose
    /// type is not its default's, is refused before anything runs. Gives the first error (null when the run finished) and the steps taken.
    /// </summary>
    public static (ScriptRunError? Error, int Steps) Run(ScriptProgram program, IReadOnlyDictionary<string, JsonElement> parameters, IScriptHost host) =>
        Run(program, parameters, host, new ScriptSteps());

    /// <summary>
    /// As <see cref="Run(ScriptProgram, IReadOnlyDictionary{string, JsonElement}, IScriptHost)"/>, counting against <paramref name="steps"/>,
    /// which a host shares with the runs it starts (a nested run_script) so the budget is the whole run's. Gives the steps taken by all of them so far.
    /// </summary>
    public static (ScriptRunError? Error, int Steps) Run(ScriptProgram program, IReadOnlyDictionary<string, JsonElement> parameters, IScriptHost host, ScriptSteps steps)
    {
        if (Refuse(program, parameters) is { } refused)
            return (refused, steps.Taken);
        var runner = new Runner(host, parameters, steps);
        try
        {
            runner.Block(program.Statements, new Dictionary<string, V>(StringComparer.Ordinal));
            return (null, steps.Taken);
        }
        catch (Failure f)
        {
            return (f.Error, steps.Taken);
        }
    }

    private static ScriptRunError? Refuse(ScriptProgram program, IReadOnlyDictionary<string, JsonElement> parameters)
    {
        var declared = program.Statements.OfType<ParamStatement>().ToDictionary(p => p.Name, StringComparer.Ordinal);
        foreach (var name in parameters.Keys.Order(StringComparer.Ordinal))
        {
            if (!declared.TryGetValue(name, out var p))
                return new ScriptRunError(0, declared.Count == 0
                    ? $"the script has no params, so '{name}' is not one"
                    : $"the script has no param '{name}'; its params are {string.Join(", ", declared.Keys)}");
            var want = p.Value switch { NumberLiteral => "a number", StringLiteral => "a string", _ => "a bool" };
            var given = Kind(parameters[name].ValueKind);
            if (given != want)
                return new ScriptRunError(p.Line, $"the param '{name}' is {want}, and the value given is {given}");
        }
        return null;
    }

    private static string Kind(JsonValueKind k) => k switch
    {
        JsonValueKind.Number => "a number",
        JsonValueKind.String => "a string",
        JsonValueKind.True or JsonValueKind.False => "a bool",
        JsonValueKind.Array => "a list",
        JsonValueKind.Object => "an object",
        _ => "null",
    };

    // ---- Values. Raw is a literal's text (or a JSON result's), kept so it reaches a tool as written; null once computed.

    private abstract record V;
    private sealed record Num(double D, string? Raw) : V;
    private sealed record Str(string S, string? Raw) : V;
    private sealed record Bool(bool B) : V;
    private sealed record Null : V;
    private sealed record List(V[] Items) : V;
    private sealed record Obj((string Key, string? KeyRaw, V Value)[] Fields) : V;

    private static readonly Bool True = new(true), False = new(false);
    private static readonly Null TheNull = new();

    private static string A(V v) => v switch
    {
        Num => "a number", Str => "a string", Bool => "a bool", Null => "null", List => "a list", _ => "an object",
    };

    private static readonly JsonSerializerOptions Compact = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    // The value's JSON as a tool receives it: raw text where there is one, ", " and ": " between items as ScriptReader.Read writes them.
    private static string Json(V v) => v switch
    {
        Num n => n.Raw ?? n.D.ToString("R", CultureInfo.InvariantCulture),
        Str s => s.Raw ?? JsonSerializer.Serialize(s.S, Compact),
        Bool b => b.B ? "true" : "false",
        Null => "null",
        List l => "[" + string.Join(", ", l.Items.Select(Json)) + "]",
        Obj o => "{" + string.Join(", ", o.Fields.Select(f => (f.KeyRaw ?? JsonSerializer.Serialize(f.Key, Compact)) + ": " + Json(f.Value))) + "}",
        _ => throw new InvalidOperationException(),
    };

    private static V FromJson(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.Number => new Num(double.Parse(e.GetRawText(), NumberStyles.Float, CultureInfo.InvariantCulture), e.GetRawText()),
        JsonValueKind.String => new Str(e.GetString()!, e.GetRawText()),
        JsonValueKind.True => True,
        JsonValueKind.False => False,
        JsonValueKind.Array => new List(e.EnumerateArray().Select(FromJson).ToArray()),
        JsonValueKind.Object => new Obj(e.EnumerateObject().Select(p => (p.Name, (string?)null, FromJson(p.Value))).ToArray()),
        _ => TheNull,
    };

    private sealed class Failure(ScriptRunError error) : Exception(error.ToString())
    {
        public ScriptRunError Error { get; } = error;
    }

    private static Failure Fail(ScriptNode at, string message) => new(new ScriptRunError(at.Line, message));

    private sealed class Runner(IScriptHost host, IReadOnlyDictionary<string, JsonElement> parameters, ScriptSteps steps)
    {
        private readonly Dictionary<string, FnStatement> fns = new(StringComparer.Ordinal);
        private int depth;

        private static readonly string Budget = StepBudget.ToString("N0", CultureInfo.InvariantCulture);

        private void Step(ScriptNode at)
        {
            if (++steps.Taken > StepBudget)
                throw Fail(at, $"the script passed its budget of {Budget} steps");
        }

        // A block's lets live until its end; the reader has refused shadowing, so one dictionary per fn call is enough.
        // A fn's body is the one block that gives a value: its return, evaluated while the body's lets are still alive.
        public V? Block(IReadOnlyList<SyntaxStatement> statements, Dictionary<string, V> vars, ScriptExpression? result = null)
        {
            var declared = new List<string>();
            foreach (var s in statements)
                Exec(s, vars, declared);
            var value = result is null ? null : Eval(result, vars);
            foreach (var name in declared)
                vars.Remove(name);
            return value;
        }

        private void Exec(SyntaxStatement s, Dictionary<string, V> vars, List<string> declared)
        {
            Step(s);
            switch (s)
            {
                case ParamStatement p:
                    vars[p.Name] = parameters.TryGetValue(p.Name, out var given) ? FromJson(given) : Eval(p.Value, vars);
                    declared.Add(p.Name);
                    break;
                case LetStatement { Value: ToolCall call } l:
                    Step(call);
                    vars[l.Name] = Tool(call, vars);
                    declared.Add(l.Name);
                    break;
                case LetStatement l:
                    vars[l.Name] = Eval(l.Value, vars);
                    declared.Add(l.Name);
                    break;
                case AssignStatement a:
                    vars[a.Name] = Eval(a.Value, vars);
                    break;
                case ToolStatement t:
                    Tool(t.Call, vars);
                    break;
                case ForStatement f:
                    var from = Whole(Eval(f.From, vars), f.From, "a for's start");
                    var to = Whole(Eval(f.To, vars), f.To, "a for's end");
                    // Each pass is a step too, so an empty body cannot loop past the budget for free.
                    for (var i = from; i < to; i++)
                    {
                        Step(f);
                        vars[f.Variable] = new Num(i, null);
                        Block(f.Body, vars);
                    }
                    vars.Remove(f.Variable);
                    break;
                case IfStatement i:
                    Block(Condition(Eval(i.Condition, vars), i.Condition, "an if's condition") ? i.Then : i.Else, vars);
                    break;
                case FnStatement fn:
                    fns[fn.Name] = fn;
                    break;
            }
        }

        private V Tool(ToolCall call, Dictionary<string, V> vars)
        {
            if (depth > 0)
                throw Fail(call, $"a fn may not call a tool, and '{call.Tool}' is one");
            var arguments = new List<(string, JsonElement)>();
            foreach (var (name, value) in call.Arguments)
            {
                using var document = JsonDocument.Parse(Json(Eval(value, vars)));
                arguments.Add((name, document.RootElement.Clone()));
            }
            var answer = host.Call(new ScriptStatement(call.Tool, arguments, call.Line));
            if (answer.Error is not null)
                throw Fail(call, answer.Error);
            return FromJson(answer.Result);
        }

        private V Eval(ScriptExpression e, Dictionary<string, V> vars)
        {
            Step(e);
            switch (e)
            {
                case NumberLiteral n: return new Num(double.Parse(n.Raw, NumberStyles.Float, CultureInfo.InvariantCulture), n.Raw);
                case StringLiteral s: return new Str(s.Value, s.Raw);
                case BoolLiteral b: return b.Value ? True : False;
                case NullLiteral: return TheNull;
                case ListExpression l: return new List(l.Items.Select(x => Eval(x, vars)).ToArray());
                case ObjectExpression o: return new Obj(o.Fields.Select(f => (f.Key.Value, (string?)f.Key.Raw, Eval(f.Value, vars))).ToArray());
                case NameExpression n: return vars[n.Name];
                case FieldExpression f: return Field(Eval(f.Target, vars), f);
                case IndexExpression x:
                    var target = Eval(x.Target, vars);
                    var index = Eval(x.Index, vars);
                    if (target is not List list)
                        throw Fail(x, $"only a list is indexed, not {A(target)}");
                    var at = Whole(index, x.Index, "an index");
                    if (at < 0 || at >= list.Items.Length)
                        throw Fail(x, $"index {Json(index)} is outside a list of {list.Items.Length}");
                    return list.Items[(int)at];
                case CallExpression c: return Call(c, c.Arguments.Select(a => Eval(a, vars)).ToArray());
                case UnaryExpression { Operator: "not" } u: return Condition(Eval(u.Operand, vars), u, "'not'") ? False : True;
                case UnaryExpression u:
                    var operand = Eval(u.Operand, vars);
                    return operand is Num m ? Finite(-m.D, u, $"-{Json(m)}") : throw Fail(u, $"'-' takes a number, not {A(operand)}");
                case BinaryExpression b: return Binary(b, vars);
                default: throw Fail(e, "a tool call stands only as a statement or as a let's whole value");
            }
        }

        private static V Field(V target, FieldExpression f)
        {
            if (target is not Obj o)
                throw Fail(f, $"only an object has fields, not {A(target)}, so it has no '{f.Field}'");
            var found = o.Fields.Where(x => x.Key == f.Field).ToArray();
            return found.Length switch
            {
                1 => found[0].Value,
                0 => throw Fail(f, o.Fields.Length == 0
                    ? $"the object has no field '{f.Field}'; it has no fields"
                    : $"the object has no field '{f.Field}'; its fields are {string.Join(", ", o.Fields.Select(x => x.Key))}"),
                _ => throw Fail(f, $"the object has the field '{f.Field}' {found.Length} times"),
            };
        }

        private V Binary(BinaryExpression b, Dictionary<string, V> vars)
        {
            var l = Eval(b.Left, vars);
            if (b.Operator is "and" or "or")
            {
                // Short-circuit: the right side is not evaluated (nor its steps taken) once the left decides.
                if (l is not Bool lb)
                    throw Fail(b, $"'{b.Operator}' takes two bools, and its left side is {A(l)}");
                if (lb.B == (b.Operator == "or"))
                    return lb;
                var right = Eval(b.Right, vars);
                return right is Bool ? right : throw Fail(b, $"'{b.Operator}' takes two bools, not a bool and {A(right)}");
            }
            var r = Eval(b.Right, vars);
            var both = $"{A(l)} and {A(r)}";
            switch (b.Operator)
            {
                case "==" or "!=":
                    if (l.GetType() != r.GetType() || l is List or Obj)
                        throw Fail(b, $"'{b.Operator}' compares two numbers, strings, bools or nulls, not {both}");
                    var equal = (l, r) switch
                    {
                        (Num x, Num y) => x.D == y.D,
                        (Str x, Str y) => x.S == y.S,
                        (Bool x, Bool y) => x.B == y.B,
                        _ => true,
                    };
                    return equal == (b.Operator == "==") ? True : False;
                case "+" when l is Str ls && r is Str rs:
                    return new Str(ls.S + rs.S, null);
                case "+" when l is List ll && r is List rl:
                    return new List([.. ll.Items, .. rl.Items]);
                case "+" when l is not Num || r is not Num:
                    throw Fail(b, $"'+' takes two numbers, two strings or two lists, not {both}");
            }
            if (l is not Num ln || r is not Num rn)
                throw Fail(b, $"'{b.Operator}' takes two numbers, not {both}");
            double p = ln.D, q = rn.D;
            switch (b.Operator)
            {
                case "<": return p < q ? True : False;
                case "<=": return p <= q ? True : False;
                case ">": return p > q ? True : False;
                case ">=": return p >= q ? True : False;
            }
            if (b.Operator is "/" or "%" && q == 0)
                throw Fail(b, $"division by zero ({Json(l)} {b.Operator} {Json(r)})");
            var value = b.Operator switch { "+" => p + q, "-" => p - q, "*" => p * q, "/" => p / q, _ => p % q };
            return Finite(value, b, $"{Json(l)} {b.Operator} {Json(r)}");
        }

        private V Call(CallExpression c, V[] args)
        {
            if (fns.TryGetValue(c.Function, out var fn))
            {
                if (depth == MaxDepth)
                    throw Fail(c, $"the call to '{c.Function}' would nest fn calls past the depth of {MaxDepth}");
                // A fn sees only its arguments (the reader has refused any other name inside it).
                var local = new Dictionary<string, V>(StringComparer.Ordinal);
                for (var i = 0; i < args.Length; i++)
                    local[fn.Parameters[i]] = args[i];
                depth++;
                var result = Block(fn.Body, local, fn.Return)!;
                depth--;
                return result;
            }
            switch (c.Function)
            {
                case "pi": return new Num(Math.PI, null);
                case "len":
                    return args[0] switch
                    {
                        List l => new Num(l.Items.Length, null),
                        Str s => new Num(s.S.Length, null),
                        var v => throw Fail(c, $"len takes a list or a string, not {A(v)}"),
                    };
                case "str":
                    return args[0] switch
                    {
                        Num m => new Str(m.D.ToString("R", CultureInfo.InvariantCulture), null),
                        Bool t => new Str(t.B ? "true" : "false", null),
                        Str same => same,
                        var v => throw Fail(c, $"str takes a number, a string or a bool, not {A(v)}"),
                    };
                case "push":
                    return args[0] is List list ? new List([.. list.Items, args[1]]) : throw Fail(c, $"push takes a list first, not {A(args[0])}");
                case "min" or "max":
                    if (args[0] is not Num a || args[1] is not Num b)
                        throw Fail(c, $"{c.Function} takes two numbers, not {A(args[0])} and {A(args[1])}");
                    return Finite(c.Function == "min" ? Math.Min(a.D, b.D) : Math.Max(a.D, b.D), c, $"{c.Function}({Json(a)}, {Json(b)})");
            }
            if (args[0] is not Num n)
                throw Fail(c, $"{c.Function} takes a number, not {A(args[0])}");
            var value = c.Function switch
            {
                "sin" => Math.Sin(n.D),
                "cos" => Math.Cos(n.D),
                "sqrt" => Math.Sqrt(n.D),
                "floor" => Math.Floor(n.D),
                "round" => Math.Round(n.D, MidpointRounding.AwayFromZero),
                "abs" => Math.Abs(n.D),
                _ => throw Fail(c, $"'{c.Function}' is no fn or built-in"),
            };
            return Finite(value, c, $"{c.Function}({Json(n)})");
        }

        private static Num Finite(double value, ScriptNode at, string what) =>
            double.IsFinite(value) ? new Num(value, null) : throw Fail(at, $"{what} is not a finite number");

        private static double Whole(V v, ScriptNode at, string what)
        {
            if (v is not Num n)
                throw Fail(at, $"{what} must be a number, not {A(v)}");
            if (!double.IsFinite(n.D) || Math.Floor(n.D) != n.D)
                throw Fail(at, $"{what} must be a whole number, not {Json(v)}");
            return n.D;
        }

        private static bool Condition(V v, ScriptNode at, string what) =>
            v is Bool b ? b.B : throw Fail(at, $"{what} must be a bool, not {A(v)}");
    }
}
