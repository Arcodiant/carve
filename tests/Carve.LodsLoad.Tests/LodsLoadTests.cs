using System.Numerics;
using System.Text;
using System.Text.Json;
using Carve.LoadChecks;
using Carve.ModelViewer.Tests;
using Carve.Rover;
using Empyrean;
using Xunit;
using CarveFile = Carve.Core.CarveFile;
using CarveModel = Carve.Core.Model;

namespace Carve.LodsLoad.Tests;

/// <summary>
/// What a game sees of the exported rover's LOD chain, and what the viewer drew of each level: the last step of suite <c>scenario-lods</c>. The run folder
/// comes from <c>CARVE_LODS_RUN</c>, which <c>scripts/run-lods-scenario.ps1</c> sets; with it unset every test is skipped (the script fails a run that skipped one).
/// </summary>
[Trait("Tier", "regression")]
public class LodsLoadTests
{
    private static readonly string? Run = Environment.GetEnvironmentVariable("CARVE_LODS_RUN");

    private static string RunFolder => Run ?? throw new InvalidOperationException("CARVE_LODS_RUN is unset");

    private static readonly string[] Groups = ["rover-lods", "Mast", "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR"];

    private static ParsedModel Load(string file) => RunContent.Loader(RunFolder).Load(new ContentPath("models/" + file), new ModelParseOptions(SplitParts: true));

    private static CarveModel Read(string path) => CarveFile.Read(File.ReadAllText(path), Path.GetDirectoryName(path)).Model
        ?? throw new InvalidOperationException(path);

    private static int Triangles(ParsedParts tree, int node) => tree.RootSpaceMeshData(node).Indices!.Length / 3;

    private static (List<ParsedLodGroup> Groups, ParsedParts Tree) Chain()
    {
        var parsed = Load("rover-lods.glb");
        Assert.Empty(parsed.Warnings ?? []);
        var tree = parsed.Parts!;
        var problems = new List<string>();
        var groups = tree.FindLodGroups(problems).ToList();
        Assert.Empty(problems);
        return (groups, tree);
    }

    [SkippableOrRun]
    public void The_engine_groups_the_six_nodes_by_name_with_three_levels_each_and_no_warning()
    {
        var (groups, tree) = Chain();
        Assert.Equal(Groups.Order(StringComparer.Ordinal), groups.Select(g => g.Name).Order(StringComparer.Ordinal));
        foreach (var g in groups)
        {
            Assert.Equal(3, g.Levels.Length);
            for (var n = 0; n < 3; n++) Assert.Equal($"{g.Name}_LOD{n}", tree.Parts[g.Levels[n]].Name);
        }
    }

    [SkippableOrRun]
    public void Each_levels_triangles_are_the_samples_and_Mast_LOD2_holds_the_mast_only()
    {
        var (groups, tree) = Chain();
        var sample = Read(RunContent.SamplePath("rover-lods.carve"));
        for (var n = 0; n < 3; n++)
        {
            var drawn = groups.Sum(g => Triangles(tree, g.Levels[n]));
            Assert.Equal(sample.LodTriangles(n), drawn);
            Assert.Equal(RoverLodsSpec.LodList[n].Triangles, drawn);
        }

        var mast = groups.Single(g => g.Name == "Mast");
        Assert.Equal(40, Triangles(tree, mast.Levels[0]));
        Assert.Equal(40, Triangles(tree, mast.Levels[1]));
        Assert.Equal(12, Triangles(tree, mast.Levels[2]));
    }

    [SkippableOrRun]
    public void The_collision_nodes_are_the_eight_parts_by_name_each_a_hull_within_256_points()
    {
        var parsed = Load("rover-lods_collision.glb");
        Assert.Empty(parsed.Warnings ?? []);
        var tree = parsed.Parts!;
        var drawn = tree.Parts.Select((p, i) => (p.Name, Index: i)).Where(x => tree.Parts[x.Index].MeshIndex >= 0).ToList();
        Assert.Equal(RoverSpec.Tree.Select(p => p.Name).Where(n => !n.StartsWith("Axle", StringComparison.Ordinal)), drawn.Select(x => x.Name));
        Assert.Equal(RoverLodsSpec.CollisionParts, drawn.Count);
        foreach (var (name, index) in drawn)
        {
            var points = tree.RootSpaceMeshData(index).Vertices!.Select(v => v.Position).Distinct().Count();
            Assert.True(points is >= 4 and <= 256 && points <= RoverLodsSpec.CollisionMostPoints, $"{name}: {points} distinct points");
        }
    }

