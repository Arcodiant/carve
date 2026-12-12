using System.Text.Json;
using Carve.Core.Scripts;
using Xunit;

namespace Carve.Core.Tests.Scripts;

/// <summary>T-288: part functions and place (D-8, <i>The language</i>): read refusals, defaults, placement order through the host, and the call key.</summary>
[Trait("Tier", "unit")]
public class ScriptPartTests
{
    // Logs every call and placement, indented by how deep in bodies it stands; builds each body (when `build`) against a child host.
    private sealed class PlaceHost(List<string> log, List<ScriptPlacement> placed, bool build = true, int depth = 0) : IScriptHost
    {
        private string Indent => new(' ', 2 * depth);

        public ScriptToolAnswer Call(ScriptStatement call)
        {
            log.Add(Indent + $"{call.Line} {call.Tool}(" + string.Join(", ", call.Arguments.Select(a => a.Name + ": " + a.Value.GetRawText())) + ")");
            return ScriptToolAnswer.Ok(JsonDocument.Parse("{}").RootElement.Clone());
        }

        public string? Place(ScriptPlacement p)
        {
            placed.Add(p);
            log.Add(Indent + $"{p.Line} place {p.Part}(" + string.Join(", ", p.PartArguments.Select(a => a.GetRawText())) + ")"
                + string.Concat(p.Arguments.Select(a => $" {a.Name}: {a.Value.GetRawText()}")));
            return build ? p.Build(new PlaceHost(log, placed, build, depth + 1))?.Message : null;
        }
    }

    // A host that keeps IScriptHost's default Place, answering every call with `answer` and logging each call's arguments.
    private sealed class ToolsOnly(string answer = "{}") : IScriptHost
    {
        public readonly List<string> Log = [];

        public ScriptToolAnswer Call(ScriptStatement call)
        {
            Log.Add(call.Tool + "(" + string.Join(", ", call.Arguments.Select(a => a.Name + ": " + a.Value.GetRawText())) + ")");
            return ScriptToolAnswer.Ok(JsonDocument.Parse(answer).RootElement.Clone());
        }
    }

    // A host that keeps each placement's Build and places without building.
    private sealed class Keeper : IScriptHost
    {
        public readonly List<Func<IScriptHost, ScriptRunError?>> Builds = [];

        public ScriptToolAnswer Call(ScriptStatement call) => ScriptToolAnswer.Ok(JsonDocument.Parse("{}").RootElement.Clone());

        public string? Place(ScriptPlacement p)
        {
            Builds.Add(p.Build);
            return null;
        }
    }

    private static ScriptProgram Read(string text)
    {
        var (program, error) = ScriptReader.Parse(text);
        Assert.True(error is null, error?.ToString());
        return program!;
    }

    private static (ScriptRunError? Error, int Steps, List<string> Log, List<ScriptPlacement> Placed) Run(string text, bool build = true, Dictionary<string, JsonElement>? parameters = null)
    {
        var (log, placed) = (new List<string>(), new List<ScriptPlacement>());
        var (error, steps) = ScriptInterpreter.Run(Read(text), parameters ?? [], new PlaceHost(log, placed, build));
        return (error, steps, log, placed);
    }

