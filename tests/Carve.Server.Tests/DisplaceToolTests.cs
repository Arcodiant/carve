extern alias carve;
using System.Text.Json;
using Carve.Core.Tests;
using static Carve.Server.Tests.CarveProcess;
using static Carve.Server.Tests.ToolList;

namespace Carve.Server.Tests;

/// <summary>T-223's displace through the tools: the worked example (the boulder sample), undo, the graph source and every refusal.</summary>
[Trait("Tier", "unit")]
public sealed class DisplaceToolTests() : FileToolTests("carve-displace")
{
    /// <summary>A 32-texel graph: a u ramp as height and a red base colour.</summary>
    private const string RampGraph = """
        {
          "version": 1,
          "size": 32,
          "seed": 0,
          "nodes": {
            "c": { "type": "output", "inputs": { "in": "tint" }, "params": { "role": "base_colour" } },
            "h": { "type": "output", "inputs": { "in": "ramp" }, "params": { "role": "height" } },
            "ramp": { "type": "gradient", "params": { "axis": "u", "repeat": 1 } },
            "tint": { "type": "colour", "params": { "colour": "#ff0000" } }
          }
        }
        """;

    private static new JsonElement Ok(JsonElement result) => JsonDocument.Parse(FileToolTests.Ok(result)).RootElement;