    [SkippableOrRun]
    public void The_collision_view_copy_has_the_exported_files_nodes_and_buffer_and_one_material()
    {
        static (System.Text.Json.Nodes.JsonObject Json, byte[] Bin) Glb(string file)
        {
            var b = File.ReadAllBytes(Path.Combine(RunFolder, "game", "Content", "models", file));
            var n = BitConverter.ToInt32(b, 12);
            return (System.Text.Json.Nodes.JsonNode.Parse(b.AsSpan(20, n))!.AsObject(), b[(20 + n + 8)..]);
        }
        var (exported, exportedBin) = Glb("rover-lods_collision.glb");
        var (view, viewBin) = Glb("rover-lods_collision-view.glb");
        Assert.Equal(exported["nodes"]!.ToJsonString(), view["nodes"]!.ToJsonString());
        Assert.Equal(exported["accessors"]!.ToJsonString(), view["accessors"]!.ToJsonString());
        Assert.Equal(exportedBin, viewBin);
        Assert.Single(view["materials"]!.AsArray());
        Assert.All(view["meshes"]!.AsArray().SelectMany(m => m!["primitives"]!.AsArray()), p => Assert.Equal(0, (int)p!["material"]!));
    }

    [SkippableOrRun]
    public void The_saved_file_is_the_sample_by_content()
    {
        var samplePath = RunContent.SamplePath("rover-lods.carve");
        var dir = Path.GetDirectoryName(samplePath)!;
        Assert.Equal(CarveFile.Write(Read(samplePath), dir), CarveFile.Write(Read(Path.Combine(RunFolder, "lods", "rover-lods.carve")), dir));
    }

    // The Scry scenes.

    private static JsonElement Scene(string name) => JsonDocument.Parse(File.ReadAllText(Path.Combine(RunFolder, "game", "Content", "scenes", name + ".json"))).RootElement;

    [SkippableOrRun]
    public void The_scenes_place_six_LodGroups_at_the_origin_and_never_a_MeshInstance()
    {
        foreach (var name in new[] { "near", "mid", "far", "collision" })
        {
            var entities = Scene(name).GetProperty("entities").EnumerateArray().ToList();
            Assert.DoesNotContain(entities, e => e.GetProperty("components").TryGetProperty("MeshInstance", out _));
            Assert.Equal(1, entities.Count(e => e.GetProperty("components").TryGetProperty("Camera", out _)));
            Assert.Equal(1, entities.Count(e => e.GetProperty("components").TryGetProperty("AmbientLight", out _)));
            Assert.Equal(1, entities.Count(e => e.GetProperty("components").TryGetProperty("DirectionalLight", out _)));
            var refs = entities.Where(e => e.GetProperty("components").TryGetProperty("LodGroup", out _))
                .Select(e => e.GetProperty("components").GetProperty("LodGroup").GetString()).ToList();
            Assert.Equal(Groups.Select(g => "models/rover-lods.glb#" + g).Order(StringComparer.Ordinal), refs.Order(StringComparer.Ordinal));
            var proxies = entities.Where(e => e.GetProperty("components").TryGetProperty("ModelParts", out _)).ToList();
            Assert.Equal(name == "collision" ? 1 : 0, proxies.Count);
            if (name == "collision") Assert.Equal("models/rover-lods_collision-view.glb", proxies[0].GetProperty("components").GetProperty("ModelParts").GetProperty("Model").GetString());
        }
    }