    [Theory]
    [InlineData("for i in 0..1 {\n  part w() {\n  }\n}", 2, 3, "a part stands at the top level of the script")]
    [InlineData("part a() {\n  part b() {\n  }\n}", 2, 3, "not in the body of part 'a'")]
    [InlineData("part a() {\n  param x = 1\n}", 2, 3, "a param stands at the top of the script")]
    [InlineData("part a() {\n  fn f() {\n    return 1\n  }\n}", 2, 3, "a fn stands at the top level")]
    [InlineData("part a() {\n  return 1\n}", 2, 3, "part 'a' has no return")]
    [InlineData("part a(x = y) {\n}", 1, 12, "the default of 'x' is a number, string or bool literal")]
    [InlineData("part a(x = 1, y) {\n}", 1, 15, "every argument with a default follows every one without")]
    [InlineData("part a(x, x) {\n}", 1, 11, "named twice")]
    [InlineData("param n = 1\npart a() {\n  move(by: n)\n}", 3, 12, "'n' is not a param, let, loop variable or fn argument in scope here")]
    [InlineData("part a() {\n}\nlet p = a()\nlet q = p + 1", 4, 9, "'p' holds a part, which stands only as place's part:")]
    [InlineData("part a() {\n}\nmove(by: a())", 3, 10, "'a' is a part, whose call stands only as place's part: or as a let's whole value")]
    [InlineData("part a() {\n}\nlet b = a() == a()", 3, 13, "expected a newline after the ')' that ends 'a'")]
    [InlineData("part a() {\n}\nlet p = a()\np = a()", 4, 1, "'p' holds a part, which may not be reassigned")]
    [InlineData("part a() {\n}\na()", 3, 1, "place it with place(part: a(...), ...)")]
    [InlineData("part a(x, y = 1) {\n}\nlet p = a()", 3, 9, "'a' takes 1 to 2 arguments, and is given 0")]
    [InlineData("part a(x) {\n}\nlet p = a(x: 1)", 3, 11, "whose arguments are positional")]
    [InlineData("place(name: \"x\")", 1, 1, "place takes part:")]
    [InlineData("place(part: 1)", 1, 13, "place's part: is a part call, part(...), or a let that holds one")]
    [InlineData("part a() {\n}\nplace(part: a(), part: a())", 3, 18, "the argument 'part' is given twice in 'place'")]
    [InlineData("part a() {\n}\nplace(part: a(),)", 3, 17, "a trailing comma is not allowed")]
    [InlineData("part a() {\n  place(part: a())\n}", 2, 15, "part 'a' places itself: a part may not, directly or through others")]
    [InlineData("part a() {\n  place(part: b())\n}\npart b() {\n}", 2, 15, "place's part: is a part call")]
    [InlineData("fn f() {\n  place(part: 1)\n  return 1\n}", 2, 3, "fn 'f' places a part: a fn may not")]
    [InlineData("part a() {\n}\nfn f() {\n  let p = a()\n  return 1\n}", 4, 11, "fn 'f' calls the part 'a': a fn may not")]
    [InlineData("let part = 1", 1, 5, "'part' is a reserved word")]
    [InlineData("let x = place(part: 1)", 1, 9, "place is a statement, not a value")]
    [InlineData("part a() {\n}\npart a() {\n}", 3, 6, "'a' is a part, and may not be a name too")]
    public void A_bad_part_or_place_is_refused_at_read_by_line_and_column(string text, int line, int column, string message)
    {
        var (_, error) = ScriptReader.Parse(text);
        Assert.NotNull(error);
        Assert.Contains(message, error.Message);
        Assert.Equal((line, column), (error.Line, error.Column));
    }

    [Fact]
    public void A_missing_trailing_argument_takes_its_default()
    {
        var (error, _, log, placed) = Run("part w(a, b = 2, c = \"s\", d = true) {\n  t(a: a, b: b, c: c, d: d)\n}\nplace(part: w(1, 3))");
        Assert.Null(error);
        Assert.Equal(["4 place w(1, 3, \"s\", true)", "  2 t(a: 1, b: 3, c: \"s\", d: true)"], log);
        Assert.Equal("w", placed[0].Part);
    }

    [Fact]
    public void Placements_reach_the_host_in_order_and_a_body_places_its_children_through_its_own_host()
    {
        var (error, _, log, _) = Run("""
            part glass(w) {
              pane(w: w)
            }
            part window(w, h = 1.4) {
              frame(w: w, h: h)
              place(part: glass(w), name: "glass", translation: [0, h / 2, 0])
            }
            place(part: window(1.2), name: "window_north", keep: true)
            let small = window(0.6, 1)
            for i in 0..2 {
              place(part: small, name: "w" + str(i))
            }
            """);
        Assert.Null(error);
        Assert.Equal(
        [
            "8 place window(1.2, 1.4) name: \"window_north\" keep: true",
            "  5 frame(w: 1.2, h: 1.4)",
            "  6 place glass(1.2) name: \"glass\" translation: [0, 0.7, 0]",
            "    2 pane(w: 1.2)",
            "11 place window(0.6, 1) name: \"w0\"",
            "  5 frame(w: 0.6, h: 1)",
            "  6 place glass(0.6) name: \"glass\" translation: [0, 0.5, 0]",
            "    2 pane(w: 0.6)",
            "11 place window(0.6, 1) name: \"w1\"",
            "  5 frame(w: 0.6, h: 1)",
            "  6 place glass(0.6) name: \"glass\" translation: [0, 0.5, 0]",
            "    2 pane(w: 0.6)",
        ], log);
    }

    [Fact]
    public void A_body_the_host_does_not_build_runs_nothing_and_takes_no_steps()
    {
        const string text = "part a() {\n  t()\n}\nplace(part: a())";
        var built = Run(text);
        var skipped = Run(text, build: false);
        Assert.Equal(["4 place a()"], skipped.Log);
        Assert.True(built.Steps > skipped.Steps, $"{built.Steps} > {skipped.Steps}");
    }

    [Fact]
    public void A_body_shares_the_runs_step_budget()
    {
        // Each loop takes about 600,000 steps: neither passes the budget alone, only their sum does (RV-157 L4).
        const string body = "part a() {\n  for j in 0..600000 {\n  }\n}\nplace(part: a())";
        Assert.Null(Run(body).Error);
        Assert.Null(Run("for i in 0..600000 {\n}").Error);
        var (error, _, _, _) = Run("for i in 0..600000 {\n}\n" + body);
        Assert.Equal(4, error?.Line);
        Assert.Contains("budget", error!.Message);
    }

