using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Carve.Core.Scripts;
using Xunit;

namespace Carve.Core.Tests.Scripts;

/// <summary>T-243: M-35's language (D-8, <i>The language</i>) reads to a tree, every node placed; a bad script is refused by line and column.</summary>
[Trait("Tier", "unit")]
public class ScriptLanguageTests
{
    private static ScriptProgram Parse(string text)
    {
        var (program, error) = ScriptReader.Parse(text);
        Assert.True(error is null, error?.ToString());
        return program!;
    }

    private static string Tree(string text) => string.Join("; ", Parse(text).Statements.Select(P));

    // The tree as text: an operator node as (op left right), a statement much as written.
    private static string P(ScriptNode n) => n switch
    {
        NumberLiteral x => x.Raw,
        StringLiteral x => x.Raw,
        BoolLiteral x => x.Value ? "true" : "false",
        NullLiteral => "null",
        ListExpression x => "[" + string.Join(" ", x.Items.Select(P)) + "]",
        ObjectExpression x => "{" + string.Join(" ", x.Fields.Select(f => f.Key.Raw + ":" + P(f.Value))) + "}",
        NameExpression x => x.Name,
        FieldExpression x => $"(. {P(x.Target)} {x.Field})",
        IndexExpression x => $"([] {P(x.Target)} {P(x.Index)})",
        CallExpression x => $"({string.Join(" ", [x.Function, .. x.Arguments.Select(P)])})",
        UnaryExpression x => $"({x.Operator} {P(x.Operand)})",
        BinaryExpression x => $"({x.Operator} {P(x.Left)} {P(x.Right)})",
        ToolCall x => $"{x.Tool}({string.Join(", ", x.Arguments.Select(a => a.Name + ": " + P(a.Value)))})",
        ToolStatement x => P(x.Call),
        ParamStatement x => $"param {x.Name} = {P(x.Value)}",
        LetStatement x => $"let {x.Name} = {P(x.Value)}",
        AssignStatement x => $"{x.Name} = {P(x.Value)}",
        ForStatement x => $"for {x.Variable} in {P(x.From)}..{P(x.To)} {{ {Body(x.Body)}}}",
        IfStatement x => $"if {P(x.Condition)} {{ {Body(x.Then)}}}" + (x.Else.Count > 0 ? $" else {{ {Body(x.Else)}}}" : ""),
        FnStatement x => $"fn {x.Name}({string.Join(", ", x.Parameters)}) {{ {Body([.. x.Body])}return {P(x.Return)} }}",
        _ => throw new InvalidOperationException(n.GetType().Name),
    };

    private static string Body(IReadOnlyList<SyntaxStatement> body) => string.Concat(body.Select(s => P(s) + "; "));

    [Fact]
    public void A_comment_runs_to_the_end_of_the_line_but_not_inside_a_string()
    {
        var text = "# a gate\nclear() # first\nf(s: \"a # b\", v: [1, # one\n  2])\n#last";
        Assert.Equal("clear(); f(s: \"a # b\", v: [1 2])", Tree(text));
        Assert.Equal("a # b", ((StringLiteral)((ToolStatement)Parse(text).Statements[1]).Call.Arguments[0].Value).Value);
        Assert.Equal([2, 3], Parse(text).Statements.Select(s => s.Line));
    }

    [Fact]
    public void Params_lets_named_results_and_assignments_read()
    {
        Assert.Equal(
            "param steps = 8; param rise = 0.18; param name = \"stairs\"; param on = true; param drop = -2; " +
            "let r = extrude(mesh: name, distance: (* rise 2)); let n = ([] (. r faces) 0); let t = 0; t = (+ t n)",
            Tree("param steps = 8\nparam rise = 0.18\nparam name = \"stairs\"\nparam on = true\nparam drop = -2\n" +
                 "let r = extrude(mesh: name, distance: rise * 2)\nlet n = r.faces[0]\nlet t = 0\nt = t + n"));
    }