    /// <summary>The engine's selection (D-guide, <i>Selection</i>): the largest side of the group's LOD0 bounds over the view height at the centre's distance (60 degree reference), the finest level whose threshold it reaches.</summary>
    [SkippableOrRun]
    public void Each_scene_camera_puts_Wheel_FL_in_the_middle_of_its_levels_band_Mast_in_the_same_level_and_the_working_is_written()
    {
        var (groups, tree) = Chain();
        var text = new StringBuilder("measure = largest side of the group's LOD0 bounds / (2 tan 30 deg * distance from the camera to the bounds' centre); LOD0 from 0.5, LOD1 from 0.25, else LOD2 (the engine's default thresholds)\n");
        var level = new Dictionary<(string Scene, string Group), int>();
        var edges = new[] { (0.5, double.PositiveInfinity), (0.25, 0.5), (0.0, 0.25) };
        foreach (var (name, want) in new[] { ("near", 0), ("mid", 1), ("far", 2) })
        {
            var camera = Scene(name).GetProperty("entities").EnumerateArray().Single(e => e.GetProperty("components").TryGetProperty("Camera", out _))
                .GetProperty("components").GetProperty("Transform3D").GetProperty("Position");
            var eye = new Vector3(camera.GetProperty("X").GetSingle(), camera.GetProperty("Y").GetSingle(), camera.GetProperty("Z").GetSingle());
            foreach (var g in groups)
            {
                var points = tree.RootSpaceMeshData(g.Levels[0]).Vertices!.Select(v => v.Position).ToArray();
                var min = points.Aggregate(Vector3.Min);
                var max = points.Aggregate(Vector3.Max);
                var size = MathF.Max(max.X - min.X, MathF.Max(max.Y - min.Y, max.Z - min.Z));
                var distance = Vector3.Distance(eye, (min + max) * 0.5f);
                double measure = size / (2 * Math.Tan(Math.PI / 6) * distance);
                var got = measure >= 0.5 ? 0 : measure >= 0.25 ? 1 : 2;
                level[(name, g.Name)] = got;
                text.AppendLine($"{name,-5} {g.Name,-10} size {size:F2} m, distance {distance:F2} m, measure {measure:F3}: LOD{got}");
                if (g.Name == "Mast") Assert.Equal(want, got);
                if (name == "far") Assert.True(got == 2, $"far: {g.Name} is LOD{got}, every group is LOD2 there");
                if (name == "near" && g.Name == "rover-lods") Assert.True(got == 0, $"near: rover-lods is LOD{got}, LOD0 asked");
                if (name == "far" && g.Name == "rover-lods") Assert.True(measure >= 0.125 * 1.2 && measure <= 0.25 / 1.2, $"far: rover-lods measures {measure:F3}, the middle of LOD2 is asked");
                if (g.Name != "Wheel_FL") continue;
                Assert.Equal(want, got);
                var (low, high) = edges[want];
                // The middle: at least 1.2 times clear of each threshold it sits between (the open ends of LOD0 and LOD2 have one).
                Assert.True(measure >= low * 1.2 && (double.IsInfinity(high) || measure <= high / 1.2), $"{name}: Wheel_FL measures {measure:F3}, LOD{want} is {low} to {high}");
            }
        }

        File.WriteAllText(Path.Combine(RunFolder, "distance-working.txt"), text.ToString());
        // Wheel_FL and the Mast follow in every scene; the rover-lods group is asserted LOD0 in near and LOD2 in far; the other wheels sit at other distances in near and mid, so what they show is written, not asserted.
    }

    // The viewer.

    private static JsonElement View(int lod, string folder = "") => JsonDocument.Parse(File.ReadAllText(Path.Combine(RunFolder, "viewer", $"lod{lod}{folder}", "view.json"))).RootElement;

    [SkippableOrRun]
    public void The_viewer_drew_level_n_of_the_six_groups_with_the_samples_triangles()
    {
        foreach (var lod in new[] { 0, 1, 2 })
        {
            var view = View(lod);
            Assert.Equal("models/rover-lods.glb", view.GetProperty("model").GetString());
            Assert.Equal(lod, view.GetProperty("lod").GetInt32());
            Assert.Equal(RoverLodsSpec.LodList[lod].Triangles, view.GetProperty("triangles").GetInt32());
            Assert.Equal(Groups.Order(StringComparer.Ordinal), view.GetProperty("groups").EnumerateArray().Select(g => g.GetProperty("name").GetString()).Order(StringComparer.Ordinal));
            Assert.All(view.GetProperty("groups").EnumerateArray(), g => Assert.Equal(lod, g.GetProperty("level").GetInt32()));
            Assert.Equal(["viewer-front", "viewer-angle"], view.GetProperty("views").EnumerateArray().Select(v => v.GetProperty("name").GetString()));
            Assert.True(view.GetProperty("sky").GetBoolean());
        }
    }

    private enum Look { None, Olive, Sand, Dark, Yellow }

    /// <summary>The viewer's pixels by relations between the channels (as the parts checks do, never by value).</summary>
    private static Look Classify((int R, int G, int B) p)
    {
        var (r, g, b) = p;
        var max = Math.Max(r, Math.Max(g, b));
        if (b * 2 < g && r >= g) return Look.Yellow;
        if (g >= r + 12 && g >= b + 30) return Look.Olive;
        if (max >= 150 && r >= b + 12 && g >= b + 8 && r - b < 70) return Look.Sand;
        if (max is >= 40 and <= 110 && b >= r && b - r <= 30) return Look.Dark;
        return Look.None;
    }

