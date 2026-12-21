using System.Numerics;
using System.Text.Json;
using Carve.LoadChecks;
using Carve.ModelViewer.Tests;
using Empyrean;
using Xunit;
using CarveFile = Carve.Core.CarveFile;
using CarveModel = Carve.Core.Model;
using CarveShading = Carve.Core.Shading;

namespace Carve.FinishLoad.Tests;

/// <summary>
/// What a game sees of the exported, finished crate and rover, and what the viewer drew of them: the last step of suite <c>scenario-finish</c>.
/// The run folder comes from <c>CARVE_FINISH_RUN</c>, which <c>scripts/run-finish-scenario.ps1</c> sets; with it unset every test is skipped
/// (the script fails a run that skipped one). The files are read as the game would: a content folder on the engine's registry and
/// <c>IModelGeometryLoader.Load</c>, no sidecar.
/// </summary>
[Trait("Tier", "regression")]
public class FinishLoadTests
{
    private static readonly string? Run = Environment.GetEnvironmentVariable("CARVE_FINISH_RUN");

    private static string RunFolder => Run ?? throw new InvalidOperationException("CARVE_FINISH_RUN is unset");

    private static IModelGeometryLoader Loader() => RunContent.Loader(RunFolder);

    private static CarveModel Saved(string name) => RunContent.Saved(Path.Combine(RunFolder, "work", name));

    private static readonly string[] Files = ["crate", "crate-before", "rover", "rover-before"];

    private static ParsedModel Load(string name, bool split = false) =>
        Loader().Load(new ContentPath($"models/{name}.glb"), split ? new ModelParseOptions(SplitParts: true) : new ModelParseOptions());

    [SkippableOrRun]
    public void Each_glb_loads_with_no_warning()
    {
        foreach (var name in Files) Assert.Empty(Load(name).Warnings ?? []);
        Assert.Empty(Load("rover-scene", split: true).Warnings ?? []);
    }

    [SkippableOrRun]
    public void The_rover_has_its_four_mudguards_by_name_and_the_instances_share_one_mesh()
    {
        var parts = Load("rover-scene", split: true).Parts!.Parts;
        var guards = parts.Where(p => p.Name.StartsWith("Mudguard_", StringComparison.Ordinal)).ToList();
        Assert.Equal(["Mudguard_FL", "Mudguard_FR", "Mudguard_RL", "Mudguard_RR"], guards.Select(p => p.Name).Order());
        Assert.Single(guards.Select(p => p.MeshIndex).Distinct());
        var wheels = parts.Where(p => p.Name.StartsWith("Wheel_", StringComparison.Ordinal)).ToList();
        Assert.Single(wheels.Select(p => p.MeshIndex).Distinct());
    }

    private static CarveModel Expect(string name) => Saved(name == "crate" ? "crate-bevelled.carve" : "rover-finished.carve");

    private static IEnumerable<(Vector3 Position, Vector3 Normal)> Corners(CarveModel model) =>
        CarveShading.Triangles(model.Combined!).SelectMany(t => new[] { (t.A, t.NormalA), (t.B, t.NormalB), (t.C, t.NormalC) });

    private static List<(Vector3 Position, Vector3 Normal)> Loaded(string name)
    {
        var data = Load(name).MeshData;
        return [.. data.Indices!.Select(i => (data.Vertices[(int)i].Position, data.Vertices[(int)i].Normal))];
    }

    [SkippableOrRun]
    public void The_triangle_counts_are_Carves()
    {
        foreach (var name in new[] { "crate", "rover" })
        {
            Assert.Equal(Corners(Expect(name)).Count(), Loaded(name).Count);
            Assert.Equal(CarveShading.Triangles(Expect(name).Combined!).Count, Loaded(name).Count / 3);
        }

        Assert.Equal(Corners(Saved("crate-bevelled.carve")).Count() / 3, Loaded("crate").Count / 3);
        Assert.True(Loaded("crate").Count > Loaded("crate-before").Count, "the bevel adds triangles");
    }

    private static (int, int, int) Cell(Vector3 p) => ((int)Math.Round(p.X * 1000), (int)Math.Round(p.Y * 1000), (int)Math.Round(p.Z * 1000));