    [Fact]
    public void For_if_else_if_and_else_nest()
    {
        var text = """
            param steps = 4
            let top = 0
            for i in 0..steps {
              if i % 2 == 0 {
                define_mesh(name: "even", at: [0, i * 0.18, 0])
              } else if i == 1 {
                for j in i..steps + 1 {
                  top = top + j
                }
              } else {
                top = top - 1
              }
            }
            """;
        Assert.Equal(
            "param steps = 4; let top = 0; for i in 0..steps { if (== (% i 2) 0) { define_mesh(name: \"even\", at: [0 (* i 0.18) 0]); } " +
            "else { if (== i 1) { for j in i..(+ steps 1) { top = (+ top j); }; } else { top = (- top 1); }; }; }",
            Tree(text));
        var loop = (ForStatement)Parse(text).Statements[2];
        var inner = (IfStatement)((IfStatement)loop.Body[0]).Else[0];
        Assert.Equal((6, 10), (inner.Line, inner.Column)); // the 'if' of 'else if'
        Assert.Equal((7, 5), (inner.Then[0].Line, inner.Then[0].Column));
    }

    [Fact]
    public void A_fn_takes_positional_arguments_ends_in_its_return_and_may_call_itself()
    {
        Assert.Equal(
            "fn rise(i, h) { let y = (* i h); return (+ y 0) }; fn fact(n) { let r = 1; if (> n 1) { r = (* n (fact (- n 1))); }; return r }; " +
            "let a = (rise 2 0.5); let b = (max (sqrt a) (pi))",
            Tree("fn rise(i, h) {\n  let y = i * h\n  return y + 0\n}\n" +
                 "fn fact(n) {\n  let r = 1\n  if n > 1 {\n    r = n * fact(n - 1)\n  }\n  return r\n}\n" +
                 "let a = rise(2, 0.5)\nlet b = max(sqrt(a), pi())"));
    }

    [Fact]
    public void Sibling_blocks_may_reuse_a_name_and_a_fn_its_own_names()
    {
        Assert.Equal(
            "if true { let a = 1; } else { let a = 2; }; let a = 3; fn f(a) { return a }",
            Tree("if true {\n  let a = 1\n} else {\n  let a = 2\n}\nlet a = 3\nfn f(a) {\n  return a\n}"));
    }

    // The precedence table of D-8, loosest first: or; and; not; == != < <= > >= (not chained); + -; * / %; unary -; postfix . [] and calls.
    [Theory]
    [InlineData("1 + 2 * 3", "(+ 1 (* 2 3))")]
    [InlineData("(1 + 2) * 3", "(* (+ 1 2) 3)")]
    [InlineData("1 - 2 - 3", "(- (- 1 2) 3)")]
    [InlineData("a % b * 2 / 4", "(/ (* (% a b) 2) 4)")]
    [InlineData("-a * b", "(* (- a) b)")]
    [InlineData("-2 * 3", "(* -2 3)")]
    [InlineData("a -1", "(- a 1)")]
    [InlineData("a - -1", "(- a -1)")]
    [InlineData("- 2", "(- 2)")]
    [InlineData("- -a", "(- (- a))")]
    [InlineData("-a.f", "(- (. a f))")]
    [InlineData("a.f[0].g[b + 1]", "([] (. ([] (. a f) 0) g) (+ b 1))")]
    [InlineData("a < b + 1", "(< a (+ b 1))")]
    [InlineData("a + 1 >= b * 2", "(>= (+ a 1) (* b 2))")]
    [InlineData("a != b", "(!= a b)")]
    [InlineData("not a == b", "(not (== a b))")]
    [InlineData("not a and b", "(and (not a) b)")]
    [InlineData("a or b and c", "(or a (and b c))")]
    [InlineData("a and b or c and not d", "(or (and a b) (and c (not d)))")]
    [InlineData("max(a, 1) + len([1, 2])", "(+ (max a 1) (len [1 2]))")]
    [InlineData("[1, \"x\", true, false, null, {\"k\": a, \"j\": []}]", "[1 \"x\" true false null {\"k\":a \"j\":[]}]")]
    [InlineData("1e5 + -0.5E-3 + 0", "(+ (+ 1e5 -0.5E-3) 0)")]
    [InlineData("(a\n+\nb)", "(+ a b)")]
    public void Operators_bind_by_the_precedence_table(string expression, string tree) =>
        Assert.Equal($"let a = 1; let b = 2; let c = 3; let d = 4; let x = {tree}", Tree($"let a = 1\nlet b = 2\nlet c = 3\nlet d = 4\nlet x = {expression}"));

