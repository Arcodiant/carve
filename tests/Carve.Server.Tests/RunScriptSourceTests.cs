extern alias carve;
using System.Text.Json;
using static Carve.Server.Tests.CarveProcess;
using static Carve.Server.Tests.VerbosityCalls;
using RunScriptTool = carve::Carve.Server.RunScriptTool;

namespace Carve.Server.Tests;

/// <summary>T-305: run_script takes the script's text as source, run as a file's would be, with carve's working directory as its folder.</summary>
[Trait("Tier", "unit")]
public sealed class RunScriptSourceTests() : TempFolderTests("carve-run-source")
{
    private const string Slab =
        "param d = 0.5\n" +
        "define_mesh(vertices: [[0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0]], faces: [[0, 1, 2, 3]])\n" +
        "extrude(faces: [0], distance: d)\n";

    private async Task<ToolHarness> Start(params string[] setup) => await VerbosityToolTests.Start(Root, setup);

    private static string Source(string text, string more = "") => $$"""{"source":{{JsonSerializer.Serialize(text)}}{{more}}}""";

    private static async Task<string> Say(ToolHarness carve, string tool, string arguments, bool refused = false)
    {
        var result = await carve.CallToolAsync(tool, arguments);
        Assert.True(refused == IsError(result), $"{tool} {arguments}: {Text(result)}");
        return Text(result);
    }

