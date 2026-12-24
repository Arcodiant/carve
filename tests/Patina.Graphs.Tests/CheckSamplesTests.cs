using Patina.Graphs.Checks;
using Patina.Graphs.Evaluation;
using Patina.Graphs.Nodes;
using StbImageSharp;
using Xunit;

namespace Patina.Graphs.Tests;

/// <summary>
/// check's rules (T-141) on every committed sample graph, which must come back clean (a sample check flags is a stop,
/// not a change to a rule), on the planted fault graphs, which each raise the one problem they plant, and on M-7's
/// PNGs, whose results are written into the member's file.
/// </summary>
[Trait("Tier", "unit")]
public class CheckSamplesTests(ITestOutputHelper output)
{
    private static string Root => Path.GetDirectoryName(Path.GetDirectoryName(Samples.Folder))!;

    private static TextureGraph Load(string path)
    {
        var read = TexGraphFile.ReadFile(path);
        Assert.True(read.Loaded, read.Error?.ToString());
        Assert.Empty(read.Faults);
        return read.Graph!;
    }

    /// <summary>The graphs that evaluate on their own: every top-level sample, but a graph with an input that has no default (a filter meant to be used as a node).</summary>
    public static TheoryData<string> SampleGraphs()
    {
        var data = new TheoryData<string>();
        foreach (var file in Directory.GetFiles(Samples.Folder, "*.texgraph").Order(StringComparer.Ordinal))
            // A graph with a node type Patina.Graphs does not know (the weathered graphs' mesh nodes, T-162) is held by
            // tests/Patina.Server.Tests' MeshNodeToolTests, whose samples are the same rule's other side (RV-82).
            // An atlas (T-400) has a black gutter and does not tile, by what it is: The_keycaps_atlas_raises_exactly_its_three_problems holds it.
            if (OnlyBuiltIns(file) && !HasAtlas(file))
                data.Add(Path.GetFileNameWithoutExtension(file));
        return data;
    }

    /// <summary>Whether every node of the file at <paramref name="file"/> is of a type <see cref="NodeRegistry.BuiltIn"/> knows.</summary>
    public static bool OnlyBuiltIns(string file) =>
        System.Text.Json.JsonDocument.Parse(File.ReadAllText(file)).RootElement.GetProperty("nodes").EnumerateObject()
            .All(n => NodeRegistry.BuiltIn.Find(n.Value.GetProperty("type").GetString()!) is not null);

    /// <summary>Whether the file at <paramref name="file"/> holds an <c>atlas</c> node.</summary>
    private static bool HasAtlas(string file) =>
        System.Text.Json.JsonDocument.Parse(File.ReadAllText(file)).RootElement.GetProperty("nodes").EnumerateObject()
            .Any(n => n.Value.GetProperty("type").GetString() == AtlasNode.TypeName);

    private static IReadOnlyList<CheckProblem> Check(TextureGraph graph, int? size = null)
    {
        var set = CheckSet.OfGraph(new GraphEvaluator(graph), size ?? graph.Size);
        return CheckRules.Run(set);
    }

    [Theory]
    [MemberData(nameof(SampleGraphs))]
    public void Every_committed_sample_graph_checks_clean(string name)
    {
        var graph = Load(Path.Combine(Samples.Folder, name + ".texgraph"));
        var problems = Check(graph);
        output.WriteLine($"{name}: {problems.Count} problems");
        Assert.True(problems.Count == 0, string.Join("\n", problems.Select(p => $"{p.Check} {p.Output}: {p.Message}")));
    }

    [Fact]
    public void The_bricks_variant_checks_clean()
    {
        var grey = GraphParameters.WithOverrides(Load(Path.Combine(Samples.Folder, "bricks.texgraph")),
            new Dictionary<string, ParamValue> { ["mortar"] = ParamValue.Of(0.08), ["tint"] = ParamValue.Of("#7a7a70") }).Graph!;
        Assert.Empty(Check(grey));
    }

    /// <summary>
    /// keycaps' three problems, by rule and output, with the rules unchanged (Waystone's filter's ruling, T-400): its gutter and the
    /// space after cell 82 are 0 by the person's ruling, 59% of the image, so base_colour is out of range; and an atlas is not a
    /// repeating texture, so both outputs have a seam at the wrap. A missing, added or other problem fails.
    /// </summary>
    private static readonly (string, string)[] KeycapsProblems =
        [("base-colour-range", "base_colour"), ("does-not-tile", "base_colour"), ("does-not-tile", "roughness")];

    private static (string, string)[] Pin(IReadOnlyList<CheckProblem> problems) =>
        [.. problems.Select(p => (p.Check, p.Output)).Order()];

    [Fact]
    public void The_keycaps_atlas_raises_exactly_its_three_problems()
    {
        var graph = Load(Path.Combine(Samples.Folder, "keycaps.texgraph"));
        var problems = Check(graph);
        Assert.Equal(KeycapsProblems.Order(), Pin(problems));
        Assert.Contains("59% of texels are outside 20..245", problems.Single(p => p.Check == "base-colour-range").Message);
        // the pin can fail: without its roughness output one of the three is missing
        Assert.NotEqual(KeycapsProblems.Order(), Pin(Check(graph.WithoutNode("roughness_out"))));
    }

    [Theory]
    [InlineData("chrome-in-paint", "metallic-not-binary", "metallic")]
    [InlineData("flat-mask", "one-value", "wear")]
    public void Each_planted_fault_graph_raises_the_one_problem_it_plants(string name, string check, string output)
    {
        var problems = Check(Load(Path.Combine(Samples.Folder, "faults", name + ".texgraph")));
        var one = Assert.Single(problems);
        Assert.Equal((check, output), (one.Check, one.Output));
    }

    [Fact]
    public void M7_textures_are_checked_with_their_roles()
    {
        var folder = Path.Combine(Root, "samples", "textures");
        (string File, string Role)[] files =
        [
            ("end-grain-base.png", "base_colour"), ("end-grain-normal.png", "normal"),
            ("iron-base.png", "base_colour"), ("iron-mr.png", "metallic_roughness"),
            ("rune-emissive.png", "emissive"),
            ("staves-base.png", "base_colour"), ("staves-normal.png", "normal"), ("staves-occlusion.png", "occlusion"),
        ];
        foreach (var group in new[] { new[] { 0, 1 }, [2, 3], [4], [5, 6, 7] })
        {
            var set = CheckSet.OfPngs([.. group.Select(i =>
            {
                var image = ImageResult.FromMemory(File.ReadAllBytes(Path.Combine(folder, files[i].File)), ColorComponents.RedGreenBlueAlpha);
                return (files[i].Role, image.Width, image.Height, image.Data);
            })]);
            var problems = CheckRules.Run(set);
            output.WriteLine($"{string.Join(" + ", group.Select(i => files[i].File))}: {(problems.Count == 0 ? "clean" : string.Join(" | ", problems.Select(p => p.Check + " " + p.Output + ": " + p.Message)))}");
        }
    }
}
