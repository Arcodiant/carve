using System.Text;
using System.Text.Json;

namespace Carve.Core.Scripts;

/// <summary>
/// Reads a <c>.carvescript</c> (D-8, <i>The language</i>, whose grammar and precedence table are written there) into a
/// <see cref="ScriptProgram"/>, every node with its line and column. M-34's statement format is the language's subset of
/// tool calls whose values are JSON. A UTF-8 BOM is skipped; CRLF and LF both read. The first error stops the read.
/// </summary>
public static class ScriptReader
{
    /// <summary>The words no name may be.</summary>
    public static readonly IReadOnlySet<string> Reserved = new HashSet<string>(StringComparer.Ordinal)
        { "let", "param", "for", "in", "if", "else", "fn", "return", "true", "false", "null", "and", "or", "not", "part" };

    /// <summary>The built-in functions and how many positional arguments each takes. No name may be one of them.</summary>
    public static readonly IReadOnlyDictionary<string, int> Builtins = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["len"] = 1, ["sin"] = 1, ["cos"] = 1, ["sqrt"] = 1, ["floor"] = 1, ["round"] = 1, ["abs"] = 1, ["str"] = 1,
        ["min"] = 2, ["max"] = 2, ["pi"] = 0, ["push"] = 2,
    };

    /// <summary>The tree, or the first error, by line and column; exactly one of the two is null. Empty or blank text is a script of no statements.</summary>
    public static (ScriptProgram? Program, ScriptError? Error) Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.StartsWith('﻿'))
            text = text[1..];
        try
        {
            return (new Parser(text).Script(), null);
        }
        catch (Refusal r)
        {
            return (null, r.Error);
        }
    }

    /// <summary>
    /// A script as M-34's flat statements, for a runner that takes only those: <see cref="Parse"/>, then every top-level
    /// statement must be a tool call whose values are JSON literals (each value's JSON rebuilt from the tree, numbers and strings as their raw text).
    /// </summary>
    public static (CarveScript? Script, ScriptError? Error) Read(string text)
    {
        var (program, error) = Parse(text);
        if (program is null)
            return (null, error);
        var statements = new List<ScriptStatement>();
        foreach (var statement in program.Statements)
        {
            if (statement is not ToolStatement { Call: var call })
                return (null, new ScriptError(statement.Line, statement.Column, $"Read takes only M-34's flat statements, tool calls whose values are JSON, not {Kind(statement)}"));
            var arguments = new List<(string, JsonElement)>();
            foreach (var (name, value) in call.Arguments)
            {
                ScriptExpression? bad = null;
                var json = Json(value, ref bad);
                if (json is null)
                    return (null, new ScriptError(bad!.Line, bad.Column, $"Read takes only M-34's flat statements, tool calls whose values are JSON, and the value of '{name}' is not"));
                using var document = JsonDocument.Parse(json);
                arguments.Add((name, document.RootElement.Clone()));
            }
            statements.Add(new ScriptStatement(call.Tool, arguments, call.Line));
        }
        return (new CarveScript(statements), null);
    }

    /// <summary>A tool, argument or variable name: <c>[a-z_][a-z0-9_]*</c>.</summary>
    public static bool IsName(string s) =>
        s.Length > 0 && (s[0] is (>= 'a' and <= 'z') or '_') && s.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_');

    private static string Kind(SyntaxStatement s) => s switch
    {
        ParamStatement => "a param",
        LetStatement => "a let",
        AssignStatement => "an assignment",
        ForStatement => "a for",
        IfStatement => "an if",
        PartStatement => "a part",
        PlaceStatement => "a place",
        _ => "a fn",
    };

    // The value's JSON text, or null with the first node that is not a JSON literal.
    private static string? Json(ScriptExpression e, ref ScriptExpression? bad)
    {
        switch (e)
        {
            case NumberLiteral n: return n.Raw;
            case StringLiteral s: return s.Raw;
            case BoolLiteral b: return b.Value ? "true" : "false";
            case NullLiteral: return "null";
            case ListExpression l:
                var items = new List<string>();
                foreach (var item in l.Items)
                    if (Json(item, ref bad) is { } j) items.Add(j);
                    else return null;
                return "[" + string.Join(", ", items) + "]";
            case ObjectExpression o:
                var fields = new List<string>();
                foreach (var (key, value) in o.Fields)
                    if (Json(value, ref bad) is { } j) fields.Add(key.Raw + ": " + j);
                    else return null;
                return "{" + string.Join(", ", fields) + "}";
            default:
                bad = e;
                return null;
        }
    }

    private sealed class Refusal(ScriptError error) : Exception(error.ToString())
    {
        public ScriptError Error { get; } = error;
    }

    // What a name stands for, and where. A fn's body has no parent: it does not see past itself.
    private sealed class Scope(Scope? parent)
    {
        public readonly Dictionary<string, string> Names = new(StringComparer.Ordinal);
        private readonly Scope? parent = parent;

        public string? Find(string name)
        {
            for (var s = this; s is not null; s = s.parent)
                if (s.Names.TryGetValue(name, out var kind))
                    return kind;
            return null;
        }
    }

    private sealed class Parser(string s)
    {
        private const int MaxDepth = 64; // as the JSON reader M-34 used: 64 nested lists read, 65 do not
        private readonly List<int> lineStarts = [0, .. s.Select((c, i) => (c, i)).Where(x => x.c == '\n').Select(x => x.i + 1)];
        private readonly Dictionary<string, int> fns = new(StringComparer.Ordinal);
        private readonly HashSet<string> parameters = new(StringComparer.Ordinal);
        private Scope scope = new(null);
        private readonly Dictionary<string, PartStatement> parts = new(StringComparer.Ordinal); // a part's body is empty while it is read
        private string? inFn, inPart;
        private bool paramsOpen = true;
        private int p, nest, depth;

        public ScriptProgram Script()
        {
            var statements = new List<SyntaxStatement>();
            Lines();
            while (p < s.Length)
            {
                statements.Add(Statement(top: true));
                Lines();
            }
            return new ScriptProgram(statements);
        }

        // ---- Statements

        private SyntaxStatement Statement(bool top)
        {
            var at = p;
            var (line, column) = Position(at);
            if (p >= s.Length || !IsWord(s[p]))
                throw Expected("a statement");
            var word = Word();
            if (word != "param")
                paramsOpen = false;
            if (word == "place")
            {
                Blank();
                if (At('('))
                    return Place(line, column);
            }
            switch (word)
            {
                case "param":
                {
                    if (!top || !paramsOpen)
                        throw Fail(at, "a param stands at the top of the script, before any other statement");
                    Blank();
                    var nameAt = p;
                    var name = Name("a name after 'param'");
                    ExpectAssign($"'=' after 'param {name}'");
                    var value = Literal($"the value of param '{name}'", $"param '{name}'");
                    Declare(name, "param", nameAt);
                    parameters.Add(name);
                    End($"'param {name}'", $"the value of param '{name}'");
                    return new ParamStatement(name, value, line, column);
                }
                case "let":
                {
                    Blank();
                    var nameAt = p;
                    var name = Name("a name after 'let'");
                    ExpectAssign($"'=' after 'let {name}'");
                    ScriptExpression value;
                    if (PartAhead())
                    {
                        var call = PartCall();
                        value = call;
                        Declare(name, "let holding a part", nameAt);
                        End($"'let {name}'", $"the ')' that ends '{call.Part}'");
                    }
                    else if (ToolAhead())
                    {
                        if (inFn is not null)
                            throw Fail(p, $"fn '{inFn}' calls a tool: a fn may not call one");
                        if (PeekWord() == "place")
                            throw Fail(p, "place is a statement, not a value: it stands on a line of its own");
                        var call = ToolCall();
                        value = call;
                        Declare(name, "let", nameAt);
                        End($"'let {name}'", $"the ')' that ends '{call.Tool}'");
                    }
                    else
                    {
                        value = Expression($"a value after 'let {name} ='");
                        Declare(name, "let", nameAt);
                        End($"'let {name}'", $"the value of '{name}'");
                    }
                    return new LetStatement(name, value, line, column);
                }
                case "for":
                {
                    Blank();
                    var nameAt = p;
                    var name = Name("a loop variable after 'for'");
                    Blank();
                    if (PeekWord() != "in")
                        throw Expected($"'in' after 'for {name}'");
                    p += 2;
                    Blank();
                    var from = Expression("the start of the range after 'in'");
                    Blank();
                    if (!At(".."))
                        throw Expected("'..' between the start and the end of the range");
                    p += 2;
                    Blank();
                    var to = Expression("the end of the range after '..'");
                    var body = Block("for", line, new Scope(scope), (name, nameAt));
                    End("the for", "the '}' that ends the for");
                    return new ForStatement(name, from, to, body, line, column);
                }
                case "if":
                {
                    var statement = If(line, column);
                    End("the if", "the '}' that ends the if");
                    return statement;
                }
                case "fn":
                    return Fn(at, top, line, column);
                case "part":
                    return Part(at, top, line, column);
                case "return":
                    throw Fail(at, inPart is not null
                        ? $"part '{inPart}' has no return: what its body builds is the part"
                        : "'return' stands only as the last statement of a fn");
                case "else":
                    throw Fail(at, "'else' stands only after the '}' of an if, on its line");
            }
            if (Reserved.Contains(word))
                throw Fail(at, $"'{word}' is a reserved word: expected a statement");
            if (!IsName(word))
                throw NotName(at, word, "a tool name");
            Blank();
            if (At('=') && !At("=="))
                return Assign(word, at, line, column);
            if (At('\n'))
                throw Fail(p, $"expected '(' on the line of the tool name '{word}': a statement may not break before its '('");
            if (!At('('))
                throw Expected($"'(' after the tool name '{word}'");
            if (parts.ContainsKey(word))
                throw Fail(at, $"'{word}' is a part, whose call is a part: place it with place(part: {word}(...), ...)");
            if (Callable(word) is { } what)
                throw Fail(at, $"'{word}' is {what}, whose result is a value: a statement may not be a bare value; name it with a let");
            if (inFn is not null)
                throw Fail(at, $"fn '{inFn}' calls the tool '{word}': a fn may not call one");
            p = at;
            var tool = ToolCall();
            End($"'{tool.Tool}'", $"the ')' that ends '{tool.Tool}'");
            return new ToolStatement(tool);
        }

        private AssignStatement Assign(string name, int at, int line, int column)
        {
            switch (scope.Find(name))
            {
                case null: throw Fail(at, $"'{name}' is not a let in scope here: only a let may be assigned");
                case "param": throw Fail(at, $"'{name}' is a param, which may not be reassigned");
                case "let": break;
                case "let holding a part": throw Fail(at, $"'{name}' holds a part, which may not be reassigned");
                case var kind: throw Fail(at, $"'{name}' is a {kind}, which may not be assigned: only a let may");
            }
            p++;
            Blank();
            if (ToolAhead())
                throw Fail(p, "a tool call's result is named by a new let, not assigned to one");
            var value = Expression($"a value after '{name} ='");
            End($"'{name} ='", $"the value of '{name}'");
            return new AssignStatement(name, value, line, column);
        }

        // An else-if chain is read in a loop and built from its end, so its length never reaches the stack.
        private IfStatement If(int line, int column)
        {
            var arms = new List<(ScriptExpression Condition, IReadOnlyList<SyntaxStatement> Then, int Line, int Column)>();
            IReadOnlyList<SyntaxStatement> otherwise = [];
            while (true)
            {
                Blank();
                var condition = Expression("a condition after 'if'");
                arms.Add((condition, Block("if", line, new Scope(scope)), line, column));
                Blank();
                if (PeekWord() != "else")
                    break;
                var elseAt = p;
                p += 4;
                Blank();
                if (PeekWord() != "if")
                {
                    otherwise = Block("else", Position(elseAt).Line, new Scope(scope));
                    break;
                }
                (line, column) = Position(p);
                p += 2;
            }
            for (var i = arms.Count - 1; i > 0; i--)
                otherwise = [new IfStatement(arms[i].Condition, arms[i].Then, otherwise, arms[i].Line, arms[i].Column)];
            return new IfStatement(arms[0].Condition, arms[0].Then, otherwise, arms[0].Line, arms[0].Column);
        }

        private FnStatement Fn(int at, bool top, int line, int column)
        {
            if (!top)
                throw Fail(at, "a fn stands at the top level of the script, not inside a block");
            Blank();
            var nameAt = p;
            var name = Name("a name after 'fn'");
            Unclaimed(name, nameAt);
            if (scope.Find(name) is { } held)
                throw Fail(nameAt, $"'{name}' is already a {held} in scope here");
            Blank();
            if (At('\n'))
                throw Fail(p, $"expected '(' on the line of 'fn {name}': a fn may not break before its '('");
            Expect('(', $"'(' after 'fn {name}'");
            nest++;
            var body = new Scope(null);
            var names = new List<string>();
            Gap();
            if (At(')'))
                p++;
            else
                while (true)
                {
                    Gap();
                    if (At(')') && names.Count > 0)
                        throw Fail(p, $"expected an argument name after ',' in 'fn {name}': a trailing comma is not allowed");
                    var argAt = p;
                    var arg = Name("an argument name");
                    if (names.Contains(arg))
                        throw Fail(argAt, $"the argument '{arg}' is named twice in 'fn {name}'");
                    Unclaimed(arg, argAt);
                    names.Add(arg);
                    body.Names[arg] = "fn argument";
                    Gap();
                    if (At(','))
                    {
                        p++;
                        continue;
                    }
                    Expect(')', $"',' or ')' after the argument '{arg}' of 'fn {name}'");
                    break;
                }
            nest--;
            fns[name] = names.Count; // before the body, so the fn may call itself

            var outer = scope;
            scope = body;
            inFn = name;
            OpenBlock($"fn '{name}'");
            var statements = new List<SyntaxStatement>();
            ScriptExpression result;
            while (true)
            {
                Lines();
                if (p >= s.Length)
                    throw Fail(p, $"expected '}}' to close fn '{name}', opened at line {line}, found the end of the file");
                if (At('}'))
                    throw Fail(p, $"expected 'return <value>' before the '}}' that ends fn '{name}': a fn ends in its return");
                if (PeekWord() == "return")
                {
                    p += 6;
                    Blank();
                    result = Expression("a value after 'return'");
                    End("'return'", "the value of 'return'");
                    Lines();
                    if (p >= s.Length)
                        throw Fail(p, $"expected '}}' to close fn '{name}', opened at line {line}, found the end of the file");
                    if (!At('}'))
                        throw Fail(p, $"expected the '}}' that ends fn '{name}': nothing may follow its return");
                    p++;
                    break;
                }
                statements.Add(Statement(top: false));
            }
            depth--;
            scope = outer;
            inFn = null;
            End($"fn '{name}'", $"the '}}' that ends fn '{name}'");
            return new FnStatement(name, names, statements, result, line, column);
        }

        // '{', a newline, the statements, '}' on a line of its own. The block's names live in its own scope.
        private List<SyntaxStatement> Block(string what, int line, Scope inner, (string Name, int At)? variable = null)
        {
            var outer = scope;
            scope = inner;
            if (variable is var (name, at))
                Declare(name, "loop variable", at);
            OpenBlock($"the {what}");
            var statements = new List<SyntaxStatement>();
            while (true)
            {
                Lines();
                if (p >= s.Length)
                    throw Fail(p, $"expected '}}' to close the {what} opened at line {line}, found the end of the file");
                if (At('}'))
                    break;
                statements.Add(Statement(top: false));
            }
            p++;
            depth--;
            scope = outer;
            return statements;
        }

        private void OpenBlock(string what)
        {
            Blank();
            Expect('{', $"'{{' to open the body of {what}");
            Enter();
            Blank();
            if (p < s.Length && s[p] != '\n')
                throw Expected($"a newline after the '{{' that opens {what}: its statements start on the next line");
        }

        // A param's value or a part parameter's default: a number, string or bool literal.
        private ScriptExpression Literal(string value, string of)
        {
            var at = p;
            var (line, column) = Position(at);
            if (At('"'))
                return String();
            if (p < s.Length && (char.IsAsciiDigit(s[p]) || (s[p] == '-' && p + 1 < s.Length && char.IsAsciiDigit(s[p + 1]))))
                return Number();
            if (PeekWord() is "true" or "false")
                return new BoolLiteral(Word() == "true", line, column);
            throw p < s.Length && StartsValue()
                ? Fail(at, $"{value} is a number, string or bool literal")
                : Expected($"a number, string or bool for {of}");
        }

        private PartStatement Part(int at, bool top, int line, int column)
        {
            if (!top)
                throw Fail(at, inPart is not null
                    ? $"a part stands at the top level of the script, not in the body of part '{inPart}'"
                    : "a part stands at the top level of the script, not inside a block");
            Blank();
            var nameAt = p;
            var name = Name("a name after 'part'");
            Unclaimed(name, nameAt);
            if (scope.Find(name) is { } held)
                throw Fail(nameAt, $"'{name}' is already a {held} in scope here");
            Blank();
            if (At('\n'))
                throw Fail(p, $"expected '(' on the line of 'part {name}': a part may not break before its '('");
            Expect('(', $"'(' after 'part {name}'");
            nest++;
            var body = new Scope(null);
            var parameters = new List<(string Name, ScriptExpression? Default)>();
            Gap();
            if (At(')'))
                p++;
            else
                while (true)
                {
                    Gap();
                    if (At(')') && parameters.Count > 0)
                        throw Fail(p, $"expected an argument name after ',' in 'part {name}': a trailing comma is not allowed");
                    var argAt = p;
                    var arg = Name("an argument name");
                    if (parameters.Any(x => x.Name == arg))
                        throw Fail(argAt, $"the argument '{arg}' is named twice in 'part {name}'");
                    Unclaimed(arg, argAt);
                    Blank();
                    ScriptExpression? fallback = null;
                    if (At('=') && !At("=="))
                    {
                        p++;
                        Blank();
                        fallback = Literal($"the default of '{arg}'", $"the default of '{arg}'");
                    }
                    else if (parameters.Count > 0 && parameters[^1].Default is not null)
                        throw Fail(argAt, $"the argument '{arg}' of 'part {name}' has no default, and follows '{parameters[^1].Name}', which has one: every argument with a default follows every one without");
                    parameters.Add((arg, fallback));
                    body.Names[arg] = "part argument";
                    Gap();
                    if (At(','))
                    {
                        p++;
                        continue;
                    }
                    Expect(')', $"',' or ')' after the argument '{arg}' of 'part {name}'");
                    break;
                }
            nest--;
            parts[name] = new PartStatement(name, parameters, [], line, column); // before the body, so a call of itself is refused by name

            inPart = name;
            var statements = Block($"part '{name}'", line, body);
            inPart = null;
            End($"part '{name}'", $"the '}}' that ends part '{name}'");
            return parts[name] = new PartStatement(name, parameters, statements, line, column);
        }

        private PlaceStatement Place(int line, int column)
        {
            if (inFn is not null)
                throw Fail(Offset(line, column), $"fn '{inFn}' places a part: a fn may not");
            p++;
            nest++;
            var arguments = new List<(string Name, ScriptExpression Value)>();
            Gap();
            if (At(')'))
                p++;
            else
                while (true)
                {
                    Gap();
                    if (At(')') && arguments.Count > 0)
                        throw Fail(p, "expected an argument name after ',' in 'place': a trailing comma is not allowed");
                    var at = p;
                    var name = Name("an argument name");
                    if (arguments.Any(a => a.Name == name))
                        throw Fail(at, $"the argument '{name}' is given twice in 'place'");
                    Gap();
                    Expect(':', $"':' after the argument name '{name}'");
                    Gap();
                    arguments.Add((name, name == "part" ? PlacedPart() : Expression($"a value for '{name}'")));
                    Gap();
                    if (At(','))
                    {
                        p++;
                        continue;
                    }
                    Expect(')', $"',' or ')' after the value of '{name}'");
                    break;
                }
            nest--;
            if (arguments.All(a => a.Name != "part"))
                throw Fail(Offset(line, column), "place takes part:, the part it places: place(part: name(...), ...)");
            End("'place'", "the ')' that ends 'place'");
            return new PlaceStatement(arguments, line, column);
        }

        // place's part: a part call, or the name of a let that holds one.
        private ScriptExpression PlacedPart()
        {
            if (PartAhead())
                return PartCall();
            var at = p;
            var (line, column) = Position(at);
            if (p < s.Length && IsWord(s[p]) && PeekWord() is { } word && scope.Find(word) == "let holding a part")
            {
                p += word.Length;
                return new NameExpression(word, line, column);
            }
            if (p >= s.Length || !StartsValue())
                throw Expected("a part for 'part'");
            throw Fail(at, "place's part: is a part call, part(...), or a let that holds one");
        }

        // At a name declared as a part, then '(' on this line.
        private bool PartAhead()
        {
            var word = PeekWord();
            if (word is null || !parts.ContainsKey(word))
                return false;
            var q = p + word.Length;
            while (q < s.Length && s[q] is ' ' or '\t' or '\r')
                q++;
            return q < s.Length && s[q] == '(';
        }

        private PartCall PartCall()
        {
            var at = p;
            var (line, column) = Position(at);
            var name = Word();
            if (inFn is not null)
                throw Fail(at, $"fn '{inFn}' calls the part '{name}': a fn may not");
            if (name == inPart)
                throw Fail(at, $"part '{name}' places itself: a part may not, directly or through others");
            Blank();
            p++;
            Enter();
            nest++;
            var arguments = Items(')', $"the call to '{name}'", () =>
            {
                if (NamedAhead())
                    throw Fail(p, $"'{name}' is a part, whose arguments are positional: a call may not name them");
                return Expression($"a value for '{name}'");
            });
            nest--;
            depth--;
            var part = parts[name];
            if (arguments.Count < part.Required || arguments.Count > part.Parameters.Count)
                throw Fail(at, part.Required == part.Parameters.Count
                    ? $"'{name}' takes {part.Required} argument{(part.Required == 1 ? "" : "s")}, and is given {arguments.Count}"
                    : $"'{name}' takes {part.Required} to {part.Parameters.Count} arguments, and is given {arguments.Count}");
            return new PartCall(name, arguments, line, column);
        }

        private ToolCall ToolCall()
        {
            var (line, column) = Position(p);
            var tool = Name("a tool name");
            Blank();
            if (At('\n'))
                throw Fail(p, $"expected '(' on the line of the tool name '{tool}': a statement may not break before its '('");
            Expect('(', $"'(' after the tool name '{tool}'");
            nest++;
            var arguments = new List<(string Name, ScriptExpression Value)>();
            Gap();
            if (At(')'))
                p++;
            else
                while (true)
                {
                    Gap();
                    if (At(')') && arguments.Count > 0)
                        throw Fail(p, $"expected an argument name after ',' in '{tool}': a trailing comma is not allowed");
                    var at = p;
                    var name = Name("an argument name");
                    // A reserved word may name an argument: 'name:' is unambiguous, and M-34 read it (ScriptWriterTests writes 'null: 1').
                    if (arguments.Any(a => a.Name == name))
                        throw Fail(at, $"the argument '{name}' is given twice in '{tool}'");
                    Gap();
                    Expect(':', $"':' after the argument name '{name}'");
                    Gap();
                    arguments.Add((name, Expression($"a value for '{name}'")));
                    Gap();
                    if (At(','))
                    {
                        p++;
                        continue;
                    }
                    Expect(')', $"',' or ')' after the value of '{name}'");
                    break;
                }
            nest--;
            return new ToolCall(tool, arguments, line, column);
        }

        // At a name, then '(' on this line, that is no fn or built-in: a tool call.
        private bool ToolAhead()
        {
            var q = p;
            while (q < s.Length && IsWord(s[q]))
                q++;
            var word = s[p..q];
            if (!IsName(word) || Reserved.Contains(word) || Callable(word) is not null)
                return false;
            while (q < s.Length && s[q] is ' ' or '\t' or '\r')
                q++;
            return q < s.Length && s[q] == '(';
        }

        // ---- Expressions, loosest first: or, and, not, comparison, + -, * / %, unary -, postfix . [], primary.

        private ScriptExpression Expression(string what)
        {
            if (p >= s.Length || !StartsValue())
                throw Expected(what);
            return Or();
        }

        private ScriptExpression Operand(string op, Func<ScriptExpression> next)
        {
            Gap();
            if (p >= s.Length || !StartsValue())
                throw Expected($"a value after '{op}'");
            return next();
        }

        private ScriptExpression Or() => LeftToRight(And, () => PeekWord() == "or" ? "or" : null);

        private ScriptExpression And() => LeftToRight(Not, () => PeekWord() == "and" ? "and" : null);

        /// <summary>One left-associative level: operands from <paramref name="next"/> joined by the operator <paramref name="ahead"/> sees, if any.</summary>
        private ScriptExpression LeftToRight(Func<ScriptExpression> next, Func<string?> ahead)
        {
            var left = next();
            while (true)
            {
                Gap();
                if (ahead() is not { } op)
                    return left;
                p += op.Length;
                left = new BinaryExpression(op, left, Operand(op, next), left.Line, left.Column);
            }
        }

        private ScriptExpression Not()
        {
            if (PeekWord() != "not")
                return Comparison();
            var (line, column) = Position(p);
            p += 3;
            Enter();
            var operand = Operand("not", Not);
            depth--;
            return new UnaryExpression("not", operand, line, column);
        }

        private ScriptExpression Comparison()
        {
            var left = Sum();
            Gap();
            if (ComparisonAhead() is not { } op)
                return left;
            p += op.Length;
            var result = new BinaryExpression(op, left, Operand(op, Sum), left.Line, left.Column);
            Gap();
            if (ComparisonAhead() is { } again)
                throw Fail(p, $"comparisons do not chain: '{again}' after '{op}'; join two comparisons with 'and'");
            return result;
        }

        private string? ComparisonAhead() =>
            new[] { "==", "!=", "<=", ">=", "<", ">" }.FirstOrDefault(At);

        private ScriptExpression Sum() => LeftToRight(Product, () => At('+') || At('-') ? s[p].ToString() : null);

        private ScriptExpression Product() => LeftToRight(Unary, () => At('*') || At('/') || At('%') ? s[p].ToString() : null);

        private ScriptExpression Unary()
        {
            if (!At('-') || (p + 1 < s.Length && char.IsAsciiDigit(s[p + 1])))
                return Postfix(Primary()); // '-' against a digit is the number's own sign, kept in its raw text
            var (line, column) = Position(p);
            p++;
            Enter();
            var operand = Operand("-", Unary);
            depth--;
            return new UnaryExpression("-", operand, line, column);
        }

        // Postfix stands against what it follows, with no space between.
        private ScriptExpression Postfix(ScriptExpression e)
        {
            while (true)
            {
                if (At('.') && p + 1 < s.Length && IsWord(s[p + 1]))
                {
                    p++;
                    var at = p;
                    var field = Name("a field name after '.'");
                    // 'part' may name a field: define_part's result has one, which nothing else reaches (RV-157 W1).
                    if (Reserved.Contains(field) && field != "part")
                        throw Fail(at, $"'{field}' is a reserved word, not a field name");
                    e = new FieldExpression(e, field, e.Line, e.Column);
                }
                else if (At('['))
                {
                    p++;
                    nest++;
                    Enter();
                    Gap();
                    var index = Expression("an index after '['");
                    Gap();
                    Expect(']', "']' after the index");
                    depth--;
                    nest--;
                    e = new IndexExpression(e, index, e.Line, e.Column);
                }
                else
                    return e;
            }
        }

        private ScriptExpression Primary()
        {
            var at = p;
            var (line, column) = Position(at);
            var c = s[p];
            if (char.IsAsciiDigit(c) || c == '-')
                return Number();
            if (c == '"')
                return String();
            if (c is '[' or '{' or '(')
            {
                Enter();
                p++;
                nest++;
                ScriptExpression e = c switch
                {
                    '[' => new ListExpression(Items(']', "the list", () => Expression("a value in the list")), line, column),
                    '{' => new ObjectExpression(Items('}', "the object", Field), line, column),
                    _ => Group(),
                };
                depth--;
                nest--;
                return e;
            }

            var word = Word();
            switch (word)
            {
                case "true": return new BoolLiteral(true, line, column);
                case "false": return new BoolLiteral(false, line, column);
                case "null": return new NullLiteral(line, column);
            }
            if (Reserved.Contains(word))
                throw Fail(at, $"'{word}' is a reserved word, not a value");
            if (!IsName(word))
                throw NotName(at, word, "a name");
            var after = p;
            Blank();
            if (!At('('))
            {
                p = after;
                if (Callable(word) is { } what)
                    throw Fail(at, $"'{word}' is {what}: call it, with its arguments in '(...)'");
                switch (scope.Find(word))
                {
                    case null: throw Fail(at, $"'{word}' is not a param, let, loop variable or fn argument in scope here");
                    case "let holding a part": throw Fail(at, $"'{word}' holds a part, which stands only as place's part:");
                }
                return new NameExpression(word, line, column);
            }
            if (Callable(word) is not { } callable)
                throw Fail(at, $"'{word}' is no fn or built-in, so '{word}(...)' is a tool call, which stands only as a statement or as a let's whole value");
            if (callable == "a part")
                throw Fail(at, $"'{word}' is a part, whose call stands only as place's part: or as a let's whole value");
            p++;
            Enter();
            nest++;
            var arguments = Items(')', $"the call to '{word}'", () =>
            {
                if (NamedAhead())
                    throw Fail(p, $"'{word}' is {callable}, whose arguments are positional: a call may not mix named and positional arguments");
                return Expression($"a value for '{word}'");
            });
            nest--;
            depth--;
            var arity = fns.TryGetValue(word, out var n) ? n : Builtins[word];
            if (arguments.Count != arity)
                throw Fail(at, $"'{word}' takes {arity} argument{(arity == 1 ? "" : "s")}, and is given {arguments.Count}");
            return new CallExpression(word, arguments, line, column);
        }

        private ScriptExpression Group()
        {
            Gap();
            var e = Expression("a value after '('");
            Gap();
            Expect(')', "')' to close the '('");
            return e;
        }

        private (StringLiteral, ScriptExpression) Field()
        {
            if (!At('"'))
                throw Expected("a key, a JSON string, in the object");
            var key = String();
            Gap();
            Expect(':', $"':' after the key {key.Raw}");
            Gap();
            return (key, Expression($"a value for the key {key.Raw}"));
        }

        // After the opening bracket: items separated by ',', no trailing comma, then the closing one.
        private List<T> Items<T>(char close, string what, Func<T> item)
        {
            var items = new List<T>();
            Gap();
            if (At(close))
            {
                p++;
                return items;
            }
            while (true)
            {
                items.Add(item());
                Gap();
                if (At(','))
                {
                    p++;
                    Gap();
                    if (At(close))
                        throw Fail(p, $"expected a value after ',' in {what}: a trailing comma is not allowed");
                    continue;
                }
                Expect(close, $"',' or '{close}' in {what}");
                return items;
            }
        }

        // A JSON number (RFC 8259), its raw text kept.
        private NumberLiteral Number()
        {
            var start = p;
            var (line, column) = Position(start);
            if (At('-'))
                p++;
            if (At('0'))
                p++;
            else
                Digits();
            if (At('.') && p + 1 < s.Length && char.IsAsciiDigit(s[p + 1]))
            {
                p++;
                Digits();
            }
            if (At('e') || At('E'))
            {
                p++;
                if (At('+') || At('-'))
                    p++;
                if (p >= s.Length || !char.IsAsciiDigit(s[p]))
                    throw Expected($"a digit in the exponent of '{s[start..p]}'");
                Digits();
            }
            var raw = s[start..p];
            if (p < s.Length && (IsWord(s[p]) || (s[p] == '.' && !At(".."))))
                throw Fail(p, $"the number '{raw}' is followed by {Shown(p)}: expected an operator or a delimiter");
            return new NumberLiteral(raw, line, column);
        }

        private void Digits()
        {
            while (p < s.Length && char.IsAsciiDigit(s[p]))
                p++;
        }

        // A JSON string (RFC 8259): no raw control character, the JSON escapes only. A lone surrogate escape is kept, as JSON keeps it.
        private StringLiteral String()
        {
            var start = p;
            var (line, column) = Position(start);
            p++;
            var value = new StringBuilder();
            while (true)
            {
                if (p >= s.Length)
                    throw Fail(p, "expected '\"' to close the string, found the end of the file");
                var c = s[p];
                if (c == '"')
                    break;
                if (c < 0x20)
                    throw Fail(p, c is '\n' or '\r'
                        ? "expected '\"' to close the string before the end of the line: a string may not span lines"
                        : $"the control character {Shown(p)} may not stand in a string: write it as an escape");
                if (c == '\\')
                {
                    p++;
                    var e = p < s.Length ? s[p] : '\0';
                    switch (e)
                    {
                        case '"' or '\\' or '/': value.Append(e); break;
                        case 'b': value.Append('\b'); break;
                        case 'f': value.Append('\f'); break;
                        case 'n': value.Append('\n'); break;
                        case 'r': value.Append('\r'); break;
                        case 't': value.Append('\t'); break;
                        case 'u':
                            if (p + 4 >= s.Length || !s.Substring(p + 1, 4).All(char.IsAsciiHexDigit))
                                throw Fail(p - 1, "'\\u' is followed by four hex digits");
                            value.Append((char)Convert.ToInt32(s.Substring(p + 1, 4), 16));
                            p += 4;
                            break;
                        default:
                            throw Fail(p - 1, p < s.Length ? $"'\\{e}' is not a JSON escape" : "expected '\"' to close the string, found the end of the file");
                    }
                    p++;
                    continue;
                }
                value.Append(c);
                p++;
            }
            p++;
            return new StringLiteral(s[start..p], value.ToString(), line, column);
        }

        // ---- Names and scope

        private string Word()
        {
            var start = p;
            while (p < s.Length && IsWord(s[p]))
                p++;
            return s[start..p];
        }

        private string? PeekWord()
        {
            var q = p;
            while (q < s.Length && IsWord(s[q]))
                q++;
            return q > p ? s[p..q] : null;
        }

        private string Name(string what)
        {
            var start = p;
            var name = Word();
            if (name.Length == 0)
                throw Expected(what);
            if (!IsName(name))
                throw NotName(start, name, what);
            return name;
        }

        private Refusal NotName(int at, string word, string what) =>
            Fail(at, $"'{word}' is not {what}: a name is lower-case letters, digits and '_', and does not start with a digit");

        private string? Callable(string name) =>
            fns.ContainsKey(name) ? "a fn" : parts.ContainsKey(name) ? "a part" : Builtins.ContainsKey(name) ? "a built-in" : null;

        // A name no reserved word, built-in, fn or param already holds.
        private void Unclaimed(string name, int at)
        {
            if (Reserved.Contains(name))
                throw Fail(at, $"'{name}' is a reserved word, not a name");
            if (Callable(name) is { } what)
                throw Fail(at, $"'{name}' is {what}, and may not be a name too");
            if (parameters.Contains(name))
                throw Fail(at, $"'{name}' is a param, and may not be a name too");
        }

        // A new name in the current scope: one no name in scope holds (no shadowing).
        private void Declare(string name, string kind, int at)
        {
            Unclaimed(name, at);
            if (scope.Find(name) is { } held)
                throw Fail(at, $"'{name}' is already a {held} in scope here");
            scope.Names[name] = kind;
        }

        // At 'name :' (across newlines, as inside brackets): a named argument.
        private bool NamedAhead()
        {
            var q = p;
            while (q < s.Length && IsWord(s[q]))
                q++;
            if (q == p)
                return false;
            while (q < s.Length && s[q] is ' ' or '\t' or '\r' or '\n')
                q++;
            return q < s.Length && s[q] == ':';
        }

        // ---- Characters

        private void ExpectAssign(string what)
        {
            Blank();
            if (!At('=') || At("=="))
                throw Expected(what);
            p++;
            Blank();
        }

        // The end of a statement: a newline or the end of the file, a comment allowed before it.
        private void End(string statement, string after)
        {
            Blank();
            if (p < s.Length && s[p] != '\n')
                throw IsWord(s[p])
                    ? Fail(p, $"a second statement on the line of {statement}: statements are separated by a newline")
                    : Expected($"a newline after {after}");
        }

        private void Enter()
        {
            if (++depth > MaxDepth)
                throw Fail(p, $"the script nests more than {MaxDepth} deep");
        }

        private void Expect(char c, string what)
        {
            if (!At(c))
                throw Expected(what);
            p++;
        }

        private Refusal Expected(string what)
        {
            if (p >= s.Length)
                return Fail(p, $"expected {what}, found the end of the file");
            if (s[p] is '\n' or '\r')
                return Fail(p, $"expected {what}, found the end of the line");
            return Known(s[p])
                ? Fail(p, $"expected {what}")
                : Fail(p, $"unknown character {Shown(p)}: expected {what}");
        }

        private string Shown(int at) =>
            s[at] < 0x20 ? $"U+{(int)s[at]:X4}"
            : char.IsHighSurrogate(s[at]) && at + 1 < s.Length ? $"'{s.Substring(at, 2)}'"
            : $"'{s[at]}'";

        private Refusal Fail(int offset, string message)
        {
            var (line, column) = Position(offset);
            return new Refusal(new ScriptError(line, column, message));
        }

        private (int Line, int Column) Position(int offset)
        {
            var i = lineStarts.BinarySearch(offset);
            var line = i >= 0 ? i + 1 : ~i;
            var start = lineStarts[line - 1];
            if (offset > start && offset < s.Length && s[offset] == '\n' && s[offset - 1] == '\r')
                offset--; // an error at a CRLF is at its '\r', as it is at an LF's '\n'
            return (line, offset - start + 1);
        }

        private int Offset(int line, int column) => lineStarts[line - 1] + column - 1;

        private bool At(char c) => p < s.Length && s[p] == c;

        private bool At(string t) => string.CompareOrdinal(s, p, t, 0, t.Length) == 0;

        private bool StartsValue() => IsWord(s[p]) || s[p] is '"' or '[' or '{' or '(' or '-';

        // Between statements: blanks, comments and newlines.
        private void Lines()
        {
            while (true)
            {
                Blank();
                if (!At('\n'))
                    return;
                p++;
            }
        }

        // Within a line: spaces, tabs, a CRLF's '\r', and a '#' comment up to (not into) its newline.
        private void Blank()
        {
            while (p < s.Length)
            {
                if (s[p] is ' ' or '\t' or '\r')
                    p++;
                else if (s[p] == '#')
                    while (p < s.Length && s[p] != '\n')
                        p++;
                else
                    return;
            }
        }

        // Between tokens: inside brackets and parentheses a newline may stand; outside, it ends the statement.
        private void Gap()
        {
            if (nest > 0)
                Lines();
            else
                Blank();
        }

        private static bool IsWord(char c) => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_';

        // The characters the grammar uses outside a string; anything else is an unknown character.
        private static bool Known(char c) => IsWord(c) || "()[]{}:,\"-+.=<>!*/%#".Contains(c);
    }
}