    private void Write(string relative, string text)
    {
        var full = Path.Combine(Root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    [Fact]
    public async Task A_source_builds_the_same_model_as_the_same_text_from_a_file_and_records_no_run()
    {
        Write("slab.carvescript", Slab);
        await using var fromFile = await Start();
        var fileResult = await Say(fromFile, "run_script", """{"path":"slab.carvescript","params":{"d":0.25}}""");
        await using var inline = await Start();
        Assert.Equal(fileResult, await Say(inline, "run_script", Source(Slab, ""","params":{"d":0.25}""")));
        Assert.Equal(await Say(fromFile, "get_mesh", """{"mesh":"mesh"}"""), await Say(inline, "get_mesh", """{"mesh":"mesh"}"""));
        Assert.Single(fromFile.Store.Current.Model.Generated);
        // The person's ruling (2026-12-03): an inline run is not recorded, so its mesh is hand-made, and the same text sent again is refused.
        Assert.Empty(inline.Store.Current.Model.Generated);
        Assert.Contains("line 2: define_mesh: 'mesh' was made by hand, not by this script", await Say(inline, "run_script", Source(Slab), refused: true));
        await Say(inline, "run_script", Source(Slab.Replace("param d = 0.5\n", "param d = 0.5\nclear()\n")));
    }

    [Fact]
    public async Task A_source_statement_in_a_file_is_recorded_under_the_file_so_the_file_reruns_and_twice_keeps_both()
    {
        // The filter's answer (2026-12-03, RV-146 F1, F2): a nested source runs as though its text stood in the file.
        const string quad = "param n = \"a\"\ndefine_mesh(name: n, vertices: [[0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0]], faces: [[0, 1, 2, 3]])\n";
        var text = JsonSerializer.Serialize(quad);
        Write("sub/two.carvescript", $"run_script(source: {text}, params: {{\"n\": \"a\"}})\nrun_script(source: {text}, params: {{\"n\": \"b\"}})\n");
        await using var carve = await Start();
        await Say(carve, "run_script", """{"path":"sub/two.carvescript"}""");
        var record = Assert.Single(carve.Store.Current.Model.Generated);
        Assert.Equal(Path.Combine(Root, "sub", "two.carvescript"), record.Script);
        Assert.Equal(["a", "b"], record.Meshes.Select(g => g.Name));
        var rerun = await Say(carve, "run_script", """{"path":"sub/two.carvescript"}""");
        Assert.Contains("\"replaced\":[\"a\",\"b\"]", rerun);
        Assert.DoesNotContain("removed", rerun);
    }

    [Fact]
    public async Task A_refusal_names_a_source_as_source()
    {
        Write("edit.carvescript", "move(mesh: \"m\", vertices: [0], by: [0, 0, 1])\n");
        await using var carve = await Start();
        var error = await Say(carve, "run_script", Source(
            "define_mesh(name: \"m\", vertices: [[0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0]], faces: [[0, 1, 2, 3]])\nrun_script(path: \"edit.carvescript\")\n"), refused: true);
        Assert.Contains("line 2: run_script: edit.carvescript: line 1: move: 'm' was made by source, not by this script", error);
    }

    [Theory]
    [InlineData("""{"path":"slab.carvescript","source":"clear()"}""","path and source: give one of the two, not both")]
    [InlineData("""{"params":{"d":1}}""", "path or source: required, one of the two, but both are missing")]
    [InlineData("""{"source":3}""", "source: expected a string")]
    public async Task Both_or_neither_of_path_and_source_is_refused_naming_the_two(string call, string message)
    {
        Write("slab.carvescript", Slab);
        await using var carve = await Start();
        Assert.Contains(message, await Say(carve, "run_script", call, refused: true));
        Assert.Empty(carve.Store.Current.Model.Meshes);
    }

    [Fact]
    public async Task A_source_over_a_million_characters_is_refused_and_one_at_the_limit_runs()
    {
        await using var carve = await Start();
        var padding = new string('#', RunScriptTool.MaxSource - Slab.Length - 1) + "\n";
        Assert.Contains("over the limit of 1,000,000", await Say(carve, "run_script", Source(padding + "#" + Slab), refused: true));
        await Say(carve, "run_script", Source(padding + Slab));
    }

    [Fact]
    public async Task A_relative_open_in_a_source_resolves_against_the_working_directory_even_nested_in_a_scripts_folder()
    {
        await using var carve = await Start();
        await Say(carve, "run_script", Source(Slab));
        await Say(carve, "save", """{"path":"slab.carve"}""");
        await Say(carve, "clear", "{}");
        await Say(carve, "run_script", Source("open(path: \"slab.carve\")"));
        Assert.NotNull(carve.Store.Current.Model.Find("mesh"));
        await Say(carve, "clear", "{}");
        // sub/ holds no slab.carve: the nested source's open still reads the working directory's.
        Write("sub/outer.carvescript", "run_script(source: \"open(path: \\\"slab.carve\\\")\")\n");
        await Say(carve, "run_script", """{"path":"sub/outer.carvescript"}""");
        Assert.NotNull(carve.Store.Current.Model.Find("mesh"));
    }

    [Fact]
    public async Task An_error_names_the_line_of_the_source_and_keeps_nothing()
    {
        await using var carve = await Start();
        var error = await Say(carve, "run_script", Source(Slab + "move(faces: [99], by: [0, 0, 1])\n"), refused: true);
        Assert.Contains("line 4: move", error);
        Assert.Contains("nothing of the source was kept", error);
        Assert.Empty(carve.Store.Current.Model.Meshes);
        Assert.Contains("line 1, column", await Say(carve, "run_script", Source("define_mesh(("), refused: true));
    }

    [Fact]
    public async Task Save_script_after_an_inline_run_writes_the_call_with_its_source_and_replays_to_the_same_file()
    {
        await using var carve = await Start();
        await Say(carve, "run_script", Source(Slab, ""","params":{"d":0.25}"""));
        await Say(carve, "save_script", """{"path":"all.carvescript"}""");
        var script = File.ReadAllText(Path.Combine(Root, "all.carvescript"));
        Assert.StartsWith("run_script(", script);
        Assert.Contains("source: " + JsonSerializer.Serialize(Slab) + ",", script);
        Assert.Contains("params: {", script);
        await Say(carve, "save", """{"path":"a.carve"}""");
        await Say(carve, "clear", "{}");
        await Say(carve, "run_script", """{"path":"all.carvescript"}""");
        await Say(carve, "save", """{"path":"b.carve"}""");
        Assert.Equal(File.ReadAllBytes(Path.Combine(Root, "a.carve")), File.ReadAllBytes(Path.Combine(Root, "b.carve")));
    }
}