    [Theory]
    [InlineData("part w(x) {\n  t(a: x)\n}\nplace(part: w(1e400))", "line 4: the argument 'x' of 'w' is not a finite number")]
    [InlineData("part w(x) {\n}\nplace(part: w([1, -1e400]))", "line 3: the argument 'x' of 'w' is not a finite number")]
    [InlineData("part w(x = 1e400) {\n}\nplace(part: w())", "line 3: the argument 'x' of 'w' is not a finite number")]
    [InlineData("param v = 1\npart w(x) {\n}\nlet p = w(v)\nplace(part: p)", "line 4: the argument 'x' of 'w' is not a finite number")]
    [InlineData("part w(x) {\n}\n" + """place(part: w("a\ud800b"))""", """line 3: the argument 'x' of 'w' holds a string with a lone surrogate (\ud800), which a part's key cannot hold""")]
    [InlineData("part w(x) {\n}\n" + """place(part: w({"\udbff": 1}))""", """line 3: the argument 'x' of 'w' holds a string with a lone surrogate (\udbff), which a part's key cannot hold""")]
    public void An_argument_the_key_cannot_hold_is_refused_at_the_part_call(string text, string expected)
    {
        // The param route: run_script's params are a trust boundary, and 1e400 reads as infinity.
        var (error, _, _, placed) = Run(text, parameters: text.StartsWith("param") ? new() { ["v"] = JsonDocument.Parse("1e400").RootElement.Clone() } : null);
        Assert.Equal(expected, error?.ToString());
        Assert.Empty(placed);
    }

    [Fact]
    public void A_string_argument_has_the_keys_fixed_escaping()
    {
        // D-8: '"' and '\' escaped, below U+0020 as \u00xx in lower case, everything else as itself (RV-157 L2).
        var (error, _, _, placed) = Run("""
            part w(x) {
            }
            place(part: w(["q\"\\\n\u0001", {"<\t>": "é😀&'"}]))
            """);
        Assert.Null(error);
        Assert.Equal("""["q\"\\\u000a\u0001", {"<\u0009>": "é😀&'"}]""", placed[0].PartArguments[0].GetRawText());
    }

    [Fact]
    public void A_parts_declarations_are_printed_once_a_run_however_often_it_is_placed()
    {
        ScriptPartKey.Printed = 0;
        var (error, _, _, placed) = Run("fn f(x) {\n  return x\n}\npart b(x) {\n  t(a: f(x))\n}\npart a(x) {\n  place(part: b(x))\n}\nfor i in 0..50 {\n  place(part: a(i))\n}");
        Assert.Null(error);
        Assert.Equal(100, placed.Count);
        Assert.Equal(2, ScriptPartKey.Printed);
        Assert.Equal(50, placed.Where(p => p.Part == "a").Select(p => p.Key).Distinct().Count());
    }

    [Fact]
    public void A_build_after_place_returned_throws()
    {
        // A failure there would reach no one, so the host is told (RV-157 L5).
        var host = new Keeper();
        var (error, _) = ScriptInterpreter.Run(Read("part a() {\n  t()\n}\nplace(part: a())"), new Dictionary<string, JsonElement>(), host);
        Assert.Null(error);
        Assert.Throws<InvalidOperationException>(() => host.Builds[0](host));
    }

    [Fact]
    public void Part_names_a_field_after_a_dot_and_is_still_no_name()
    {
        // define_part's result is {created, part}, whose part is reached only as r.part (RV-157 W1).
        var host = new ToolsOnly("""{"created": ["Mast"], "part": {"name": "Mast"}}""");
        var (error, _) = ScriptInterpreter.Run(Read("let r = define_part(part: \"Mast\", moves: true)\nt(n: r.part.name)"), new Dictionary<string, JsonElement>(), host);
        Assert.Null(error);
        Assert.Equal("t(n: \"Mast\")", host.Log[1]);
        Assert.Contains("'part' is a reserved word", ScriptReader.Parse("let part = 1").Error?.Message);
    }

    [Fact]
    public void A_body_that_fails_stops_the_run_at_its_own_line_and_a_host_refusal_at_the_place()
    {
        Assert.Equal("line 2: division by zero (1 / 0)", Run("part a() {\n  let x = 1 / 0\n}\nplace(part: a())").Error?.ToString());
        var (error, _) = ScriptInterpreter.Run(Read("part a() {\n}\nplace(part: a())"), new Dictionary<string, JsonElement>(), new ToolsOnly());
        Assert.Equal("line 3: this runner places no parts", error?.ToString());
    }

