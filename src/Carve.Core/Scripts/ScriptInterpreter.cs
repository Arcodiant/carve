using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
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
    /// The longest string (in characters) and list (in items) a run may build: past it the line is refused and nothing is
    /// kept (the person's ruling, 2026-11-29: "cap value size").
    /// </summary>
    public const int ValueCap = 1_000_000;

    /// <summary>
    /// The longest JSON one tool argument is given (the person's ruling on RV-116 F3, 2026-11-30: raised to hold any mesh the
    /// caps allow). The largest is a list of ValueCap vertices of three 24-character numbers, 80,000,000 characters.
    /// </summary>
    public const int JsonCap = 100_000_000;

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
    private sealed record PartValue(PartStatement Part, V[] Arguments) : V; // the reader lets it reach only a let and place's part:

    // A value as a part argument: equal by value is equal in text, so no raw text and no -0, and a string in Quoted's fixed
    // escaping. A value the key cannot hold exactly is refused at the part call (RV-157 L1, L2).
    private static V Canonical(V v, ScriptNode at, string what) => v switch
    {
        Num n when !double.IsFinite(n.D) => throw Fail(at, $"{what} is not a finite number"),
        Num n => new Num(n.D == 0 ? 0 : n.D, null),
        Str s => new Str(s.S, Quoted(s.S, at, what)),
        List l => new List(l.Items.Select(x => Canonical(x, at, what)).ToArray()),
        Obj o => new Obj(o.Fields.Select(f => (f.Key, (string?)Quoted(f.Key, at, what), Canonical(f.Value, at, what))).ToArray()),
        _ => v,
    };

    // A string's JSON in the key (D-8): '"' and '\' after a '\', each character below U+0020 as \u00xx in lower-case hex,
    // every other character as itself. A lone surrogate has no UTF-8, so it is refused rather than collapsed.
    private static string Quoted(string s, ScriptNode at, string what)
    {
        var json = new StringBuilder(s.Length + 2).Append('"');
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                json.Append(c).Append(s[++i]);
            else if (char.IsSurrogate(c))
                throw Fail(at, $"{what} holds a string with a lone surrogate (\\u{(int)c:x4}), which a part's key cannot hold");
            else if (c is '"' or '\\')
                json.Append('\\').Append(c);
            else if (c < ' ')
                json.Append($"\\u{(int)c:x4}");
            else
                json.Append(c);
        }
        return json.Append('"').ToString();
    }

    private static readonly Bool True = new(true), False = new(false);
    private static readonly Null TheNull = new();

    private static string A(V v) => v switch
    {
        Num => "a number", Str => "a string", Bool => "a bool", Null => "null", List => "a list", _ => "an object",
    };

    private static readonly JsonSerializerOptions Compact = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    // The value's JSON as a tool receives it: raw text where there is one, ", " and ": " between items as ScriptReader.Read writes them.
    private static string Json(V v)
    {
        var json = new StringBuilder();
        Write(v, json, 0);
        return json.ToString();
    }

    private static readonly string Cap = ValueCap.ToString("N0", CultureInfo.InvariantCulture);
    private static readonly string JsonCapText = JsonCap.ToString("N0", CultureInfo.InvariantCulture);

    // False once the JSON nests past MaxDepth (where a tool's JSON reader stops) or passes JsonCap characters, so a list
    // that holds itself many times over (l = [l, l]) stops early rather than filling memory.
    private static bool Write(V v, StringBuilder json, int depth)
    {
        switch (v)
        {
            case List or Obj when depth == MaxDepth:
                return false;
            case List l:
                json.Append('[');
                for (var i = 0; i < l.Items.Length; i++)
                    if (!Write(l.Items[i], i == 0 ? json : json.Append(", "), depth + 1))
                        return false;
                json.Append(']');
                break;
            case Obj o:
                json.Append('{');
                for (var i = 0; i < o.Fields.Length; i++)
                {
                    var (key, raw, value) = o.Fields[i];
                    if (i > 0)
                        json.Append(", ");
                    if (!Write(value, json.Append(raw ?? JsonSerializer.Serialize(key, Compact)).Append(": "), depth + 1))
                        return false;
                }
                json.Append('}');
                break;
            case Num n: json.Append(n.Raw ?? n.D.ToString("R", CultureInfo.InvariantCulture)); break;
            case Str s: json.Append(s.Raw ?? JsonSerializer.Serialize(s.S, Compact)); break;
            case Bool b: json.Append(b.B ? "true" : "false"); break;
            default: json.Append("null"); break;
        }
        return json.Length <= JsonCap;
    }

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

    // A part's body runs in a Runner of its own, against the host its placement gives, sharing the fns and parts of the run.
    private sealed class Runner(IScriptHost host, IReadOnlyDictionary<string, JsonElement> parameters, ScriptSteps steps, Runner? outer = null)
    {
        private readonly Dictionary<string, FnStatement> fns = outer?.fns ?? new(StringComparer.Ordinal);
        private readonly Dictionary<string, PartStatement> parts = outer?.parts ?? new(StringComparer.Ordinal);
        private readonly Dictionary<PartStatement, IncrementalHash> prefixes = outer?.prefixes ?? new(ReferenceEqualityComparer.Instance);
        private int depth;

        private static readonly string Budget = StepBudget.ToString("N0", CultureInfo.InvariantCulture);

        private void Step(ScriptNode at)
        {
            if (++steps.Taken > StepBudget)
                throw Fail(at, $"the script passed its budget of {Budget} steps");
            // A backstop: a stack overflow cannot be caught, so a run that nears the end of its stack is refused at the line.
            if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
                throw Fail(at, "the script nests too deep for the interpreter's stack");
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
                    // An else-if chain is walked in a loop, so its length never reaches the stack.
                    while (true)
                    {
                        if (Condition(Eval(i.Condition, vars), i.Condition, "an if's condition"))
                        {
                            Block(i.Then, vars);
                            break;
                        }
                        if (i.Else is not [IfStatement next])
                        {
                            Block(i.Else, vars);
                            break;
                        }
                        Step(next);
                        i = next;
                    }
                    break;
                case FnStatement fn:
                    fns[fn.Name] = fn;
                    break;
                case PartStatement part:
                    parts[part.Name] = part;
                    break;
                case PlaceStatement place:
                    Place(place, vars);
                    break;
            }
        }

        private void Place(PlaceStatement place, Dictionary<string, V> vars)
        {
            PartValue? part = null;
            var arguments = new List<(string, JsonElement)>();
            foreach (var (name, value) in place.Arguments)
                if (name == "part")
                    part = (PartValue)Eval(value, vars);
                else
                    arguments.Add((name, Argument(Eval(value, vars), value, $"the value of '{name}'")));
            var declared = part!.Part.Parameters;
            var given = part.Arguments.Select((v, i) => Argument(v, place, $"the argument '{declared[i].Name}' of '{part.Part.Name}'")).ToArray();
            // A part's declarations are fixed once it is declared (fns and parts stand at the top level, never redeclared), so
            // the run hashes them once per part and each place only its arguments (RV-157 L3).
            if (!prefixes.TryGetValue(part.Part, out var prefix))
                prefixes[part.Part] = prefix = ScriptPartKey.Prefix(part.Part, fns, parts);
            var key = ScriptPartKey.Key(prefix, given.Select(g => g.GetRawText()).ToArray());
            Failure? failed = null;
            var placing = true;
            ScriptRunError? Build(IScriptHost bodyHost)
            {
                // A failure after Place returned would reach no one (RV-157 L5).
                if (!placing)
                    throw new InvalidOperationException("a part's Build is called only inside the host's Place");
                var local = new Dictionary<string, V>(StringComparer.Ordinal);
                for (var i = 0; i < declared.Count; i++)
                    local[declared[i].Name] = part.Arguments[i];
                try
                {
                    new Runner(bodyHost, parameters, steps, this).Block(part.Part.Body, local);
                    return null;
                }
                catch (Failure f)
                {
                    failed = f;
                    return f.Error;
                }
            }
            string? error;
            try
            {
                error = host.Place(new ScriptPlacement(part.Part.Name, given, key, arguments, place.Line, Build));
            }
            finally
            {
                placing = false;
            }
            if (failed is not null)
                throw failed;
            if (error is not null)
                throw Fail(place, error);
        }

        private static JsonElement Argument(V value, ScriptNode at, string what)
        {
            var json = new StringBuilder();
            if (!Write(value, json, 0))
                throw Fail(at, $"{what} is past what a tool is given: its JSON would nest more than {MaxDepth} deep or be longer than {JsonCapText} characters");
            using var document = JsonDocument.Parse(json.ToString());
            return document.RootElement.Clone();
        }

        private V Tool(ToolCall call, Dictionary<string, V> vars)
        {
            if (depth > 0)
                throw Fail(call, $"a fn may not call a tool, and '{call.Tool}' is one");
            var arguments = new List<(string, JsonElement)>();
            foreach (var (name, value) in call.Arguments)
                arguments.Add((name, Argument(Eval(value, vars), value, $"the value of '{name}'")));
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
                case NumberLiteral n: return new Num(n.Value, n.Raw);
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
                case PartCall pc:
                    var part = parts[pc.Part];
                    var args = new V[part.Parameters.Count];
                    for (var i = 0; i < args.Length; i++)
                        args[i] = Canonical(Eval(i < pc.Arguments.Count ? pc.Arguments[i] : part.Parameters[i].Default!, vars), pc,
                            $"the argument '{part.Parameters[i].Name}' of '{part.Name}'");
                    return new PartValue(part, args);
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

        // A left-deep chain (1 + 1 + ... + 1) is walked in a loop from its leftmost operand, so its length never reaches the stack.
        private V Binary(BinaryExpression b, Dictionary<string, V> vars)
        {
            var spine = new Stack<BinaryExpression>([b]);
            var leftmost = b.Left;
            while (leftmost is BinaryExpression inner)
            {
                Step(inner);
                spine.Push(inner);
                leftmost = inner.Left;
            }
            var l = Eval(leftmost, vars);
            while (spine.TryPop(out var x))
                l = Binary(x, l, vars);
            return l;
        }

        private V Binary(BinaryExpression b, V l, Dictionary<string, V> vars)
        {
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
                    Capped(ls.S.Length + rs.S.Length, b, "string", "characters");
                    return new Str(ls.S + rs.S, null);
                case "+" when l is List ll && r is List rl:
                    Capped(ll.Items.Length + rl.Items.Length, b, "list", "items");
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
                    if (args[0] is not List list)
                        throw Fail(c, $"push takes a list first, not {A(args[0])}");
                    Capped(list.Items.Length + 1, c, "list", "items");
                    return new List([.. list.Items, args[1]]);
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

        private static void Capped(int length, ScriptNode at, string what, string unit)
        {
            if (length > ValueCap)
                throw Fail(at, $"the {what} would be {length.ToString("N0", CultureInfo.InvariantCulture)} {unit} long, past the cap of {Cap} {unit}");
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