    [SkippableOrRun]
    public void Every_corner_normal_is_Carves_shading_within_1e_4()
    {
        foreach (var name in new[] { "crate", "rover" })
        {
            var expected = new Dictionary<(int, int, int), List<(Vector3 Position, Vector3 Normal)>>();
            foreach (var c in Corners(Expect(name))) { if (!expected.TryGetValue(Cell(c.Position), out var l)) expected[Cell(c.Position)] = l = []; l.Add(c); }
            var unmatched = 0;
            foreach (var (position, normal) in Loaded(name))
            {
                var (cx, cy, cz) = Cell(position);
                var found = false;
                for (var dx = -1; dx <= 1 && !found; dx++)
                    for (var dy = -1; dy <= 1 && !found; dy++)
                        for (var dz = -1; dz <= 1 && !found; dz++)
                            if (expected.TryGetValue((cx + dx, cy + dy, cz + dz), out var list))
                            {
                                var i = list.FindIndex(e => Vector3.Distance(e.Position, position) < 1e-4f && Vector3.Distance(e.Normal, normal) < 1e-4f);
                                if (i >= 0) { list.RemoveAt(i); found = true; }
                            }
                if (!found) unmatched++;
            }

            Assert.True(unmatched == 0, $"{name}: {unmatched} loaded corner normals are not Carve's");
        }
    }

    [SkippableOrRun]
    public void A_flat_face_beside_a_hard_rimmed_round_keeps_its_face_normal_at_its_corners()
    {
        var corners = Loaded("crate");
        var top = corners.Max(c => c.Position.Y);
        // The triangles lying in the top plane (all three corners at its height) are the flat face's; the rim's strip touches the plane along one edge only.
        var onTop = Enumerable.Range(0, corners.Count / 3).Select(t => corners.Skip(3 * t).Take(3).ToList())
            .Where(tri => tri.All(c => c.Position.Y > top - 1e-4f)).SelectMany(tri => tri).ToList();
        Assert.NotEmpty(onTop);
        Assert.All(onTop, c => Assert.True(Vector3.Distance(c.Normal, Vector3.UnitY) < 1e-4f, $"{c.Position}: {c.Normal}"));
        // The rim beside it is round: below the top plane the normals turn through every angle between up and sideways.
        Assert.Contains(corners, c => c.Position.Y < top - 1e-3f && c.Normal.Y is > 0.2f and < 0.98f);
    }

    [SkippableOrRun]
    public void Both_samples_are_what_the_tools_made_by_content()
    {
        foreach (var name in new[] { "crate-bevelled.carve", "rover-finished.carve" })
            Assert.Equal(CarveFile.Write(RunContent.Saved(RunContent.SamplePath(name))), CarveFile.Write(Saved(name)));
    }

    // The viewer.

    private static JsonElement View(string model) => JsonDocument.Parse(File.ReadAllText(Path.Combine(RunFolder, "viewer", model, "view.json"))).RootElement;

    [SkippableOrRun]
    public void The_viewer_loaded_both_with_the_triangles_the_game_loads_and_the_two_views()
    {
        foreach (var name in new[] { "crate", "rover" })
        {
            var view = View(name);
            Assert.Equal($"models/{name}.glb", view.GetProperty("model").GetString());
            Assert.Equal(Loaded(name).Count / 3, view.GetProperty("triangles").GetInt32());
            Assert.True(view.GetProperty("sky").GetBoolean());
            Assert.Equal(["viewer-front", "viewer-angle"], view.GetProperty("views").EnumerateArray().Select(v => v.GetProperty("name").GetString()));
        }
    }

    private enum Look { None, Olive, Sand, Dark, Yellow }

    /// <summary>By relations between the channels, never by value (PartsLoad's): the lens is warm, the chassis is green over red over blue, the cab a pale warm sand, the wheels dark and a little blue.</summary>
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

    [SkippableOrRun]
    public void The_rover_frames_show_olive_sand_dark_grey_and_yellow_with_the_cab_right_of_the_lens()
    {
        foreach (var name in new[] { "viewer-front", "viewer-angle" })
        {
            var frame = new FramePixels(Path.Combine(RunFolder, "viewer", "rover", name + ".png"));
            var seen = new Dictionary<Look, (int Count, double X)>();
            for (var y = 0; y < frame.Height; y++)
                for (var x = 0; x < frame.Width; x++)
                {
                    var look = Classify(frame.Pixel(x, y));
                    if (look == Look.None) continue;
                    var (count, sum) = seen.GetValueOrDefault(look);
                    seen[look] = (count + 1, sum + x);
                }

            Assert.True(seen.GetValueOrDefault(Look.Olive).Count >= 8000, $"{name}: {seen.GetValueOrDefault(Look.Olive).Count} olive pixels");
            Assert.True(seen.GetValueOrDefault(Look.Sand).Count >= 8000, $"{name}: {seen.GetValueOrDefault(Look.Sand).Count} sand pixels");
            Assert.True(seen.GetValueOrDefault(Look.Dark).Count >= 8000, $"{name}: {seen.GetValueOrDefault(Look.Dark).Count} dark grey pixels");
            Assert.True(seen.GetValueOrDefault(Look.Yellow).Count >= 60, $"{name}: {seen.GetValueOrDefault(Look.Yellow).Count} yellow pixels");
            double Centre(Look l) => seen[l].X / seen[l].Count;
            Assert.True(Centre(Look.Sand) - Centre(Look.Yellow) >= 60, $"{name}: the cab's centre {Centre(Look.Sand):F0} is not 60 px right of the lens's {Centre(Look.Yellow):F0}");
        }
    }