    public static TheoryData<string, int, int, string> Errors => new()
    {
        // after a comment, and inside a multi-line statement
        { "clear() # one\n# two\nlet y = z", 3, 9, "'z' is not a param, let, loop variable or fn argument in scope here" },
        { "let x = # nothing\n", 1, 18, "expected a value after 'let x =', found the end of the line" },
        { "define_mesh(\n  vertices: [\n    [0, 0, 0],\n    [1, -, 0]\n  ]\n)", 4, 10, "expected a value after '-'" },
        { "f(a: [\n  1,\n  x\n])", 3, 3, "'x' is not a param, let, loop variable or fn argument in scope here" },
        // reserved words and built-ins are no names
        { "let for = 1", 1, 5, "'for' is a reserved word, not a name" },
        { "param if = 1", 1, 7, "'if' is a reserved word, not a name" },
        { "fn not(a) {\n  return a\n}", 1, 4, "'not' is a reserved word, not a name" },
        { "fn f(true) {\n  return 1\n}", 1, 6, "'true' is a reserved word, not a name" },
        { "for in in 0..2 {\n}", 1, 5, "'in' is a reserved word, not a name" },
        { "let x = in", 1, 9, "'in' is a reserved word, not a value" },
        { "null(a: 1)", 1, 1, "'null' is a reserved word: expected a statement" },
        { "let r = 1\nlet x = r.in", 2, 11, "'in' is a reserved word, not a field name" },
        { "let len = 1", 1, 5, "'len' is a built-in, and may not be a name too" },
        { "fn sqrt(a) {\n  return a\n}", 1, 4, "'sqrt' is a built-in, and may not be a name too" },
        // a call may not mix named and positional arguments
        { "fn f(a, b) {\n  return a\n}\nlet x = f(1, b: 2)", 4, 14, "'f' is a fn, whose arguments are positional: a call may not mix named and positional arguments" },
        { "let x = max(a: 1, b: 2)", 1, 13, "'max' is a built-in, whose arguments are positional: a call may not mix named and positional arguments" },
        { "f(a: 1, 2)", 1, 9, "'2' is not an argument name: a name is lower-case letters, digits and '_', and does not start with a digit" },
        { "let x = 1\nf(a: 1, x)", 2, 10, "expected ':' after the argument name 'x'" },
        // params: at the top, first, a literal, once, never assigned (T-243 refuses the assignment, at read)
        { "clear()\nparam n = 1", 2, 1, "a param stands at the top of the script, before any other statement" },
        { "if true {\n  param n = 1\n}", 2, 3, "a param stands at the top of the script, before any other statement" },
        { "param n = 1 + 2", 1, 13, "expected a newline after the value of param 'n'" },
        { "param n = [1]", 1, 11, "the value of param 'n' is a number, string or bool literal" },
        { "param n = null", 1, 11, "the value of param 'n' is a number, string or bool literal" },
        { "param n =", 1, 10, "expected a number, string or bool for param 'n', found the end of the file" },
        { "param n = 1\nparam n = 2", 2, 7, "'n' is a param, and may not be a name too" },
        { "param n = 1\nn = 2", 2, 1, "'n' is a param, which may not be reassigned" },
        // lets: once in scope, no shadowing, declared before use; only a let is assigned
        { "let a = 1\nlet a = 2", 2, 5, "'a' is already a let in scope here" },
        { "let a = 1\nif true {\n  let a = 2\n}", 3, 7, "'a' is already a let in scope here" },
        { "let a = a", 1, 9, "'a' is not a param, let, loop variable or fn argument in scope here" },
        { "if true {\n  let a = 1\n}\nlet b = a", 4, 9, "'a' is not a param, let, loop variable or fn argument in scope here" },
        { "b = 1", 1, 1, "'b' is not a let in scope here: only a let may be assigned" },
        { "for i in 0..3 {\n  i = 2\n}", 2, 3, "'i' is a loop variable, which may not be assigned: only a let may" },
        { "fn f(a) {\n  a = 2\n  return a\n}", 2, 3, "'a' is a fn argument, which may not be assigned: only a let may" },
        { "let x == 1", 1, 7, "expected '=' after 'let x'" },
        // a tool call stands only as a statement or a let's whole value, and never in a fn
        { "let x = 1 + extrude(a: 1)", 1, 13, "'extrude' is no fn or built-in, so 'extrude(...)' is a tool call, which stands only as a statement or as a let's whole value" },
        { "f(a: g(b: 1))", 1, 6, "'g' is no fn or built-in, so 'g(...)' is a tool call, which stands only as a statement or as a let's whole value" },
        { "let r = extrude(a: 1) + 1", 1, 23, "expected a newline after the ')' that ends 'extrude'" },
        { "let r = 1\nr = extrude(a: 1)", 2, 5, "a tool call's result is named by a new let, not assigned to one" },
        { "fn f(a) {\n  clear()\n  return a\n}", 2, 3, "fn 'f' calls the tool 'clear': a fn may not call one" },
        { "fn f(a) {\n  let m = extrude(a: 1)\n  return a\n}", 2, 11, "fn 'f' calls a tool: a fn may not call one" },
        { "let x = g(1)\nfn g(a) {\n  return a\n}", 1, 11, "'1' is not an argument name: a name is lower-case letters, digits and '_', and does not start with a digit" },
        // fns: top level, arity, a return last and only last, and nothing outside their arguments
        { "if true {\n  fn f() {\n    return 1\n  }\n}", 2, 3, "a fn stands at the top level of the script, not inside a block" },
        { "fn f() {\n}", 2, 1, "expected 'return <value>' before the '}' that ends fn 'f': a fn ends in its return" },
        { "fn f() {\n  return 1\n  let x = 2\n}", 3, 3, "expected the '}' that ends fn 'f': nothing may follow its return" },
        { "fn f(a) {\n  if a {\n    return 1\n  }\n  return 2\n}", 3, 5, "'return' stands only as the last statement of a fn" },
        { "return 1", 1, 1, "'return' stands only as the last statement of a fn" },
        { "param n = 1\nfn f(a) {\n  return a + n\n}", 3, 14, "'n' is not a param, let, loop variable or fn argument in scope here" },
        { "fn f(a) {\n  return a\n}\nlet x = f(1, 2)", 4, 9, "'f' takes 1 argument, and is given 2" },
        { "let x = pi", 1, 9, "'pi' is a built-in: call it, with its arguments in '(...)'" },
        { "let x = push([1])", 1, 9, "'push' takes 2 arguments, and is given 1" },
        { "sin(1)", 1, 1, "'sin' is a built-in, whose result is a value: a statement may not be a bare value; name it with a let" },
        { "fn f(a, a) {\n  return a\n}", 1, 9, "the argument 'a' is named twice in 'fn f'" },
        { "fn f(a,) {\n  return a\n}", 1, 8, "expected an argument name after ',' in 'fn f': a trailing comma is not allowed" },
        { "fn f\n(a) {\n  return a\n}", 1, 5, "expected '(' on the line of 'fn f': a fn may not break before its '('" },
        // blocks: '{' ends its line, '}' stands on its own, 'else' on the '}' line, closed before the end
        { "if true { clear() }", 1, 11, "expected a newline after the '{' that opens the if: its statements start on the next line" },
        { "if true {\n  clear() }", 2, 11, "expected a newline after the ')' that ends 'clear'" },
        { "if true {\n}\nelse {\n}", 3, 1, "'else' stands only after the '}' of an if, on its line" },
        { "for i in 0..2 {\n  clear()\n", 3, 1, "expected '}' to close the for opened at line 1, found the end of the file" },
        { "for i in 0 {\n}", 1, 12, "expected '..' between the start and the end of the range" },
        { "for i 0..2 {\n}", 1, 7, "expected 'in' after 'for i'" },
        { "if true\n{\n}", 1, 8, "expected '{' to open the body of the if, found the end of the line" },
        { "if true {\n} clear()", 2, 3, "a second statement on the line of the if: statements are separated by a newline" },
        // expressions: a newline only inside brackets, comparisons do not chain
        { "let x = 1 +\n2", 1, 12, "expected a value after '+', found the end of the line" },
        { "let x = 1 < 2 < 3", 1, 15, "comparisons do not chain: '<' after '<'; join two comparisons with 'and'" },
        { "let x = 1 2", 1, 11, "a second statement on the line of 'let x': statements are separated by a newline" },
        { "let x = [1, 2,]", 1, 15, "expected a value after ',' in the list: a trailing comma is not allowed" },
        { "let x = {a: 1}", 1, 10, "expected a key, a JSON string, in the object" },
        { "let x = {\"a\" 1}", 1, 14, "expected ':' after the key \"a\"" },
        { "let x = (1", 1, 11, "expected ')' to close the '(', found the end of the file" },
        { "let a = [1]\nlet x = a[0", 2, 12, "expected ']' after the index, found the end of the file" },
        { "let x = 1.", 1, 10, "the number '1' is followed by '.': expected an operator or a delimiter" },
        { "let x = 01", 1, 10, "the number '0' is followed by '1': expected an operator or a delimiter" },
        { "let x = 1e", 1, 11, "expected a digit in the exponent of '1e', found the end of the file" },
        { "let x = +1", 1, 9, "expected a value after 'let x ='" },
        // strings are JSON strings, on one line
        { "f(s: \"a\\qb\")", 1, 8, "'\\q' is not a JSON escape" },
        { "f(s: \"a\\u12g4\")", 1, 8, "'\\u' is followed by four hex digits" },
        { "f(s: \"ab", 1, 9, "expected '\"' to close the string, found the end of the file" },
        { "f(s: \"a\nb\")", 1, 8, "expected '\"' to close the string before the end of the line: a string may not span lines" },
        { "f(s: \"a\tb\")", 1, 8, "the control character U+0009 may not stand in a string: write it as an escape" },
    };

