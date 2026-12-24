using System.Text.Json;
using Carve.Debug;
using static Carve.Scenario.Replay.Replay;

namespace Carve.Scenario.Replay;

/// <summary>
/// Stage 1: every model-changing tool once, on small models of its own, then save A, save_script, clear, run_script, save B, A == B
/// byte for byte, and the front render before and after equal. The coverage rule is here: tools/list must hold nothing that is in
/// neither list, and every model-changing tool must be a statement of the exported script.
/// </summary>
internal sealed class EveryToolStage : IReplayStage
{
    /// <summary>The tools this stage calls: each must be a statement of the script it exports.</summary>
    public static readonly string[] ModelChanging =
    [
        "define_mesh", "primitive", "wall", "prism", "sweep", "move", "rotate", "scale", "mirror", "extrude", "delete", "merge_faces", "bridge", "plane_cut", "loop_cut", "bevel", "solidify", "knife", "align", "subdivide", "tessellate", "decimate",
        "displace", "bulge", "unwrap", "project_uvs", "pack_uvs", "set_uvs", "set_colour", "define_material", "set_material", "use_entry", "define_layer", "move_layer", "delete_layer", "set_shading", "mark_edges",
        "define_group", "define_part", "keep_level", "define_skeleton", "set_weights", "weigh", "define_clip", "delete_clip",
        "define_target", "delete_target", "open", "clear", "run_script", "detach", "delete_mesh", "relate", "unrelate", "define_lod", "delete_lod", "set_collision",
    ];

    /// <summary>The tools that change nothing in the model, or that a script refuses (undo), so are no statement.</summary>
    public static readonly string[] NotModelChanging =
    [
        "undo", "save", "save_script", "export", "bake", "check", "select", "section", "measure", "cast_ray", "render", "render_glb", "help",
        "get_mesh", "get_parts", "get_skeleton", "get_weights", "get_clips",
    ];

    /// <summary>The exported script and the file A, for stage 5 to break.</summary>
    public static string ScriptText = "";
    public static byte[] FileA = [];
    public static string ScriptPath = "";
    public static string WorkFolder = "";