    // ---- The call key

    private const string Base = """
        fn half(x) {
          return x / 2
        }
        fn unused(x) {
          return x
        }
        part glass(w) {
          pane(w: half(w))
        }
        part window(w, h = 1.4) {
          # the frame
          frame(w: w, h: h)
          place(part: glass(w), name: "glass")
        }
        place(part: window(1.2), name: "window_north")
        """;

    private static string WindowKey(string text)
    {
        var (error, _, _, placed) = Run(text.ReplaceLineEndings("\n"));
        Assert.Null(error);
        return placed[0].Key;
    }

    [Theory]
    [InlineData("window(1.2)", "window(1.3)", false)]
    [InlineData("window(1.2)", "window(1.20)", true)]
    [InlineData("window(1.2)", "window(12e-1)", true)]
    [InlineData("window(1.2)", "window(1.2, 1.4)", true)]
    [InlineData("window(1.2)", "window(1.2, 1.5)", false)]
    [InlineData("h = 1.4", "h = 1.5", false)]
    [InlineData("return x / 2", "return x / 3", false)]
    [InlineData("return x\n", "return x + 0\n", true)]
    [InlineData("pane(w: half(w))", "pane(w: half(w), d: 0.01)", false)]
    [InlineData("frame(w: w, h: h)", "frame(w: w, h: h, d: 1)", false)]
    [InlineData("# the frame", "# the outer frame", true)]
    [InlineData("  frame(w: w, h: h)", "\tframe( w : w ,h:h )   # spaced", true)]
    [InlineData("fn half(x)", "# a note\n\nfn half(x)", true)]
    [InlineData("name: \"window_north\"", "name: \"window_south\", keep: true", true)]
    public void The_key_is_equal_exactly_when_the_function_and_arguments_are_by_value(string from, string to, bool equal)
    {
        var text = Base.ReplaceLineEndings("\n");
        Assert.Contains(from, text);
        var (before, after) = (WindowKey(text), WindowKey(text.Replace(from, to)));
        if (equal)
            Assert.Equal(before, after);
        else
            Assert.NotEqual(before, after);
    }

    [Fact]
    public void Arguments_equal_by_value_give_one_key()
    {
        var (error, _, _, placed) = Run("part a(x) {\n}\nplace(part: a(0))\nplace(part: a(-0))\nplace(part: a(\"A\"))\nplace(part: a(\"\\u0041\"))\nplace(part: a([1.50]))\nplace(part: a([1.5]))");
        Assert.Null(error);
        Assert.Equal(placed[0].Key, placed[1].Key);
        Assert.Equal(placed[2].Key, placed[3].Key);
        Assert.Equal(placed[4].Key, placed[5].Key);
        Assert.Equal("[1.5]", placed[4].PartArguments[0].GetRawText());
        Assert.Equal(3, placed.Select(p => p.Key).Distinct().Count());
    }

    [Fact]
    public void The_key_is_sha256_of_the_documented_input()
    {
        // D-8 gives this input: the declarations' canonical text, the part's own first and the rest by name, and the arguments' JSON.
        var program = Read("fn f(x) {\n  return -x + 2 * x # c\n}\npart a(x, y = 1) {   # c\n  if x > 1 {\n    t(n: f(x), s: \"q\")\n  } else if x == 0 {\n    t()\n  } else {\n    let l = [x, {\"k\": y}]\n  }\n}");
        var fns = program.Statements.OfType<FnStatement>().ToDictionary(x => x.Name);
        var parts = program.Statements.OfType<PartStatement>().ToDictionary(x => x.Name);
        Assert.Equal(
        [
            "part a(x, y = 1) {\nif (x > 1) {\nt(n: f(x), s: \"q\")\n} else if (x == 0) {\nt()\n} else {\nlet l = [x, {\"k\": y}]\n}\n}\n",
            "fn f(x) {\nreturn ((-x) + (2 * x))\n}\n",
        ], ScriptPartKey.Declarations(parts["a"], fns, parts));
        var input = string.Concat(ScriptPartKey.Declarations(parts["a"], fns, parts).Select(t => $"decl {System.Text.Encoding.UTF8.GetByteCount(t)}\n{t}")) + "arg 1\n2arg 1\n1";
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(input))),
            ScriptPartKey.Key(parts["a"], fns, parts, ["2", "1"]));
    }

    [Fact]
    public void The_key_is_pinned_across_runs_and_machines()
    {
        // Worked from D-8's description alone (decl and arg items, by hand), not from this code.
        Assert.Equal("452a5a03d5fbc3f7d01446e9938cf60ccc86b06a426ea3dd98f145fc30e24858", WindowKey(Base));
    }
}