    [Theory]
    [MemberData(nameof(Errors))]
    public void A_bad_script_is_refused_with_its_line_column_and_what_was_expected(string text, int line, int column, string message)
    {
        var (program, error) = ScriptReader.Parse(text);
        Assert.Null(program);
        Assert.Equal(new ScriptError(line, column, message), error);
    }

    [Fact]
    public void Nesting_stops_at_64_as_the_json_reader_did()
    {
        Assert.Single(Parse($"f(a: {new string('[', 64)}{new string(']', 64)})").Statements);
        var (_, error) = ScriptReader.Parse($"f(a: {new string('[', 65)}{new string(']', 65)})");
        Assert.Equal(new ScriptError(1, 70, "the script nests more than 64 deep"), error);
    }

    [Fact]
    public void Nested_calls_count_toward_the_nesting_of_64()
    {
        // RV-114 Core F2: a positional call's arguments did not count, so abs(abs(...)) read past 64 and, far deeper, overflowed the stack.
        Assert.Single(Parse("let x = " + string.Concat(Enumerable.Repeat("abs(", 64)) + "1" + new string(')', 64)).Statements);
        var (_, error) = ScriptReader.Parse("let x = " + string.Concat(Enumerable.Repeat("abs(", 65)) + "1" + new string(')', 65));
        Assert.Equal(new ScriptError(1, 269, "the script nests more than 64 deep"), error);
        (_, error) = ScriptReader.Parse("let x = " + string.Concat(Enumerable.Repeat("abs(", 50000)) + "1" + new string(')', 50000));
        Assert.Equal("the script nests more than 64 deep", error?.Message);
    }