    private static string SamplePath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir.FullName, "samples", "gatehouse.carve"))) dir = dir.Parent!;
        return Path.Combine(dir.FullName, "samples", "boulder.carve");
    }

    private static string Positions(JsonElement mesh) => mesh.GetProperty("vertices").GetRawText();

    /// <summary>
    /// samples/boulder.carve is the worked example as written: the cube subdivided 3 levels, displaced, set smooth and
    /// saved. Set <c>CARVE_WRITE_BOULDER=1</c> to write it again.
    /// </summary>
    [Fact]
    public async Task The_example_makes_the_boulder_sample_and_one_undo_restores_every_position()
    {
        var (carve, tools) = await StartAsync();
        using var _ = carve;
        Ok(await carve.CallToolAsync("subdivide", """{"levels":3}"""));
        var smooth = Positions(Ok(await carve.CallToolAsync("get_mesh", "{}")));

        var body = Ok(await carve.CallToolAsync("displace", Examples(tools, "displace").Single()));
        Assert.Equal(386, body.GetProperty("vertices").GetInt32());
        Assert.Equal(384, body.GetProperty("faces").GetInt32());
        Assert.True(body.GetProperty("closed").GetBoolean());
        Assert.Equal(386, body.GetProperty("moved").GetProperty("count").GetInt32());
        Assert.Equal(Enumerable.Range(0, 10), body.GetProperty("moved").GetProperty("first").EnumerateArray().Select(x => x.GetInt32()));
        Assert.InRange(body.GetProperty("largest").GetDouble(), 0.08, 0.3);
        Assert.DoesNotContain(body.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.Contains("too coarse"));
        var nonPlanar = Ok(await carve.CallToolAsync("select", """{"kind":"faces","where":"non_planar"}""")).GetProperty("count").GetInt32();
        Assert.Contains(body.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.StartsWith($"{nonPlanar} faces are not planar: worst faces["));
        var rough = Positions(Ok(await carve.CallToolAsync("get_mesh", "{}")));
        Assert.NotEqual(smooth, rough);

        Assert.Equal("displace", Ok(await carve.CallToolAsync("undo", "{}")).GetProperty("undone").GetString());
        Assert.Equal(smooth, Positions(Ok(await carve.CallToolAsync("get_mesh", "{}"))));

        Ok(await carve.CallToolAsync("displace", Examples(tools, "displace").Single()));
        Assert.Equal(rough, Positions(Ok(await carve.CallToolAsync("get_mesh", "{}"))));
        FileToolTests.Ok(await carve.CallToolAsync("set_shading", """{"shading":"smooth"}"""));
        FileToolTests.Ok(await carve.CallToolAsync("save", """{"path":"boulder.carve"}"""));
        var made = File.ReadAllText(Path.Combine(Root, "boulder.carve")).ReplaceLineEndings("\n");
        if (Environment.GetEnvironmentVariable("CARVE_WRITE_BOULDER") == "1") File.WriteAllText(SamplePath(), made);
        Assert.Equal(File.ReadAllText(SamplePath()).ReplaceLineEndings("\n"), made);
    }

    /// <summary>T-274: help's refine example, on the cube's top: one edit, new vertices created, the sides unmoved, one undo.</summary>
    [Fact]
    public async Task Refine_cuts_and_displaces_the_top_in_one_edit_that_one_undo_takes_back()
    {
        var (carve, _) = await StartAsync();
        using var _ = carve;
        var before = Positions(Ok(await carve.CallToolAsync("get_mesh", "{}")));
        const string example = """{"source":{"noise":{"seed":7,"scale":0.2,"octaves":3}},"amount":0.1,"faces":[3],"pin_border":true,"refine":{"tolerance":0.005,"max_edge":0.25,"min_edge":0.02}}""";
        Assert.Contains(example, carve::Carve.Server.DisplaceTool.Reference);
        var body = Ok(await carve.CallToolAsync("displace", example));
        Assert.True(body.GetProperty("closed").GetBoolean());
        Assert.True(body.GetProperty("created").GetProperty("vertices").GetProperty("count").GetInt32() > 25);
        Assert.Equal(0, body.GetProperty("moved").GetProperty("count").GetInt32()); // every corner of the top is on a side: pinned
        Assert.True(body.GetProperty("over_tolerance").GetInt32() >= 0);
        Assert.True(body.GetRawText().Length <= DenseMeshBudgetTests.Budget);
        Assert.Equal(3, body.GetProperty("split").GetProperty("first").EnumerateArray().Single().GetProperty("face").GetInt32());
        Assert.Equal("displace", Ok(await carve.CallToolAsync("undo", "{}")).GetProperty("undone").GetString());
        Assert.Equal(before, Positions(Ok(await carve.CallToolAsync("get_mesh", "{}"))));

        Assert.Contains("refine.feature_level", Refused(await carve.CallToolAsync("displace",
            """{"source":{"noise":{}},"amount":0.1,"faces":[3],"refine":{"tolerance":0.01,"max_edge":0.1,"min_edge":0.02,"feature_level":0.5}}""")));
        Assert.Contains("refine.feature_level: expected a number from 0 to 1", Refused(await carve.CallToolAsync("displace",
            """{"source":{"noise":{}},"amount":0.1,"faces":[3],"refine":{"tolerance":0.01,"max_edge":0.1,"min_edge":0.02,"feature_level":"x"}}""")));
        Assert.Contains("refine.min_edge", Refused(await carve.CallToolAsync("displace",
            """{"source":{"noise":{}},"amount":0.1,"faces":[3],"refine":{"tolerance":0.01,"max_edge":0.1,"min_edge":0.2}}""")));
        Assert.Contains("refine.max_edge: required", Refused(await carve.CallToolAsync("displace",
            """{"source":{"noise":{}},"amount":0.1,"faces":[3],"refine":{"tolerance":0.01,"min_edge":0.2}}""")));
        Assert.Contains("refine: needs faces or group", Refused(await carve.CallToolAsync("displace",
            """{"source":{"noise":{}},"amount":0.1,"refine":{"tolerance":0.01,"max_edge":0.1,"min_edge":0.02}}""")));
    }

    [Fact]
    public async Task A_coarse_cube_is_warned_of()
    {
        var (carve, _) = await StartAsync();
        using var __ = carve;
        var body = Ok(await carve.CallToolAsync("displace", """{"source":{"noise":{"scale":0.5}},"amount":0.2}"""));
        Assert.Contains(body.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.StartsWith("the mesh is too coarse for the noise"));
    }

    [Fact]
    public async Task A_graph_s_greyscale_output_displaces_a_mapped_mesh()
    {
        File.WriteAllText(Path.Combine(Root, "ramp.texgraph"), RampGraph);
        var (carve, _) = await StartAsync();
        using var __ = carve;
        Ok(await carve.CallToolAsync("subdivide", """{"levels":2}"""));

        Assert.Contains("project_uvs", Refused(await carve.CallToolAsync("displace", """{"source":{"graph":"ramp.texgraph"},"amount":0.1}""")));

        Ok(await carve.CallToolAsync("project_uvs", """{"method":"box"}"""));
        var body = Ok(await carve.CallToolAsync("displace", """{"source":{"graph":"ramp.texgraph","output":"height"},"amount":0.1}"""));
        Assert.True(body.GetProperty("closed").GetBoolean());
        Assert.Equal(98, body.GetProperty("vertices").GetInt32());
        Assert.InRange(body.GetProperty("largest").GetDouble(), 0.01, 0.05);
    }

    [Fact]
    public async Task Each_refusal_names_what_is_wrong_and_changes_nothing()
    {
        File.WriteAllText(Path.Combine(Root, "ramp.texgraph"), RampGraph);
        var (carve, _) = await StartAsync();
        using var __ = carve;
        Ok(await carve.CallToolAsync("project_uvs", """{"method":"box"}"""));
        var before = Positions(Ok(await carve.CallToolAsync("get_mesh", "{}")));

        var missing = Refused(await carve.CallToolAsync("displace", """{"source":{"graph":"rock.texgraph"},"amount":0.1}"""));
        Assert.Contains("the .texgraph files in", missing);
        Assert.Contains("ramp.texgraph", missing);
        var colour = Refused(await carve.CallToolAsync("displace", """{"source":{"graph":"ramp.texgraph","output":"base_colour"},"amount":0.1}"""));
        Assert.Contains("base_colour is a colour output", colour);
        Assert.Contains("greyscale outputs are height", colour);
        Assert.Contains("has no roughness output", Refused(await carve.CallToolAsync("displace", """{"source":{"graph":"ramp.texgraph","output":"roughness"},"amount":0.1}""")));
        Assert.Contains("not both", Refused(await carve.CallToolAsync("displace", """{"source":{"graph":"ramp.texgraph","noise":{}},"amount":0.1}""")));
        Assert.Contains("source: required", Refused(await carve.CallToolAsync("displace", """{"amount":0.1}""")));
        Assert.Contains("amount: required", Refused(await carve.CallToolAsync("displace", """{"source":{"noise":{}}}""")));
        Assert.Contains("amount: is zero", Refused(await carve.CallToolAsync("displace", """{"source":{"noise":{}},"amount":0}""")));
        Assert.Contains("from -2147483648 to 2147483647, got 4294967296", Refused(await carve.CallToolAsync("displace", """{"source":{"noise":{"seed":4294967296}},"amount":0.1}""")));
        Assert.Contains("expected a finite number of metres, got 1e400", Refused(await carve.CallToolAsync("displace", """{"source":{"noise":{"scale":1e400}},"amount":0.1}""")));
        Assert.Contains("output, default height", Refused(await carve.CallToolAsync("displace", """{"source":{},"amount":0.1}""")));
        Assert.Contains("octaves", Refused(await carve.CallToolAsync("displace", """{"source":{"noise":{"octaves":12}},"amount":0.1}""")));
        Assert.Contains("source.noise.size", Refused(await carve.CallToolAsync("displace", """{"source":{"noise":{"size":2}},"amount":0.1}""")));
        Assert.Contains("selection: matches no vertex", Refused(await carve.CallToolAsync("displace", """{"source":{"noise":{}},"amount":0.1,"vertices":[]}""")));
        Assert.Contains("faces[9]", Refused(await carve.CallToolAsync("displace", """{"source":{"noise":{}},"amount":0.1,"faces":[9]}""")));
        Assert.Contains("group", Refused(await carve.CallToolAsync("displace", """{"source":{"noise":{}},"amount":0.1,"group":"lid"}""")));
        Assert.Contains("spin: not an argument of displace", Refused(await carve.CallToolAsync("displace", """{"source":{"noise":{}},"amount":0.1,"spin":1}""")));

        Assert.Equal(before, Positions(Ok(await carve.CallToolAsync("get_mesh", "{}"))));
    }

    /// <summary>A one-node graph whose grey output <c>h</c> is <paramref name="node"/>, a mesh node.</summary>
    private static string MeshGraph(string node) => $$"""
        { "version": 1, "size": 64, "seed": 0, "nodes": {
          "m": {{node}},
          "h": { "type": "output", "inputs": { "in": "m" }, "params": { "name": "h" } } } }
        """;

    private static string ByGraph(string file, string output = "h") =>
        $$"""{"source":{"graph":{{JsonSerializer.Serialize(file)}},"output":"{{output}}"},"amount":0.1,"midlevel":0,"axis":[0,1,0]}""";

    /// <summary>
    /// T-236: a mesh node is evaluated on the mesh being displaced. The mask of group <c>top</c> (the unit cube's face 3, at y = 1,
    /// tessellated flat) is 1 on the top and 0 elsewhere, so a vertex inside the top rises the whole amount, one inside any other face stays,
    /// and the cube's edges are not asked about (B-16); with no mesh bound the mask reads 1 everywhere
    /// and every vertex would rise the whole amount.
    /// </summary>
    [Fact]
    public async Task A_mesh_reading_graph_is_evaluated_on_the_mesh_before_it_moves()
    {
        File.WriteAllText(Path.Combine(Root, "top.texgraph"), MeshGraph("""{ "type": "mesh_mask", "params": { "group": "top" } }"""));
        var (carve, _) = await StartAsync();
        using var __ = carve;
        Ok(await carve.CallToolAsync("define_group", """{"name":"top","faces":[3]}"""));
        Ok(await carve.CallToolAsync("tessellate", """{"max_edge":0.3}"""));
        Ok(await carve.CallToolAsync("project_uvs", """{"method":"box"}"""));
        var before = At(Ok(await carve.CallToolAsync("get_mesh", "{}")));
        Ok(await carve.CallToolAsync("displace", ByGraph("top.texgraph")));
        var after = At(Ok(await carve.CallToolAsync("get_mesh", "{}")));
        var (middle, below) = (0, 0);
        for (var v = 0; v < before.Length; v++)
        {
            var rose = after[v][1] - before[v][1];
            var onSides = before[v].Count(c => c < 1e-4 || c > 1 - 1e-4);
            // A vertex on a cube edge is left out: its UVs are on island borders, where a sample reaches a touching island's texels (B-16).
            if (onSides > 1) continue;
            if (before[v][1] > 1 - 1e-4)
            {
                middle++;
                Assert.True(Math.Abs(rose - 0.1) < 1e-4, $"vertex {v} inside the top rose {rose}");
            }
            else
            {
                below++;
                Assert.True(Math.Abs(rose) < 1e-4, $"vertex {v} inside a side or the bottom rose {rose}");
            }
        }
        Assert.True(middle > 0 && below > 0, $"{middle} inside the top, {below} inside the others");
        static double[][] At(JsonElement mesh) => [.. mesh.GetProperty("vertices").EnumerateArray().Select(p => p.GetProperty("at").EnumerateArray().Select(c => c.GetDouble()).ToArray())];
    }

    /// <summary>
    /// T-236 (RV-90): weathered-iron's wear, a valid graph patina opens with no fault, displaces; so does a mesh node in a nested
    /// file; a mesh node with a bad parameter is a fault of its own, not an unknown type; a mask naming a group the mesh lacks, and
    /// a mesh with no UVs, are refused and change nothing.
    /// </summary>
    [Fact]
    public async Task A_mesh_reading_graph_displaces_and_its_real_faults_are_named_truly()
    {
        var weathered = Path.Combine(Path.GetDirectoryName(SamplePath())!, "graphs", "weathered-iron.texgraph");
        File.WriteAllText(Path.Combine(Root, "top.texgraph"), MeshGraph("""{ "type": "mesh_mask", "params": { "group": "top" } }"""));
        File.WriteAllText(Path.Combine(Root, "nested.texgraph"), """
            { "version": 2, "size": 64, "seed": 0, "nodes": {
              "inner": { "type": "graph", "params": { "path": "top.texgraph" } },
              "h": { "type": "output", "inputs": { "in": "inner.h" }, "params": { "name": "h" } } } }
            """);
        File.WriteAllText(Path.Combine(Root, "bad.texgraph"), MeshGraph("""{ "type": "mesh_curvature", "params": { "width": -1 } }"""));
        File.WriteAllText(Path.Combine(Root, "lid.texgraph"), MeshGraph("""{ "type": "mesh_mask", "params": { "group": "lid" } }"""));
        var (carve, _) = await StartAsync();
        using var __ = carve;
        var bare = Positions(Ok(await carve.CallToolAsync("get_mesh", "{}")));
        Assert.Contains("no UVs", Refused(await carve.CallToolAsync("displace", ByGraph("top.texgraph"))));
        Assert.Equal(bare, Positions(Ok(await carve.CallToolAsync("get_mesh", "{}"))));

        Ok(await carve.CallToolAsync("define_group", """{"name":"top","faces":[3]}"""));
        Ok(await carve.CallToolAsync("subdivide", """{"levels":2}"""));
        Ok(await carve.CallToolAsync("project_uvs", """{"method":"box"}"""));
        var before = Positions(Ok(await carve.CallToolAsync("get_mesh", "{}")));
        var lid = Refused(await carve.CallToolAsync("displace", ByGraph("lid.texgraph")));
        Assert.Contains("source.graph: ", lid);
        Assert.Contains("'lid'", lid);
        var bad = Refused(await carve.CallToolAsync("displace", ByGraph("bad.texgraph")));
        Assert.Contains("fault", bad);
        Assert.DoesNotContain("unknown type", bad);
        // Every other check comes before the mesh is read: a zero amount is told, not the missing group.
        var both = Refused(await carve.CallToolAsync("displace", ByGraph("lid.texgraph").Replace("\"amount\":0.1", "\"amount\":0")));
        Assert.Contains("amount", both);
        Assert.DoesNotContain("'lid'", both);
        Assert.Equal(before, Positions(Ok(await carve.CallToolAsync("get_mesh", "{}"))));

        // The nested file's mask is bound to the mesh as the top file's is: the same positions, which the unbound mask (1 everywhere) would not give.
        Ok(await carve.CallToolAsync("displace", ByGraph("top.texgraph")));
        var direct = Positions(Ok(await carve.CallToolAsync("get_mesh", "{}")));
        Ok(await carve.CallToolAsync("undo", "{}"));
        Ok(await carve.CallToolAsync("displace", ByGraph("nested.texgraph")));
        Assert.Equal(direct, Positions(Ok(await carve.CallToolAsync("get_mesh", "{}"))));
        Ok(await carve.CallToolAsync("undo", "{}"));
        var worn = Ok(await carve.CallToolAsync("displace", ByGraph(weathered, "wear")));
        Assert.True(worn.GetProperty("largest").GetDouble() > 0);
        Assert.NotEqual(before, Positions(Ok(await carve.CallToolAsync("get_mesh", "{}"))));
        Ok(await carve.CallToolAsync("undo", "{}"));

        // Every face laid on one planar view: the UVs overlap, which a mesh-reading graph cannot be baked on.
        Ok(await carve.CallToolAsync("project_uvs", """{"method":"planar"}"""));
        var overlapped = Positions(Ok(await carve.CallToolAsync("get_mesh", "{}")));
        Assert.Contains("source.graph: mesh 'mesh': ", Refused(await carve.CallToolAsync("displace", ByGraph("top.texgraph"))));
        Assert.Equal(overlapped, Positions(Ok(await carve.CallToolAsync("get_mesh", "{}"))));
    }

    /// <summary>
    /// T-236 (RV-108): the graph is bound to the mesh displace names, not the model's first, and occlusion is cast against every
    /// mesh. Mesh 'box' (a cube with no group 'top') comes first; mesh 'cube' is displaced by its own top mask. Then by occlusion
    /// alone, with a plate 0.05 above the cube's top: the top's middle, under the plate, rises less than the bottom's middle,
    /// which nothing faces; cast against the cube alone, both would be open and rise alike.
    /// </summary>
    [Fact]
    public async Task The_graph_reads_the_named_mesh_and_its_occlusion_sees_every_mesh()
    {
        File.WriteAllText(Path.Combine(Root, "top.texgraph"), MeshGraph("""{ "type": "mesh_mask", "params": { "group": "top" } }"""));
        File.WriteAllText(Path.Combine(Root, "open.texgraph"), MeshGraph("""{ "type": "mesh_occlusion", "params": { "rays": 32, "reach": 0.5 } }"""));
        var (carve, tools) = await StartAsync(mesh: null);
        using var __ = carve;
        var cube = Cube(tools);
        var faces = cube.IndexOf("\"faces\"", StringComparison.Ordinal);
        // 'box' is the cube moved whole 3 m along x, clear of the cube and the plate: only the vertices' x changes.
        Ok(await carve.CallToolAsync("define_mesh", (cube[..faces].Replace("[0,", "[3,").Replace("[1,", "[4,") + cube[faces..]).Replace("{\"vertices\"", "{\"name\":\"box\",\"vertices\"")));
        Ok(await carve.CallToolAsync("define_mesh", cube.Replace("{\"vertices\"", "{\"name\":\"cube\",\"vertices\"")));
        Ok(await carve.CallToolAsync("define_group", """{"mesh":"cube","name":"top","faces":[3]}"""));
        Ok(await carve.CallToolAsync("tessellate", """{"mesh":"cube","max_edge":0.25}"""));
        Ok(await carve.CallToolAsync("project_uvs", """{"mesh":"cube","method":"box"}"""));
        var body = Ok(await carve.CallToolAsync("displace", OnCube(ByGraph("top.texgraph"))));
        Assert.True(body.GetProperty("largest").GetDouble() > 0.099);
        Ok(await carve.CallToolAsync("undo", "{}"));

        Ok(await carve.CallToolAsync("define_mesh", """{"name":"plate","vertices":[[-1,1.05,-1],[-1,1.05,2],[2,1.05,2],[2,1.05,-1]],"faces":[[0,1,2,3],[0,3,2,1]]}"""));
        var before = At(Ok(await carve.CallToolAsync("get_mesh", """{"mesh":"cube"}""")));
        Ok(await carve.CallToolAsync("displace", OnCube(ByGraph("open.texgraph"))));
        var after = At(Ok(await carve.CallToolAsync("get_mesh", """{"mesh":"cube"}""")));
        var (top, bottom) = (Nearest(before, 1), Nearest(before, 0));
        var (topRose, bottomRose) = (after[top][1] - before[top][1], after[bottom][1] - before[bottom][1]);
        Assert.True(bottomRose > 0.09 && topRose < bottomRose - 0.02, $"the top's middle rose {topRose}, the bottom's {bottomRose}");
        // The vertex on the face y = level nearest its middle, at most 0.2 from it.
        static int Nearest(double[][] at, double level)
        {
            var best = Enumerable.Range(0, at.Length).Where(v => at[v][1] == level).MinBy(v => Math.Abs(at[v][0] - 0.5) + Math.Abs(at[v][2] - 0.5));
            Assert.True(Math.Abs(at[best][0] - 0.5) + Math.Abs(at[best][2] - 0.5) < 0.2, $"no vertex near the middle of y = {level}");
            return best;
        }
        static string OnCube(string arguments) => arguments.Replace("{\"source\"", "{\"mesh\":\"cube\",\"source\"");
        static double[][] At(JsonElement mesh) => [.. mesh.GetProperty("vertices").EnumerateArray().Select(p => p.GetProperty("at").EnumerateArray().Select(c => Math.Round(c.GetDouble(), 6)).ToArray())];
    }

    private const string SchemaHash = "9397C762FEF558E769D0BF77DACEC0C5576244DF97444B7A91B3A9B2C78E179D";

    /// <summary>
    /// RV-109, RV-110: the checks run before the bake move nothing. On the L-block subdivided 3 levels, a mesh-reading graph whose
    /// output is 0 everywhere, at amount -0.3 and midlevel 0, and one whose output is 1, at amount 0.3 and midlevel 1, each move no vertex
    /// and are made; a stand-in of any one height other than the midlevel would have sunk every vertex in one of them, folding a face.
    /// </summary>
    [Fact]
    public async Task The_checks_before_the_bake_refuse_nothing_the_displace_would_make()
    {
        File.WriteAllText(Path.Combine(Root, "none.texgraph"), """
            { "version": 1, "size": 64, "seed": 0, "nodes": {
              "curv": { "type": "mesh_curvature", "params": { "width": 0.02 } },
              "flat": { "type": "levels", "inputs": { "in": "curv" }, "params": { "out_high": 0, "out_low": 0 } },
              "h": { "type": "output", "inputs": { "in": "flat" }, "params": { "name": "h" } } } }
            """);
        File.WriteAllText(Path.Combine(Root, "full.texgraph"), File.ReadAllText(Path.Combine(Root, "none.texgraph"))
            .Replace("\"out_high\": 0, \"out_low\": 0", "\"out_high\": 1, \"out_low\": 1"));
        var (carve, _) = await StartAsync(SaveOpenToolTests.MeshJson(TestMeshes.LBlock()));
        using var __ = carve;
        Ok(await carve.CallToolAsync("subdivide", """{"levels":3}"""));
        Ok(await carve.CallToolAsync("project_uvs", """{"method":"box"}"""));
        var before = Positions(Ok(await carve.CallToolAsync("get_mesh", "{}")));
        foreach (var call in new[] { """{"source":{"graph":"none.texgraph","output":"h"},"amount":-0.3,"midlevel":0}""", """{"source":{"graph":"full.texgraph","output":"h"},"amount":0.3,"midlevel":1}""" })
        {
            Assert.Equal(0, Ok(await carve.CallToolAsync("displace", call)).GetProperty("largest").GetDouble());
            Assert.Equal(before, Positions(Ok(await carve.CallToolAsync("get_mesh", "{}"))));
        }
    }

    /// <summary>T-236 (RV-90): displace's tools/list entry as served: its description is the tool's text, and its whole input schema.</summary>
    [Fact]
    public async Task Displaces_tools_list_entry_is_pinned()
    {
        var (carve, tools) = await StartAsync(mesh: null);
        using var __ = carve;
        Assert.Equal(carve::Carve.Server.DisplaceTool.Text, Description(tools, "displace"));
        // The whole input schema, every property's type, bounds and description, by its SHA-256; the message carries the schema to read.
        var schema = Tool(tools, "displace").GetProperty("inputSchema").GetRawText();
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(schema)));
        Assert.True(SchemaHash == hash, $"displace's input schema changed; if that is meant, pin {hash}. It is now: {schema}");
    }

    [Fact]
    public async Task A_group_or_faces_displace_only_their_corners()
    {
        var (carve, _) = await StartAsync();
        using var __ = carve;
        Ok(await carve.CallToolAsync("define_group", """{"name":"top","faces":[3]}"""));
        var body = Ok(await carve.CallToolAsync("displace", """{"source":{"noise":{"seed":3}},"amount":0.2,"group":"top","axis":[0,1,0]}"""));
        Assert.Equal("""{"count":4,"first":[2,3,6,7]}""", body.GetProperty("moved").GetRawText());
    }

    [Fact]
    public async Task Pin_border_on_the_tessellated_dais_moves_only_the_inside_and_the_errors_change_nothing()
    {
        var (carve, _) = await StartAsync();
        using var __ = carve;
        Ok(await carve.CallToolAsync("define_mesh", TestMeshes.DaisDefineMesh()));
        Ok(await carve.CallToolAsync("define_group", """{"name":"wear","faces":[0,1]}"""));
        Ok(await carve.CallToolAsync("tessellate", """{"max_edge":0.75,"group":"wear"}"""));
        var before = TextOf(await carve.CallToolAsync("get_mesh", "{}"));
        foreach (var bad in new[] { """{"source":{"noise":{}},"amount":0.3,"pin_border":true}""", """{"source":{"noise":{}},"amount":0.3,"pin_border":true,"vertices":[0]}""", """{"source":{"noise":{}},"amount":0.3,"pin_border":"yes","group":"wear"}""" })
            Assert.NotEmpty(Refused(await carve.CallToolAsync("displace", bad)));
        Assert.Equal(before, TextOf(await carve.CallToolAsync("get_mesh", "{}")));

        var pinned = Ok(await carve.CallToolAsync("displace", """{"source":{"noise":{"seed":3}},"amount":0.3,"axis":[0,1,0],"group":"wear","pin_border":true,"verbosity":"full"}"""));
        Ok(await carve.CallToolAsync("undo", "{}"));
        var free = Ok(await carve.CallToolAsync("displace", """{"source":{"noise":{"seed":3}},"amount":0.3,"axis":[0,1,0],"group":"wear","verbosity":"full"}"""));
        Assert.True(pinned.GetProperty("closed").GetBoolean());
        Assert.True(pinned.GetProperty("moved").GetArrayLength() < free.GetProperty("moved").GetArrayLength());
    }
}
