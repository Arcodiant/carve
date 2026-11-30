using System.Text.Json;
using Carve.Core.Scripts;
using Xunit;

namespace Carve.Core.Tests.Scripts;

/// <summary>T-245: the interpreter runs the tree against a host, deterministically, under the fixed step budget, every error by line.</summary>
[Trait("Tier", "unit")]
public class ScriptInterpreterTests
{
    // Records every call as "line tool(name: json, ...)", the JSON as the host received it; answers from `answer`, else {}.
    private sealed class FakeHost(Func<ScriptStatement, ScriptToolAnswer>? answer = null) : IScriptHost
    {
        public readonly List<string> Calls = [];

        public ScriptToolAnswer Call(ScriptStatement call)
        {
            Calls.Add(Text(call));
            return answer?.Invoke(call) ?? ScriptToolAnswer.Ok(JsonDocument.Parse("{}").RootElement.Clone());
        }
    }

    private static string Text(ScriptStatement s) =>
        $"{s.Line} {s.Tool}(" + string.Join(", ", s.Arguments.Select(a => a.Name + ": " + a.Value.GetRawText())) + ")";

    private static readonly Dictionary<string, JsonElement> NoParams = [];

    private static (ScriptRunError? Error, int Steps, FakeHost Host) Run(string text, Dictionary<string, JsonElement>? parameters = null, Func<ScriptStatement, ScriptToolAnswer>? answer = null)
    {
        var (program, error) = ScriptReader.Parse(text);
        Assert.True(error is null, error?.ToString());
        var host = new FakeHost(answer);
        var (runError, steps) = ScriptInterpreter.Run(program!, parameters ?? NoParams, host);
        return (runError, steps, host);
    }

    private static List<string> Calls(string text, Dictionary<string, JsonElement>? parameters = null)
    {
        var (error, _, host) = Run(text, parameters);
        Assert.True(error is null, error?.ToString());
        return host.Calls;
    }