    [Fact]
    public void A_string_keeps_its_raw_text_and_decodes_its_escapes()
    {
        var s = (StringLiteral)((ToolStatement)Parse("f(s: \"a\\\"\\\\\\/\\b\\f\\n\\r\\t\\u00e9\\ud800\")").Statements[0]).Call.Arguments[0].Value;
        Assert.Equal("\"a\\\"\\\\\\/\\b\\f\\n\\r\\t\\u00e9\\ud800\"", s.Raw);
        Assert.Equal("a\"\\/\b\f\n\r\t\u00e9\ud800", s.Value);
    }

    [Fact]
    public void The_reserved_words_and_built_ins_are_the_rulings()
    {
        Assert.Equal(["and", "else", "false", "fn", "for", "if", "in", "let", "not", "null", "or", "param", "part", "return", "true"], ScriptReader.Reserved.Order());
        Assert.Equal(["abs", "cos", "floor", "len", "max", "min", "pi", "push", "round", "sin", "sqrt", "str"], ScriptReader.Builtins.Keys.Order());
    }

    [Fact]
    public void Read_gives_the_flat_statements_only_of_a_script_of_json_tool_calls()
    {
        var (_, error) = ScriptReader.Read("clear()\nlet x = 1");
        Assert.Equal(new ScriptError(2, 1, "Read takes only M-34's flat statements, tool calls whose values are JSON, not a let"), error);
        (_, error) = ScriptReader.Read("f(a: [1, -2, 1 + 1])");
        Assert.Equal(new ScriptError(1, 14, "Read takes only M-34's flat statements, tool calls whose values are JSON, and the value of 'a' is not"), error);
        var (script, _) = ScriptReader.Read("f(a: {\"k\": [1, -0, 1e5], \"k\": null}, b: \"\\u00e9\")");
        Assert.Equal(["{\"k\": [1, -0, 1e5], \"k\": null}", "\"\\u00e9\""], script!.Statements[0].Arguments.Select(a => a.Value.GetRawText()));
    }