    public async Task RunAsync(ScenarioDriver d)
    {
        var inputs = Dir(d, "inputs");
        var work = WorkFolder = Dir(d, "work");
        var scripts = Dir(d, "scripts");
        File.Copy(Sample("textures/iron-base.png"), Path.Combine(inputs, "iron-base.png"), true);
        File.Copy(Sample("graphs/floor-tiles.texgraph"), Path.Combine(inputs, "floor-tiles.texgraph"), true);
        var cubeFile = Path.Combine(inputs, "cube.carve");
        var leanFile = Path.Combine(inputs, "cube-lean.carve");

        // The files the session reads: a cube, and the same cube with its top moved. Built, then thrown away by clear.
        await DefineCube(d, "cube");
        await Save(d, cubeFile);
        await Ok(d, "move", new { mesh = "cube", faces = new[] { 3 }, by = new[] { 0, 0.5, 0 } });
        await Save(d, leanFile);

        // The session. The cube comes in by open (one mesh of a file), the rest are defined.
        await Ok(d, "clear", new { });
        await Ok(d, "open", new { path = cubeFile, mesh = "cube" });
        await Ok(d, "loop_cut", new { mesh = "cube", edge = new[] { 0, 3 }, at = new[] { 0.5 } });
        await Ok(d, "bevel", new { mesh = "cube", edges = new[] { new[] { 0, 1 } }, width = 0.1, segments = 2 });
        await Ok(d, "merge_faces", new { mesh = "cube", faces = new[] { 1, 7 } });
        await Ok(d, "move", new { mesh = "cube", faces = new[] { 3 }, by = new[] { 0, 0.5, 0 } });
        await Ok(d, "rotate", new { mesh = "cube", faces = new[] { 3 }, axis = "y", angle = 45 });
        await Ok(d, "scale", new { mesh = "cube", faces = new[] { 3 }, by = new[] { 0.5, 1, 0.5 } });

        // A plate: a quad extruded, coloured, grouped, smooth, an edge marked, UVs projected and one face's set.
        await Ok(d, "define_mesh", Json("""{"name":"strip","vertices":[[0,0,0],[1,0,0],[1,1,0],[0,1,0]],"faces":[[0,1,2,3]]}"""));
        await Ok(d, "solidify", new { mesh = "strip", thickness = 0.02 });
        await Ok(d, "define_mesh", Json("""{"name":"plate","vertices":[[3,0,0],[5,0,0],[5,0,2],[3,0,2]],"faces":[[0,3,2,1]]}"""));
        await Ok(d, "extrude", new { mesh = "plate", faces = new[] { 0 }, distance = 0.2 });
        await Ok(d, "set_colour", new { mesh = "plate", colour = "#C8503C", faces = new[] { 0 } });
        await Ok(d, "define_group", new { name = "top", mesh = "plate", faces = new[] { 0, 1 } });
        await Ok(d, "set_shading", new { mesh = "plate", shading = "smooth" });
        await Ok(d, "mark_edges", new { mesh = "plate", edges = new[] { new[] { 0, 1 } } });
        await Ok(d, "project_uvs", new { mesh = "plate", method = "box" });
        await Ok(d, "set_uvs", new { mesh = "plate", faces = new[] { new { face = 0, uv = new[] { new[] { 0, 0 }, new[] { 1, 0 }, new[] { 1, 1 }, new[] { 0, 1 } } } } });
        // unwrap (B-25): render refuses a layered material on overlapping UVs, and the box projection overlaps.
        await Ok(d, "unwrap", new { mesh = "plate" });
        await Ok(d, "define_material", new { name = "iron", roughness = 0.25, base_colour_texture = Path.Combine(inputs, "iron-base.png") });
        await Ok(d, "set_material", new { mesh = "plate", material = "iron", faces = new[] { 1 } });
        // Slot parameters (M-47, T-390): a small graph with a string parameter, written here, labelled by the slot; the script keeps `parameters` as given.
        File.Copy(Sample("fonts/IBMPlexSans-Bold.ttf"), Path.Combine(inputs, "IBMPlexSans-Bold.ttf"), true);
        File.WriteAllText(Path.Combine(inputs, "label.texgraph"),
            """{ "version": 2, "size": 64, "seed": 0, "parameters": { "label": { "value": "A", "drives": ["t.text"] } }, "nodes": { "t": { "type": "text", "params": { "box": [0.1, 0.1, 0.8, 0.8], "font": "IBMPlexSans-Bold.ttf", "size": 0.6 } }, "o": { "type": "output", "inputs": { "in": "t" }, "params": { "role": "base_colour" } } } }""");
        await Ok(d, "define_material", new { name = "tag", base_colour_texture = new { graph = Path.Combine(inputs, "label.texgraph"), output = "base_colour", size = 64, parameters = new { label = "B" } } });
        // An atlas entry (M-49, T-402): a 4-entry atlas of label.texgraph written here, on a small key whose top shows entry C.
        File.WriteAllText(Path.Combine(inputs, "four.texgraph"),
            """{ "version": 2, "size": 64, "seed": 0, "nodes": { "o": { "type": "output", "inputs": { "in": "keys.base_colour" }, "params": { "role": "base_colour" } }, "keys": { "type": "atlas", "params": { "cell": 16, "padding": 4, "size": 64, "graph": "label.texgraph", "entries": [ { "name": "A", "parameters": { "label": "A" } }, { "name": "B", "parameters": { "label": "B" } }, { "name": "C", "parameters": { "label": "C" } }, { "name": "D", "parameters": { "label": "D" } } ] } } } }""");
        await Ok(d, "primitive", new { kind = "box", name = "key", size = new[] { 0.2, 0.1, 0.2 }, centre = new[] { -3, 0, 0 } });
        await Ok(d, "project_uvs", new { mesh = "key", method = "box" });
        await Ok(d, "define_material", new { name = "legends", base_colour_texture = new { graph = Path.Combine(inputs, "four.texgraph"), output = "base_colour", size = 64 } });
        await Ok(d, "set_material", new { mesh = "key", material = "legends", faces = new[] { 0, 1, 2, 3, 4, 5 } });
        await Ok(d, "use_entry", new { mesh = "key", entry = "C", faces = new[] { 3 } });
        // Layers (M-30, T-267): two on iron, the second moved under the first, the first replaced (by name, to index 1), a third added and removed.
        await Ok(d, "define_layer", new { material = "iron", name = "rust", base_colour = "#8B4A22", roughness = 1, mode = "multiply", mask = new { faces = new Dictionary<string, int[]> { ["plate"] = [1] } } });
        await Ok(d, "define_layer", new { material = "iron", name = "paint", base_colour = "#2E5E3A", opacity = 0.8, mask = new { group = "top", map = new { occlusion = new { rays = 16, reach = 0.1 }, range = new[] { 0.5, 0.9 }, invert = true } } });
        await Ok(d, "move_layer", new { material = "iron", name = "paint", index = 0 });
        // paint replaced by name with an index: define_layer's replace and index paths are journalled and replayed.
        await Ok(d, "define_layer", new { material = "iron", name = "paint", base_colour = "#2E5E3A", opacity = 0.5, index = 1, mask = new { group = "top" } });
        await Ok(d, "define_layer", new { material = "iron", name = "scratch", metallic = 1, mask = new { material = "iron" } });
        await Ok(d, "delete_layer", new { material = "iron", name = "scratch" });

        // A generated shape: a cylinder post, its seams and UVs made by the tool.
        await Ok(d, "primitive", new { kind = "cylinder", name = "post", radius = 0.2, height = 2, segments = 8, rings = 2, centre = new[] { 6, 1, 0 } });
        // align (T-306): the post rests on the plate's top, a little apart.
        await Ok(d, "align", new { mesh = "post", axis = "y", side = "min", to = new { mesh = "plate", side = "max" }, gap = 0.05 });

        // A wall with a window and a door.
        await Ok(d, "wall", new { name = "partition", length = 4, height = 2.5, thickness = 0.3, openings = new[] { new { x = 0.6, y = 1.0, width = 1.0, height = 1.2 }, new { x = 2.6, y = 0.0, width = 0.9, height = 2.1 } } });

        // T-298: the wall is marked tiling, so check is silent on it, and the flag must survive the replay below.
        if (JsonDocument.Parse(await Ok(d, "check", new { mesh = "partition" })).RootElement.GetProperty("warnings").GetArrayLength() > 0)
            Note("tiling: check should say nothing on the wall");

        // T-285: a prism, once outward (an L with a hole) and once inward.
        await Ok(d, "prism", Json("""{"name":"beam","outline":[[0,0],[2,0],[2,1],[1,1],[1,2],[0,2]],"holes":[[[0.2,0.2],[0.6,0.2],[0.6,0.6],[0.2,0.6]]],"depth":0.4}"""));
        await Ok(d, "prism", Json("""{"name":"alcove","outline":[[0,0],[0.8,0],[0.8,1],[0,1]],"depth":0.4,"inward":true}"""));
        // A sweep, closed (an L-section frame, wound inward as an interior mesh) and open (an octagon handle).
        await Ok(d, "sweep", new { name = "frame", outline = new[] { new[] { 0.0, 0 }, new[] { 0.06, 0.0 }, new[] { 0.06, 0.02 }, new[] { 0.02, 0.02 }, new[] { 0.02, 0.06 }, new[] { 0.0, 0.06 } }, path = new[] { new[] { 0.0, 0, 0 }, new[] { 1.2, 0.0, 0 }, new[] { 1.2, 0.8, 0.0 }, new[] { 0.0, 0.8, 0 } }, closed = true, up = new[] { 0, 0, 1 }, inward = true });
        await Ok(d, "sweep", new { name = "handle", outline = new[] { new[] { 0.02, 0.0 }, new[] { 0.0, 0.02 }, new[] { -0.02, 0.0 }, new[] { 0.0, -0.02 } }, path = new[] { new[] { 0.0, 0, 0 }, new[] { 0.25, 0.0, 0 }, new[] { 0.35, 0.0, 0.2 }, new[] { 0.35, 0.0, 0.45 } } });

        // One cube each for the cuts that change a mesh's ids.
        await DefineCube(d, "cut");
        await Ok(d, "plane_cut", new { mesh = "cut", point = new[] { 0, 0.5, 0 }, normal = new[] { 0, 1, 0 }, keep = "below" });
        await DefineCube(d, "carved");
        await Ok(d, "knife", new { mesh = "carved", points = new[] { new[] { 0.35, 0, 1 }, new[] { 0.35, 0.7, 1 }, new[] { 0.65, 0.7, 1 }, new[] { 0.65, 0, 1 } } });
        await DefineCube(d, "holed");
        await Ok(d, "delete", new { mesh = "holed", faces = new[] { 3 } });
        await Ok(d, "define_mesh", Json(Squares.Replace("{\"vertices\"", "{\"name\":\"bridged\",\"vertices\"")));
        await Ok(d, "bridge", new { mesh = "bridged", loops = new[] { new[] { 0, 1, 2, 3 }, new[] { 4, 5, 6, 7 } } });
        await DefineCube(d, "halved");
        await Ok(d, "delete", new { mesh = "halved", faces = new[] { 4 } });
        await Ok(d, "mirror", new { mesh = "halved", axis = "x" });
        await DefineCube(d, "fine");
        await Ok(d, "subdivide", new { mesh = "fine", levels = 2 });
        await Ok(d, "displace", new { mesh = "fine", source = new { noise = new { seed = 7, scale = 0.35, octaves = 5 } }, amount = 0.2 });
        await DefineCube(d, "tiled");
        await Ok(d, "define_group", new { mesh = "tiled", name = "dense", faces = new[] { 1 } });
        await Ok(d, "tessellate", new { mesh = "tiled", max_edge = 0.25, faces = new[] { 1 } });
        // The group follows face 1's pieces, whose inner points are flat and so collapse: a real decimate, not a no-op.
        await Ok(d, "decimate", new { mesh = "tiled", tolerance = 0.01, group = "dense" });
        await Ok(d, "project_uvs", new { mesh = "tiled", method = "box" });
        await Ok(d, "displace", new { mesh = "tiled", source = new { graph = Path.Combine(inputs, "floor-tiles.texgraph"), output = "height" }, amount = 0.05 });
        await DefineCube(d, "domed");
        await Ok(d, "define_group", new { mesh = "domed", name = "top", faces = new[] { 3 } });
        await Ok(d, "tessellate", new { mesh = "domed", max_edge = 0.25, faces = new[] { 3 } });
        await Ok(d, "bulge", new { mesh = "domed", group = "top", depth = 0.1 });
        await DefineCube(d, "flat");
        var edges = new[] { new[] { 0, 1 }, new[] { 1, 2 }, new[] { 2, 3 }, new[] { 3, 0 }, new[] { 4, 5 }, new[] { 5, 6 }, new[] { 6, 7 }, new[] { 7, 4 }, new[] { 0, 4 }, new[] { 1, 5 }, new[] { 2, 6 }, new[] { 3, 7 } };
        await Ok(d, "mark_edges", new { mesh = "flat", edges, seam = true });
        await Ok(d, "unwrap", new { mesh = "flat" });
        await Ok(d, "pack_uvs", new { meshes = new[] { "plate", "flat" }, size = 256, gutter = 2 });

        // Targets: by positions, from a file and one deleted again.
        await DefineCube(d, "morph");
        await Ok(d, "define_target", new { mesh = "morph", name = "Bulge", positions = new Dictionary<string, double[]> { ["2"] = [1.1, 1.3, -0.1], ["3"] = [-0.1, 1.3, -0.1], ["6"] = [1.1, 1.3, 1.1], ["7"] = [-0.1, 1.3, 1.1] } });
        await Ok(d, "define_target", new { mesh = "morph", name = "Lean", file = leanFile, file_mesh = "cube" });
        await Ok(d, "define_target", new { mesh = "morph", name = "Tmp", positions = new Dictionary<string, double[]> { ["0"] = [0, 0, -0.1] } });
        await Ok(d, "delete_target", new { mesh = "morph", name = "Tmp" });

        // A rig of three bones, weights, a clip, and a second clip deleted again.
        await Ok(d, "define_skeleton", Json("""{"bones":[{"name":"hips","parent":null,"position":[0,1,0],"rotation":[0,0,0,1]},{"name":"spine","parent":"hips","position":[0,0.3,0],"rotation":[0,0,0,1]},{"name":"head","parent":"spine","position":[0,0.4,0],"rotation":[0,0,0,1]}]}"""));
        await Ok(d, "set_weights", new { mesh = "plate", vertices = new[] { 0, 1, 2, 3 }, weights = new { spine = 1 } });
        await Ok(d, "weigh", new { mesh = "cut" });
        const string Keys = """[{"time":0,"value":[0,0,0,1]},{"time":0.5,"value":[0,0,0.70710677,0.70710677]},{"time":1,"value":[0,0,0,1]}]""";
        await Ok(d, "define_clip", Json("{\"name\":\"wave\",\"duration\":1,\"loop\":true,\"channels\":{\"spine\":{\"rotation\":{\"interpolation\":\"LINEAR\",\"keys\":" + Keys + "}}}}"));
        await Ok(d, "define_clip", Json("{\"name\":\"tmp\",\"duration\":1,\"loop\":true,\"channels\":{\"spine\":{\"rotation\":{\"interpolation\":\"LINEAR\",\"keys\":" + Keys + "}}}}"));
        await Ok(d, "delete_clip", new { name = "tmp" });

        // The part tree: an instance of the cube, and every part's geometry kept as level 0.
        await Ok(d, "define_part", new { part = "cube_twin", instance_of = "cube", translation = new[] { 0, 0, 3 }, moves = true });
        await Ok(d, "keep_level", new { level = 0 });

        // A nested run (T-246): a script that runs another from a subfolder of its own, with params; journalled as one run_script.
        // T-247: a script changes only what it made, so the inner script makes its own two quads, and the record keeps them.
        var nest = Dir(d, "inputs/nest/inner");
        File.WriteAllText(Path.Combine(nest, "inner.carvescript"), "# Two quads beside the plate, one face of the first grouped.\nparam face = 0\n"
            + "define_mesh(name: \"nested\", vertices: [[6, 0, 0], [7, 0, 0], [7, 0, 1], [6, 0, 1]], faces: [[0, 3, 2, 1]])\n"
            + "define_mesh(name: \"loose\", vertices: [[8, 0, 0], [9, 0, 0], [9, 0, 1], [8, 0, 1]], faces: [[0, 3, 2, 1]])\n"
            + "define_group(name: \"nested\", mesh: \"nested\", faces: [face])\n");
        File.WriteAllText(Path.Combine(inputs, "nest", "outer.carvescript"), "param face = 0\nrun_script(path: \"inner/inner.carvescript\", params: {\"face\": face})\n");
        await Ok(d, "run_script", new { path = Path.Combine(inputs, "nest", "outer.carvescript"), @params = new { face = 0 } });
        // detach (T-247): one of the inner script's quads is hand-made from here on.
        await Ok(d, "detach", new { meshes = new[] { "loose" } });
        // delete_mesh (T-261): a scratch quad made by hand and removed whole.
        await Ok(d, "define_mesh", new { name = "scratch", vertices = new[] { new[] { 0, 0, 5 }, new[] { 1, 0, 5 }, new[] { 1, 0, 6 }, new[] { 0, 0, 6 } }, faces = new[] { new[] { 0, 3, 2, 1 } } });
        // T-283: a mesh marked interior, a closed box wound inward, so the replay covers the flag.
        await Ok(d, "define_mesh", Json("""{"name":"niche","interior":true,"vertices":[[0,0,8],[1,0,8],[1,1,8],[0,1,8],[0,0,9],[1,0,9],[1,1,9],[0,1,9]],"faces":[[0,1,2,3],[4,7,6,5],[0,4,5,1],[3,2,6,7],[0,3,7,4],[1,5,6,2]]}"""));
        await Ok(d, "delete_mesh", new { mesh = "scratch" });
        // relate and unrelate (T-337): relationships between parts, so the file's version 14 replays; one dropped again.
        await Ok(d, "relate", new { name = "post-down", kind = "rests_on", a = "post" });
        await Ok(d, "relate", new { name = "twin-clear", kind = "clear_of", a = "cube_twin", b = "post", min = 0.25, tolerance = 0.002 });
        await Ok(d, "relate", new { name = "tmp", kind = "symmetric", a = "cube", b = "cube_twin", axis = "z", at = 1.5 });
        await Ok(d, "unrelate", new { name = "tmp" });
        // define_lod, delete_lod and set_collision (T-328): LODs and the collision level, so the file's version 16 replays; one LOD dropped again.
        await Ok(d, "define_lod", new { lod = 0, budget = 5000 });
        await Ok(d, "define_lod", new { lod = 1, budget = 100, cuts = new object[] { new { part = "post", level = 0 }, new { depth = 0, level = 0 } } });
        await Ok(d, "define_lod", new { lod = 2, cuts = new object[] { new { part = "post", drop = true } } });
        await Ok(d, "delete_lod", new { lod = 2 });
        await Ok(d, "set_collision", new { level = 0 });

        // Save A and look at the model from the front, then export, clear and replay.
        var a = FileA = await Save(d, Path.Combine(work, "a.carve"));
        var before = await d.CaptureAsync("replay-before", new { view = "front" });
        var script = ScriptText = await Script(d, ScriptPath = Path.Combine(scripts, "every-tool.carvescript"));

        // Coverage: tools/list against the two lists, and each model-changing tool a statement of the script.
        var served = (await d.ListToolsAsync()).Select(t => t.Name).ToList();
        foreach (var tool in served.Where(t => !ModelChanging.Contains(t) && !NotModelChanging.Contains(t)))
            Note($"coverage: tool '{tool}' is in neither ModelChanging nor NotModelChanging (EveryToolStage.cs): add it to one, and call it here if it changes the model");
        foreach (var tool in ModelChanging.Concat(NotModelChanging).Where(t => !served.Contains(t)))
            Note($"coverage: '{tool}' is in a list of EveryToolStage.cs but tools/list has no such tool");
        var statements = Tools(script);
        foreach (var tool in ModelChanging.Where(t => !statements.Contains(t)))
            Note($"coverage: model-changing tool '{tool}' is not a statement of the exported script");
        foreach (var tool in statements.Distinct().Where(t => !ModelChanging.Contains(t)))
            Note($"coverage: statement '{tool}' is not in ModelChanging");

        await Ok(d, "clear", new { });
        await Ok(d, "run_script", new { path = ScriptPath });
        var b = await Save(d, Path.Combine(work, "b.carve"));
        Equal("replay: B has A's length", a.Length, b.Length);
        if (!Same(a, b)) Note($"replay: b.carve differs from a.carve (first at byte {a.AsSpan().CommonPrefixLength(b)})");
        var after = await d.CaptureAsync("replay-after", new { view = "front" });
        // Two empty frames are byte-equal too: some 1 % of the frame must differ by over 40 from the sky at its row's left edge.
        var drawn = 0;
        for (var y = 0; y < before.Height; y++)
            for (var x = 0; x < before.Width; x++)
                if (Math.Abs(before.Pixel(x, y).R - before.Pixel(0, y).R) + Math.Abs(before.Pixel(x, y).G - before.Pixel(0, y).G) + Math.Abs(before.Pixel(x, y).B - before.Pixel(0, y).B) > 40) drawn++;
        if (drawn < before.Width * before.Height / 100) Note($"replay: the front render shows little or nothing drawn ({drawn} pixels differ from the sky)");
        if (!Same(before.Pixels, after.Pixels)) Note("replay: the front render after replay differs from before");
    }
}