    private static JsonElement J(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static string Repo()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir.FullName, "samples", "gatehouse.carvescript"))) dir = dir.Parent!;
        return dir.FullName;
    }

    // M-34's scripts: the sample and the shapes its tests ran. ScriptReader.Read is M-34's flat reading (T-243 pinned it to M-34's by digest).
    public static TheoryData<string> M34Scripts() => new()
    {
        File.ReadAllText(Path.Combine(Repo(), "samples", "gatehouse.carvescript")),
        "extrude(faces: [1], distance: 0.5)\nmove(faces: [1], by: [0, 0, 0.5])\nloop_cut(edge: [0, 1], at: [0.5])\n",
        "extrude(faces: [999], distance: 0.5)\nsave(path: \"x.carve\")\n",
        "define_material(name: \"wood\", base_colour_texture: \"tex/a.png\")\n",
        "clear()\nf(null: 1, true: \"a\\u0041\\n\", false: [1.50, -0.0, 2e3, -1E-2])\n\ng(\n  a: {\"k\": [1,2], \"é\": null},\n  b: true\n)\n",
    };

    [Theory]
    [MemberData(nameof(M34Scripts))]
    public void An_M34_script_makes_the_same_calls_with_the_same_argument_text(string text)
    {
        var (flat, error) = ScriptReader.Read(text);
        Assert.True(error is null, error?.ToString());
        Assert.Equal(flat!.Statements.Select(Text), Calls(text));
    }

    [Fact]
    public void Loops_ifs_and_lists_run_by_example()
    {
        var text = """
            let xs = []
            for i in 0..4 {
              if i % 2 == 0 {
                xs = push(xs, i * 2)
              } else {
                f(odd: i)
              }
            }
            g(xs: xs, n: len(xs), joined: [1] + xs, s: "a" + "b")
            """;
        Assert.Equal(["6 f(odd: 1)", "6 f(odd: 3)", "9 g(xs: [0, 4], n: 2, joined: [1, 0, 4], s: \"ab\")"], Calls(text));
    }

    [Fact]
    public void A_literal_keeps_its_text_and_a_computed_number_is_shortest_round_trip()
    {
        var text = """
            let x = 1.50
            f(a: x, b: -0.0, c: 0.1 + 0.2, d: 1 / 3, e: 2 * 0.5, g: - 2, h: 1e300 * 10)
            g(a: [floor(2.7), round(2.5), round(-2.5), abs(-3), min(1, 2), max(1, 2), sqrt(9), len("abc"), pi(), sin(0), cos(0)])
            """;
        Assert.Equal([
            "2 f(a: 1.50, b: -0.0, c: 0.30000000000000004, d: 0.3333333333333333, e: 1, g: -2, h: 1E+301)",
            "3 g(a: [2, 3, -3, 3, 1, 2, 3, 3, 3.141592653589793, 0, 1])",
        ], Calls(text));
    }

    [Fact]
    public void Functions_and_recursion_run_by_example()
    {
        var text = """
            fn fact(n) {
              let r = 1
              if n > 1 {
                r = n * fact(n - 1)
              }
              return r
            }
            fn depth(n) {
              let d = 0
              if n > 0 {
                d = 1 + depth(n - 1)
              }
              return d
            }
            for i in 0..5 {
              f(a: fact(i))
            }
            g(d: depth(63))
            """;
        Assert.Equal(["16 f(a: 1)", "16 f(a: 1)", "16 f(a: 2)", "16 f(a: 6)", "16 f(a: 24)", "18 g(d: 63)"], Calls(text));
    }

    [Fact]
    public void A_block_scoped_let_ends_with_its_block()
    {
        var text = """
            if true {
              let a = 1
              f(a: a)
            }
            for i in 0..2 {
              let a = i + 10
              f(a: a)
            }
            """;
        Assert.Equal(["3 f(a: 1)", "7 f(a: 10)", "7 f(a: 11)"], Calls(text));
    }

    [Fact]
    public void A_named_result_binds_the_hosts_json()
    {
        var text = """
            let r = extrude(faces: [1], distance: 0.5)
            move(faces: [r.faces[1]], by: [0, r.height, 0], mesh: r.mesh)
            let z = r.missing
            """;
        var (error, _, host) = Run(text, answer: s => s.Tool == "extrude"
            ? ScriptToolAnswer.Ok(J("""{"faces": [7, 8], "height": 0.50, "mesh": "m"}"""))
            : ScriptToolAnswer.Ok(J("{}")));
        Assert.Equal(["1 extrude(faces: [1], distance: 0.5)", "2 move(faces: [8], by: [0, 0.50, 0], mesh: \"m\")"], host.Calls);
        Assert.Equal("line 3: the object has no field 'missing'; its fields are faces, height, mesh", error?.ToString());
    }

    [Fact]
    public void A_host_error_stops_the_run_at_its_line()
    {
        var (error, _, host) = Run("a()\nb(x: 1)\nc()\n", answer: s => s.Tool == "b" ? ScriptToolAnswer.Fail("b: no face 1") : ScriptToolAnswer.Ok(J("{}")));
        Assert.Equal("line 2: b: no face 1", error?.ToString());
        Assert.Equal(["1 a()", "2 b(x: 1)"], host.Calls);
    }

    private const string Params = "param n = 2\nparam name = \"a\"\nparam on = true\nf(n: n, name: name, on: on)\n";

    [Fact]
    public void Params_take_their_defaults_or_the_callers_values()
    {
        Assert.Equal(["4 f(n: 2, name: \"a\", on: true)"], Calls(Params));
        Assert.Equal(["4 f(n: 12.0, name: \"b\", on: false)"],
            Calls(Params, new() { ["n"] = J("12.0"), ["name"] = J("\"b\""), ["on"] = J("false") }));
    }

    [Theory]
    [InlineData("m", "1", "the script has no param 'm'; its params are n, name, on")]
    [InlineData("n", "\"2\"", "line 1: the param 'n' is a number, and the value given is a string")]
    [InlineData("name", "1", "line 2: the param 'name' is a string, and the value given is a number")]
    [InlineData("on", "null", "line 3: the param 'on' is a bool, and the value given is null")]
    [InlineData("n", "[1]", "line 1: the param 'n' is a number, and the value given is a list")]
    public void A_bad_param_is_refused_before_anything_runs(string name, string json, string expected)
    {
        var (error, steps, host) = Run(Params, new() { [name] = J(json) });
        Assert.Equal(expected, error?.ToString());
        Assert.Equal(0, steps);
        Assert.Empty(host.Calls);
    }

    [Fact]
    public void A_script_with_no_params_refuses_any()
    {
        var (error, _, _) = Run("f()\n", new() { ["x"] = J("1") });
        Assert.Equal("the script has no params, so 'x' is not one", error?.ToString());
    }

    [Fact]
    public void The_step_budget_is_the_persons_and_counts_statements_and_nodes()
    {
        Assert.Equal(1_000_000, ScriptInterpreter.StepBudget);
        // The statement, then a, 1, b, the list and its two items.
        Assert.Equal(5, Run("f(a: 1, b: [2, 3])\n").Steps);
        // A for: the statement, its two bounds, one step a pass.
        Assert.Equal(3 + 999_997, Run("for i in 0..999997 {\n}\n").Steps);
        var (under, _, _) = Run("for i in 0..999997 {\n}\n");
        Assert.Null(under);
        var (over, steps, _) = Run("\nfor i in 0..999998 {\n}\n");
        Assert.Equal("line 2: the script passed its budget of 1,000,000 steps", over?.ToString());
        Assert.Equal(1_000_001, steps);
    }

    [Fact]
    public void Str_writes_a_number_as_a_computed_one_reaches_a_tool()
    {
        // The filter's answer (T-246): str turns a number into its shortest round-trip text, the same as a computed number reaching a tool.
        Assert.Equal(["2 f(a: [\"step3\", \"3\", \"0.30000000000000004\", \"-2.5\", \"true\", \"false\", \"x\"])"],
            Calls("let i = 3.0\nf(a: [\"step\" + str(i), str(3), str(0.1 + 0.2), str(-2.5), str(true), str(1 > 2), str(\"x\")])\n"));
    }

    [Fact]
    public void A_shared_step_counter_carries_one_budget_across_runs()
    {
        var steps = new ScriptSteps();
        var (program, _) = ScriptReader.Parse("for i in 0..600000 {\n}\n");
        Assert.Null(ScriptInterpreter.Run(program!, NoParams, new FakeHost(null), steps).Error);
        Assert.Equal("line 1: the script passed its budget of 1,000,000 steps", ScriptInterpreter.Run(program!, NoParams, new FakeHost(null), steps).Error?.ToString());
        Assert.Equal(1_000_001, steps.Taken);
    }

    [Fact]
    public void The_budget_stops_a_tool_loop_and_names_the_line()
    {
        var (error, _, host) = Run("for i in 0..2000000 {\n  f(i: i)\n}\n");
        Assert.Equal("line 2: the script passed its budget of 1,000,000 steps", error?.ToString());
        Assert.True(host.Calls.Count is > 100_000 and < 1_000_000);
    }

    [Theory]
    [InlineData("let a = 1 + \"x\"", "line 1: '+' takes two numbers, two strings or two lists, not a number and a string")]
    [InlineData("let a = [1] - [2]", "line 1: '-' takes two numbers, not a list and a list")]
    [InlineData("let a = {\"k\": 1} < 2", "line 1: '<' takes two numbers, not an object and a number")]
    [InlineData("let a = 1 == \"1\"", "line 1: '==' compares two numbers, strings, bools or nulls, not a number and a string")]
    [InlineData("let a = [1] == [1]", "line 1: '==' compares two numbers, strings, bools or nulls, not a list and a list")]
    [InlineData("let a = 1 and true", "line 1: 'and' takes two bools, and its left side is a number")]
    [InlineData("let a = false or 1", "line 1: 'or' takes two bools, not a bool and a number")]
    [InlineData("let a = not 1", "line 1: 'not' must be a bool, not a number")]
    [InlineData("let a = - \"x\"", "line 1: '-' takes a number, not a string")]
    [InlineData("\nlet a = 4 / (2 - 2)", "line 2: division by zero (4 / 0)")]
    [InlineData("let a = 4 % 0", "line 1: division by zero (4 % 0)")]
    [InlineData("let a = 1e300 * 1e300", "line 1: 1e300 * 1e300 is not a finite number")]
    [InlineData("let a = sqrt(-1)", "line 1: sqrt(-1) is not a finite number")]
    [InlineData("let a = - 1e400", "line 1: -1e400 is not a finite number")]
    [InlineData("let a = len(3)", "line 1: len takes a list or a string, not a number")]
    [InlineData("let a = push(1, 2)", "line 1: push takes a list first, not a number")]
    [InlineData("let a = min(1, \"2\")", "line 1: min takes two numbers, not a number and a string")]
    [InlineData("let a = floor(true)", "line 1: floor takes a number, not a bool")]
    [InlineData("let a = \"step\" + 1", "line 1: '+' takes two numbers, two strings or two lists, not a string and a number")]
    [InlineData("let a = str([1])", "line 1: str takes a number, a string or a bool, not a list")]
    [InlineData("let a = str({})", "line 1: str takes a number, a string or a bool, not an object")]
    [InlineData("let a = str(null)", "line 1: str takes a number, a string or a bool, not null")]
    [InlineData("let a = [1, 2][2]", "line 1: index 2 is outside a list of 2")]
    [InlineData("let a = [1, 2][-1]", "line 1: index -1 is outside a list of 2")]
    [InlineData("let a = [1, 2][0.5]", "line 1: an index must be a whole number, not 0.5")]
    [InlineData("let a = \"ab\"[0]", "line 1: only a list is indexed, not a string")]
    [InlineData("let l = [1]\nlet a = l.x", "line 2: only an object has fields, not a list, so it has no 'x'")]
    [InlineData("let o = {}\nlet a = o.x", "line 2: the object has no field 'x'; it has no fields")]
    [InlineData("let o = {\"x\": 1, \"x\": 2}\nlet a = o.x", "line 2: the object has the field 'x' 2 times")]
    [InlineData("if 1 {\n}", "line 1: an if's condition must be a bool, not a number")]
    [InlineData("for i in 0..2.5 {\n}", "line 1: a for's end must be a whole number, not 2.5")]
    [InlineData("for i in \"a\"..2 {\n}", "line 1: a for's start must be a number, not a string")]
    [InlineData("fn f(n) {\n  return f(n + 1)\n}\nlet a = f(0)", "line 2: the call to 'f' would nest fn calls past the depth of 64")]
    [InlineData("fn d(n) {\n  let r = 0\n  if n > 0 {\n    r = 1 + d(n - 1)\n  }\n  return r\n}\nlet a = d(64)", "line 4: the call to 'd' would nest fn calls past the depth of 64")]
    public void Each_error_names_its_line(string text, string expected)
    {
        var (error, _, host) = Run(text + "\nafter()\n");
        Assert.Equal(expected, error?.ToString());
        Assert.Empty(host.Calls);
    }

    [Fact]
    public void And_and_or_stop_once_the_left_side_decides()
    {
        Assert.Equal(["3 f(a: false, b: true)"], Calls("""
            let a = false and 1 / 0 == 1
            let b = true or 1 / 0 == 1
            f(a: a, b: b)
            """));
    }

    [Fact]
    public void A_fn_calling_a_tool_is_refused_by_line_before_running()
    {
        var (_, error) = ScriptReader.Parse("fn f(n) {\n  g(a: n)\n  return n\n}\n");
        Assert.Equal(2, error?.Line);
    }

    // The milestone's sketch (D-8, the sample): one block per step, each from the floor to its own top.
    // Workaround: the language joins no number into a string (`"step" + i` is a type error), so the names come from a list.
    private const string Stairs = """
        param steps = 8
        param rise = 0.18
        param going = 0.28
        param width = 1.0

        let names = ["step0", "step1", "step2", "step3", "step4", "step5", "step6", "step7", "step8", "step9", "step10", "step11"]

        fn box(x0, x1, top, w) {
          return [[x0, 0, 0], [x1, 0, 0], [x1, top, 0], [x0, top, 0], [x0, 0, w], [x1, 0, w], [x1, top, w], [x0, top, w]]
        }

        for i in 0..steps {
          define_mesh(name: names[i], vertices: box(i * going, (i + 1) * going, (i + 1) * rise, width), faces: [[0, 3, 2, 1], [4, 5, 6, 7], [0, 1, 5, 4], [3, 7, 6, 2], [0, 4, 7, 3], [1, 2, 6, 5]])
        }
        """;

    [Theory]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(12)]
    public void The_staircase_runs_at_each_step_count_with_its_corners(int steps)
    {
        var (program, error) = ScriptReader.Parse(Stairs);
        Assert.True(error is null, error?.ToString());
        var calls = new List<ScriptStatement>();
        var host = new RecordingHost(calls);
        var parameters = steps == 8 ? NoParams : new Dictionary<string, JsonElement> { ["steps"] = J(steps.ToString(System.Globalization.CultureInfo.InvariantCulture)) };
        Assert.Null(ScriptInterpreter.Run(program!, parameters, host).Error);

        Assert.Equal(steps, calls.Count);
        for (var i = 0; i < steps; i++)
        {
            var args = calls[i].Arguments.ToDictionary(a => a.Name, a => a.Value);
            Assert.Equal($"step{i}", args["name"].GetString());
            var corners = args["vertices"].EnumerateArray().Select(v => v.EnumerateArray().Select(c => c.GetDouble()).ToArray()).ToArray();
            Assert.Equal(8, corners.Length);
            Assert.Equal(i * 0.28, corners.Min(c => c[0]), 12);
            Assert.Equal((i + 1) * 0.28, corners.Max(c => c[0]), 12);
            Assert.Equal(0, corners.Min(c => c[1]));
            Assert.Equal((i + 1) * 0.18, corners.Max(c => c[1]), 12);
            Assert.Equal(0, corners.Min(c => c[2]));
            Assert.Equal(1, corners.Max(c => c[2]));
            Assert.Equal("1.0", args["vertices"][4][2].GetRawText());
        }

        // Determinism: a second run makes the same calls, text for text.
        var again = new List<ScriptStatement>();
        ScriptInterpreter.Run(program!, parameters, new RecordingHost(again));
        Assert.Equal(calls.Select(Text), again.Select(Text));
    }

    [Fact]
    public void A_long_left_chain_runs_without_reaching_the_stack()
    {
        // RV-114 Core F1: 1 + 1 + ... + 1 was evaluated by recursion, one frame pair per operator, and overflowed the stack.
        Assert.Equal(["2 f(a: 20001)"], Calls("let x = 1" + string.Concat(Enumerable.Repeat(" + 1", 20000)) + "\nf(a: x)"));
        Assert.Equal(["2 f(a: true)"], Calls("let x = true" + string.Concat(Enumerable.Repeat(" and true", 20000)) + "\nf(a: x)"));
    }

    [Fact]
    public void A_long_else_if_chain_reads_and_runs_without_reaching_the_stack()
    {
        // RV-114 Core F3: each else-if was read and run by recursion.
        var text = "let x = 0\nif x == 1 {\n}" + string.Concat(Enumerable.Repeat(" else if x == 1 {\n}", 100000)) + " else {\nf(a: 1)\n}";
        Assert.Equal(["100004 f(a: 1)"], Calls(text));
        Assert.Equal(["4 f(a: 2)"], Calls("let x = 2\nif x == 1 {\n} else if x == 2 {\nf(a: 2)\n} else {\nf(a: 3)\n}"));
    }

    [Fact]
    public void A_string_or_list_past_the_value_cap_is_refused_at_its_line()
    {
        // RV-114 Core F4, the person's ruling: a string of at most 1,000,000 characters, a list of at most 1,000,000 items.
        Assert.Equal("line 3: the string would be 1,048,576 characters long, past the cap of 1,000,000 characters",
            Run("let s = \"ab\"\nfor i in 0..30 {\ns = s + s\n}").Error?.ToString());
        Assert.Equal("line 3: the list would be 1,048,576 items long, past the cap of 1,000,000 items",
            Run("let l = [0]\nfor i in 0..30 {\nl = l + l\n}").Error?.ToString());
        var tenfold = "let l = [0]\nfor i in 0..6 {\nl = l" + string.Concat(Enumerable.Repeat(" + l", 9)) + "\n}\n";
        Assert.Equal("line 6: the list would be 1,000,001 items long, past the cap of 1,000,000 items",
            Run(tenfold + "let n = len(l)\nlet m = push(l, 0)").Error?.ToString());
        Assert.Null(Run(tenfold + "let n = len(l)").Error);
    }

    [Fact]
    public void A_value_a_tool_could_not_read_is_refused_at_its_line()
    {
        // A tool's JSON reader stops past 64 deep, and a list holding itself twice over doubles its JSON each pass.
        Assert.Single(Calls("let l = []\nfor i in 0..63 {\nl = [l]\n}\nf(a: l)"));
        var past = "line 5: the value of 'a' is past what a tool is given: its JSON would nest more than 64 deep or be longer than 100,000,000 characters";
        Assert.Equal(past, Run("let l = []\nfor i in 0..64 {\nl = [l]\n}\nf(a: l)").Error?.ToString());
        Assert.Equal(past, Run("let l = [0]\nfor i in 0..30 {\nl = [l, l]\n}\nf(a: l)").Error?.ToString());
    }

    [Fact]
    public void A_computed_mesh_the_face_budget_and_list_cap_allow_reaches_its_tool()
    {
        // RV-116 F3: 20,000 computed vertices of about 65 characters each passed the old 1,000,000-character cap.
        var strip = "let v = []\nfor i in 0..20000 {\nv = push(v, [sin(i), cos(i), sin(i + 1)])\n}\n"
            + "let f = []\nfor i in 0..19998 {\nf = push(f, [i, i + 1, i + 2])\n}\ndefine_mesh(name: \"strip\", vertices: v, faces: f)";
        Assert.Single(Calls(strip));
    }

    [Fact]
    public void A_value_past_the_raised_json_cap_is_refused_at_its_line()
    {
        // The person's ruling on RV-116 F3: a tool is given at most 100,000,000 characters of JSON; 200 strings of 524,288 characters pass it.
        var big = "let s = \"ab\"\nfor i in 0..18 {\ns = s + s\n}\nlet l = []\nfor i in 0..200 {\nl = push(l, s)\n}\nf(a: l)";
        Assert.Equal("line 9: the value of 'a' is past what a tool is given: its JSON would nest more than 64 deep or be longer than 100,000,000 characters",
            Run(big).Error?.ToString());
    }

    private sealed class RecordingHost(List<ScriptStatement> calls) : IScriptHost
    {
        public ScriptToolAnswer Call(ScriptStatement call)
        {
            calls.Add(call);
            return ScriptToolAnswer.Ok(JsonDocument.Parse("{}").RootElement.Clone());
        }
    }
}