    // The digest was taken with M-34's ScriptReader before T-243 replaced it: each statement's line, tool, and arguments as compact JSON.
    [Fact]
    public void The_gatehouse_sample_reads_to_the_same_statements_as_before()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir.FullName, "samples", "gatehouse.carvescript"))) dir = dir.Parent!;
        var (script, error) = ScriptReader.Read(File.ReadAllText(Path.Combine(dir.FullName, "samples", "gatehouse.carvescript")));
        Assert.True(error is null, error?.ToString());
        // T-247: save_script now ends the sample with a detach of its hand-made mesh; the 14 statements before it are pinned as they were.
        Assert.Equal(15, script!.Statements.Count);
        Assert.Equal("detach meshes=[\"mesh\"]", script.Statements[14].Tool + " " + string.Join(";", script.Statements[14].Arguments.Select(a => a.Name + "=" + JsonSerializer.Serialize(a.Value))));
        var text = string.Join("\n", script.Statements.Take(14).Select(x => $"{x.Line} {x.Tool} " + string.Join(";", x.Arguments.Select(a => a.Name + "=" + JsonSerializer.Serialize(a.Value)))));
        // T-300: re-taken, since save_script now writes mesh: "mesh" first on each edit that left it out; the rest as before.
        Assert.Equal("14 5A48B940A0C12934FCD631F9886DB2408BC363F4C63BA751C1C02B5635322F96","14 " + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))));
    }
}