    private static Dictionary<Look, (int Count, double X)> Survey(int lod, string name)
    {
        var frame = new FramePixels(Path.Combine(RunFolder, "viewer", $"lod{lod}", name + ".png"));
        var seen = new Dictionary<Look, (int Count, double X)>();
        for (var y = 0; y < frame.Height; y++)
        {
            for (var x = 0; x < frame.Width; x++)
            {
                var look = Classify(frame.Pixel(x, y));
                if (look == Look.None) continue;
                var (count, sum) = seen.GetValueOrDefault(look);
                seen[look] = (count + 1, sum + x);
            }
        }

        return seen;
    }

    [SkippableOrRun]
    public void The_yellow_lens_shows_at_LOD0_and_LOD1_and_not_at_LOD2_and_the_cab_is_right_of_it()
    {
        foreach (var name in new[] { "viewer-front", "viewer-angle" })
        {
            foreach (var lod in new[] { 0, 1 })
            {
                var seen = Survey(lod, name);
                Assert.True(seen.GetValueOrDefault(Look.Yellow).Count >= 60, $"{name} lod{lod}: {seen.GetValueOrDefault(Look.Yellow).Count} yellow pixels, at least 60 (the lens)");
                Assert.True(seen.GetValueOrDefault(Look.Sand).Count >= 8000, $"{name} lod{lod}: {seen.GetValueOrDefault(Look.Sand).Count} sand pixels, at least 8000 (the cab)");
                // The cab is at +X and the lamp at -X, and the camera sees +X to its right: a mirrored view puts the cab left of the lens.
                double Centre(Look l) => seen[l].X / seen[l].Count;
                Assert.True(Centre(Look.Sand) - Centre(Look.Yellow) >= 60, $"{name} lod{lod}: the cab's centre {Centre(Look.Sand):F0} is not at least 60 px right of the lens's {Centre(Look.Yellow):F0}");
            }

            var far = Survey(2, name);
            Assert.True(far.GetValueOrDefault(Look.Yellow).Count < 5, $"{name} lod2: {far.GetValueOrDefault(Look.Yellow).Count} yellow pixels, the lamp is dropped");
            Assert.True(far.GetValueOrDefault(Look.Sand).Count >= 8000, $"{name} lod2: the cab is sand");
        }
    }

    // The wheel's outline in the side frame (2048 square, from +Z): Wheel_FL is the nearest wheel and a dark silhouette against the black, the olive chassis and the sand cab.

    private const float FieldOfViewY = 0.6f;

    private static Vector2 Project(Vector3 point, Vector3 eye, Vector3 centre, int size)
    {
        var seen = Vector3.Transform(point, Matrix4x4.CreateLookAt(eye, centre, Vector3.UnitY));
        var scale = 1f / MathF.Tan(FieldOfViewY * 0.5f) / -seen.Z;
        return new(((seen.X * scale * 0.5f) + 0.5f) * size, (0.5f - (seen.Y * scale * 0.5f)) * size);
    }

    /// <summary>The convex hull of the projected vertices of an n-sided prism (a perspective silhouette of a convex body), as a ring.</summary>
    private static List<Vector2> Hull(List<Vector2> points)
    {
        var sorted = points.OrderBy(p => p.X).ThenBy(p => p.Y).ToList();
        float Cross(Vector2 o, Vector2 a, Vector2 b) => ((a.X - o.X) * (b.Y - o.Y)) - ((a.Y - o.Y) * (b.X - o.X));
        var hull = new List<Vector2>();
        // Andrew's monotone chain: the lower hull going right, then the upper going back.
        for (var pass = 0; pass < 2; pass++)
        {
            var floor = hull.Count + 1;
            foreach (var p in pass == 0 ? sorted : Enumerable.Reverse(sorted).Skip(1))
            {
                while (hull.Count >= floor + (pass == 0 ? 1 : 0) && Cross(hull[^2], hull[^1], p) <= 0) hull.RemoveAt(hull.Count - 1);
                hull.Add(p);
            }
        }

        hull.RemoveAt(hull.Count - 1);
        return hull;
    }