    /// <summary>
    /// The crate's own pixels (the viewer's background is black) hold a luma spread of 12 from the 2nd to the 98th percentile (B-38, the person's ruling
    /// of 2026-12-21, for these two viewer frames only: the faces are flat after the hard marks and the crate is uncoloured in the viewer's light, so
    /// the sides differ by 5 or 6 levels and the spread measures 23 and 15; every render frame keeps its floor of 25). In both views the
    /// +Z side is left of the corner nearest the eye and the +X side right of it, and the +Z side's frame, its commonest luma, is the lighter: a
    /// mirrored crate has them the other way.
    /// </summary>
    private static void CrateHasLightAndShade(string name, FramePixels frame, bool mirror = false, bool flat = false)
    {
        var (crate, bright) = (new List<(int X, int Y, int Luma)>(), 0);
        for (var y = 0; y < frame.Height; y++)
            for (var x = 0; x < frame.Width; x++)
            {
                var (r, g, b) = frame.Pixel(mirror ? frame.Width - 1 - x : x, y);
                if (r > 120 && g > 120 && b > 120) bright++;
                if (Math.Max(r, Math.Max(g, b)) > 12) crate.Add((x, y, flat ? 218 : (int)((0.2126 * r) + (0.7152 * g) + (0.0722 * b))));
            }

        Assert.True(bright >= 8000, $"{name}: {bright} crate pixels, at least 8000");
        var lumas = crate.Select(p => p.Luma).Order().ToArray();
        var spread = lumas[(int)(lumas.Length * 0.98)] - lumas[(int)(lumas.Length * 0.02)];
        Assert.True(spread >= 12, $"{name}: the crate's luma spread {spread} is under 12");

        var (top, bottom) = (crate.Min(p => p.Y), crate.Max(p => p.Y));
        var corner = crate.Where(p => p.Y == bottom).Average(p => p.X);
        var sides = crate.Where(p => p.Y > top + ((bottom - top) / 3)).ToLookup(p => p.X < corner, p => p.Luma);
        int Frame(bool left) => sides[left].GroupBy(l => l).MaxBy(g => g.Count())!.Key;
        Assert.True(Frame(true) - Frame(false) >= 3, $"{name}: the left side's frame reads {Frame(true)} and the right's {Frame(false)}, expected +Z on the left, 3 or more lighter than +X");
    }

    private static FramePixels CrateFrame(string name) => new(Path.Combine(RunFolder, "viewer", "crate", name + ".png"));

    [SkippableOrRun]
    public void The_crate_frames_are_a_crate_with_light_and_shade()
    {
        foreach (var name in new[] { "viewer-front", "viewer-angle" }) CrateHasLightAndShade(name, CrateFrame(name));
    }

    [SkippableOrRun]
    public void A_flat_silhouette_or_a_mirrored_crate_fails_the_crate_check()
    {
        foreach (var name in new[] { "viewer-front", "viewer-angle" })
        {
            Assert.Contains("luma spread", Assert.ThrowsAny<Exception>(() => CrateHasLightAndShade(name, CrateFrame(name), flat: true)).Message);
            Assert.Contains("expected +Z on the left", Assert.ThrowsAny<Exception>(() => CrateHasLightAndShade(name, CrateFrame(name), mirror: true)).Message);
        }
    }
}

/// <summary>A fact that is skipped when the run folder is not given.</summary>
public sealed class SkippableOrRunAttribute : FactAttribute
{
    public SkippableOrRunAttribute()
    {
        if (Environment.GetEnvironmentVariable("CARVE_FINISH_RUN") is null)
        {
            Skip = "CARVE_FINISH_RUN is unset";
        }
    }
}