    /// <summary>Where the ray from <paramref name="from"/> along <paramref name="direction"/> leaves the convex ring.</summary>
    private static double Leaves(List<Vector2> ring, Vector2 from, Vector2 direction)
    {
        var best = double.NaN;
        for (var i = 0; i < ring.Count; i++)
        {
            var a = ring[i] - from;
            var e = ring[(i + 1) % ring.Count] - ring[i];
            var denominator = (direction.X * e.Y) - (direction.Y * e.X);
            if (Math.Abs(denominator) < 1e-9) continue;
            var t = ((a.X * e.Y) - (a.Y * e.X)) / denominator;
            var u = ((a.X * direction.Y) - (a.Y * direction.X)) / denominator;
            if (t > 0 && u is >= -1e-6f and <= 1.000001f && (double.IsNaN(best) || t > best)) best = t;
        }

        return best;
    }

    [SkippableOrRun]
    public void The_front_left_wheels_outline_in_the_side_frame_is_a_24_16_and_8_sided_prism()
    {
        var report = new StringBuilder();
        foreach (var (lod, sides) in new[] { (0, 24), (1, 16), (2, 8) })
        {
            var view = View(lod, "-side");
            var eye = view.GetProperty("views")[0].GetProperty("eye").EnumerateArray().Select(n => n.GetSingle()).ToArray();
            var min = view.GetProperty("bounds").GetProperty("min").EnumerateArray().Select(n => n.GetSingle()).ToArray();
            var max = view.GetProperty("bounds").GetProperty("max").EnumerateArray().Select(n => n.GetSingle()).ToArray();
            var eyeAt = new Vector3(eye[0], eye[1], eye[2]);
            var centre = new Vector3((min[0] + max[0]) / 2, (min[1] + max[1]) / 2, (min[2] + max[2]) / 2);
            var frame = new FramePixels(Path.Combine(RunFolder, "viewer", $"lod{lod}-side", "viewer-side.png"));
            var middle = Project(new Vector3(0.7f, 0.4f, 0.82f), eyeAt, centre, frame.Width);

            // The measured outline: from outside in along each of 720 rays, the first dark grey pixel, 0.25 px steps.
            // The arc from 160 to 250 degrees (left and up-left in the image) borders the chassis's own shadow, which classifies as dark too, so it is left out.
            var seen = new double[720];
            var rays = Enumerable.Range(0, 720).Where(k => k / 2.0 is < 160 or > 250).ToArray();
            foreach (var k in rays)
            {
                var d = new Vector2(MathF.Cos(k * MathF.PI / 360), MathF.Sin(k * MathF.PI / 360));
                for (var r = 380.0; r > 0; r -= 0.25)
                {
                    var x = (int)Math.Round(middle.X + (r * d.X));
                    var y = (int)Math.Round(middle.Y + (r * d.Y));
                    if (Classify(frame.Pixel(x, y)) == Look.Dark) { seen[k] = r; break; }
                }
            }

            // Each candidate's prism: n vertices on the 0.4 circle, a vertex at +X, front cap at z 0.82 and back at 0.62.
            var errors = new Dictionary<int, double>();
            foreach (var n in new[] { 8, 16, 24 })
            {
                var ring = Hull([.. Enumerable.Range(0, n).SelectMany(i => new[] { 0.62f, 0.82f }.Select(z =>
                    Project(new Vector3(0.7f + (0.4f * MathF.Cos(i * 2 * MathF.PI / n)), 0.4f + (0.4f * MathF.Sin(i * 2 * MathF.PI / n)), z), eyeAt, centre, frame.Width)))]);
                double sum = 0;
                foreach (var k in rays)
                {
                    // The image's y grows downward and the world's up: the ray's angle is mirrored, which the ring is projected with too.
                    var d = new Vector2(MathF.Cos(k * MathF.PI / 360), MathF.Sin(k * MathF.PI / 360));
                    var difference = seen[k] - Leaves(ring, middle, d);
                    sum += difference * difference;
                }

                errors[n] = Math.Sqrt(sum / rays.Length);
            }

            report.AppendLine($"lod{lod}: " + string.Join(", ", errors.Select(e => $"{e.Key} sides rms {e.Value:F2} px")));
            var others = errors.Where(e => e.Key != sides).Min(e => e.Value);
            Assert.True(errors[sides] < 1.5 && errors[sides] * 1.5 < others, $"lod{lod}: expected {sides} sides; {report}");
        }

        File.WriteAllText(Path.Combine(RunFolder, "wheel-outline.txt"), report.ToString());
    }
}

/// <summary>A fact that is skipped when the run folder is not given.</summary>
public sealed class SkippableOrRunAttribute : FactAttribute
{
    public SkippableOrRunAttribute()
    {
        if (Environment.GetEnvironmentVariable("CARVE_LODS_RUN") is null)
        {
            Skip = "CARVE_LODS_RUN is unset";
        }
    }
}
