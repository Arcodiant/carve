using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using Carve.Scenario.Uvs;
using static Carve.Scenario.Crate.CrateBuild;

namespace Carve.Scenario.Layered;

/// <summary>
/// Stage 1: the layered crate built from a plain launch through the tools: <c>primitive</c> box, <c>loop_cut</c> at the planks and the 5 cm corner posts and
/// 8 cm bands, <c>select</c> for the bands, posts and planks, one <c>extrude</c> of bands and posts together, <c>unwrap</c>, <c>define_material</c> crate-wood
/// with the planks graph, <c>define_layer</c> paint on two planks a side and dirt from occlusion. Saved into the run folder and held to
/// <c>samples/crate-layered.carve</c> (the sample is built by Core's <c>MaterialLayerTests.CrateModel</c>).
/// </summary>
internal sealed class BuildStage : ILayeredStage
{
    public const string Wood = LayerViewsStage.Material;

    private static double[] Fractions => [0.05 / 0.6, 0.25, 0.5, 0.75, 1 - 0.05 / 0.6];

    /// <summary>An edge along <paramref name="axis"/>, lower end first, the first one in face order (as Core's builder takes it).</summary>
    private static int[] EdgeAlong(SceneMesh m, int axis)
    {
        foreach (var loop in m.Faces)
        {
            for (var k = 0; k < loop.Length; k++)
            {
                var (a, b) = (loop[k], loop[(k + 1) % loop.Length]);
                var d = m.Vertices[b] - m.Vertices[a];
                var along = axis switch { 0 => d.X, 1 => d.Y, _ => d.Z };
                if (MathF.Abs(along) > 0.5f && MathF.Abs(along) > d.Length() - 1e-5f) return along > 0 ? [a, b] : [b, a];
            }
        }

        throw new InvalidOperationException("no edge along the axis");
    }

    private static async Task<int[]> SelectAsync(ScenarioDriver driver, string where) =>
        [.. (await CallJsonAsync(driver, "select", new { kind = "faces", where })).GetProperty("faces").EnumerateArray().Select(e => e.GetInt32())];

    /// <summary>UV units per metre of the crate's layout: twenty grooves (the crate-planks graph's sixteen per unit, a 13.2 cm pitch) round the 2.64 m outer ring, so the four sides' phases close. As Core's <c>MaterialLayerTests</c>.</summary>
    private const float UvScale = 0.3125f / 0.66f;

    /// <summary>The UVs of a face of the outer shell (a plane 29 cm or more out from the crate's centre), metre-true and grain upright, in the group of its normal; null for the 3 cm walls. As Core's <c>MaterialLayerTests.CrateUvs</c>.</summary>
    private static Vector2[]? CrateUvs(Vector3[] c)
    {
        var mid = c.Aggregate(Vector3.Zero, (s, p) => s + p) / c.Length;
        var n = Vector3.Zero;
        for (var i = 0; i < c.Length; i++) n += Vector3.Cross(c[i], c[(i + 1) % c.Length]);
        n = Vector3.Normalize(n);
        if (Vector3.Dot(n, mid - new Vector3(0, 0.3f, 0)) <= 0.29f) return null;
        return c.Select(p =>
        {
            var (a, b, u0, v0) = MathF.Abs(n.Z) > 0.5f ? (n.Z > 0 ? (p.X, -p.Y, 0.1875f, 0.686f) : (-p.X, -p.Y, 0.1875f, 0.984f))
                : MathF.Abs(n.X) > 0.5f ? (n.X > 0 ? (-p.Z, -p.Y, 0.625f, 0.344f) : (p.Z, -p.Y, 0.625f, 0.644f))
                : n.Y > 0 ? (p.X, p.Z, 0.1875f, 0.18f) : (p.X, -p.Z, 0.6875f, 0.82f);
            return new Vector2(UvScale * a + u0, UvScale * b + v0);
        }).ToArray();
    }

    public async Task RunAsync(LayeredRun run)
    {
        var driver = run.Driver;
        foreach (var file in Directory.GetFiles(Path.Combine(run.Here, "graphs"), "*", SearchOption.AllDirectories))
        {
            var to = run.InRun(Path.GetRelativePath(run.Here, file));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(file, to, true);
        }

        await CallJsonAsync(driver, "clear", new { });
        await CallJsonAsync(driver, "primitive", new { kind = "box", name = "crate", size = new[] { 0.6, 0.6, 0.6 }, centre = new[] { 0.0, 0.3, 0.0 } });
        foreach (var (axis, at) in new[] { (0, Fractions), (2, Fractions), (1, [0.08 / 0.6, 0.52 / 0.6]) })
        {
            await CallJsonAsync(driver, "loop_cut", new { edge = EdgeAlong(await Scene.ReadOneAsync(driver, "crate"), axis), at });
        }

        var bands = await SelectAsync(driver, "sides and (y > 0.52 or y < 0.08)");
        const string Row = "sides and y > 0.1 and y < 0.5";
        var posts = await SelectAsync(driver, $"{Row} and ((normal.z > 0.5 or normal.z < -0.5) and (x > 0.27 or x < -0.27) or (normal.x > 0.5 or normal.x < -0.5) and (z > 0.27 or z < -0.27))");
        if (bands.Length != 48 || posts.Length != 8) run.Note($"select: {bands.Length} band faces (48 wanted) and {posts.Length} post faces (8 wanted)");

        var mesh = await Scene.ReadOneAsync(driver, "crate");
        var planks = (await SelectAsync(driver, Row)).Except(posts).OrderBy(f => MathF.Atan2(mesh.Centre(f).Z, mesh.Centre(f).X)).ToArray();
        var selected = planks.Where((_, i) => i % 2 == 1).Order().ToArray();
        run.Planks = [.. planks.Order()];
        run.Paint = selected;
        // The paint-everywhere break gives the paint every plank.
        var painted = LayeredRun.Break == "paint-everywhere" ? run.Planks : selected;

        await CallJsonAsync(driver, "extrude", new { faces = bands.Concat(posts).Order().ToArray(), distance = 0.03 });
        // Every sharp edge a seam, so each flat plane and each wall is its own island: left joined, the walls of the bands and posts pulled the
        // planks' island into a stretch of 13 and slanted the grain across the planks.
        var sharp = (await CallJsonAsync(driver, "select", new { kind = "edges", where = "sharp" })).GetProperty("edges");
        await CallJsonAsync(driver, "mark_edges", new { edges = sharp.EnumerateArray().Select(e => new[] { e[0].GetInt32(), e[1].GetInt32() }).ToArray(), seam = true });
        // Faces of the outer shell get metre-true UVs of their own, the planks' grooves continuing across the edges (CrateUvs); the 3 cm step walls are unwrapped into the right-hand strip.
        var shell = await Scene.ReadOneAsync(driver, "crate");
        var uvs = Enumerable.Range(0, shell.Faces.Length).Select(f => (Face: f, Uv: CrateUvs(shell.Faces[f].Select(v => shell.Vertices[v]).ToArray()))).ToArray();
        await CallJsonAsync(driver, "unwrap", new { faces = uvs.Where(e => e.Uv is null).Select(e => e.Face).ToArray(), into = new[] { 0.875, 0, 1, 1 }, margin = 0.0078125 });
        await CallJsonAsync(driver, "set_uvs", new { faces = uvs.Where(e => e.Uv is not null).Select(e => new { face = e.Face, uv = e.Uv!.Select(p => new[] { p.X, p.Y }).ToArray() }).ToArray() });
        object G(string graph, string output) => new { graph = run.InRun(Path.Combine("graphs", graph)), output, size = 1024 };
        var defined = await CallJsonAsync(driver, "define_material", new
        {
            name = Wood,
            base_colour_texture = G("crate-planks.texgraph", "base_colour"), metallic_roughness_texture = G("crate-planks.texgraph", "roughness"),
            normal_texture = G("crate-planks.texgraph", "normal"), occlusion_texture = G("crate-planks.texgraph", "occlusion"),
        });
        if (defined.TryGetProperty("warnings", out var w) && w.EnumerateArray().Any(e => !e.GetString()!.Contains("reads the mesh", StringComparison.Ordinal))) run.Note($"define_material: warnings {w}");
        var faceCount = (await Scene.ReadOneAsync(driver, "crate")).Faces.Length;
        await CallJsonAsync(driver, "set_material", new { material = Wood, faces = Enumerable.Range(0, faceCount).ToArray() });
        await CallJsonAsync(driver, "define_layer", new { material = Wood, name = "paint", base_colour = "#2E5E3A", roughness = 0.6, mode = "mix", mask = new { faces = new Dictionary<string, int[]> { ["crate"] = painted }, breakup = G("breakup.texgraph", "speckle") } });
        await CallJsonAsync(driver, "define_layer", new
        {
            material = Wood, name = "dirt", base_colour = "#3B2A1C", roughness = 1.0, mode = "multiply",
            mask = new { map = new { occlusion = new { rays = 32, reach = 0.1 }, range = new[] { 0.75, 0.98 }, invert = LayeredRun.Break != "dirt-inverted" }, breakup = G("breakup.texgraph", "grime") },
        });

        var check = await CallJsonAsync(driver, "check", new { });
        if (check.GetProperty("warnings").GetArrayLength() != 0) run.Note($"check: the layered crate has warnings: {check.GetProperty("warnings")}");
        await CallTextAsync(driver, "save", new { path = run.InRun("crate-layered.carve") });
        var built = File.ReadAllText(run.InRun("crate-layered.carve")).ReplaceLineEndings("\n");
        var sample = File.ReadAllText(Path.Combine(run.Here, "crate-layered.carve")).ReplaceLineEndings("\n");
        if (built != sample)
        {
            var at = Enumerable.Range(0, Math.Min(built.Length, sample.Length)).FirstOrDefault(i => built[i] != sample[i], Math.Min(built.Length, sample.Length));
            run.Note($"build: the saved crate differs from samples/crate-layered.carve at character {at}: built '{built.Substring(Math.Max(0, at - 40), Math.Min(120, built.Length - Math.Max(0, at - 40)))}' sample '{sample.Substring(Math.Max(0, at - 40), Math.Min(120, sample.Length - Math.Max(0, at - 40)))}'");
        }

        run.Log.Add($"build: {faceCount} faces, {run.Planks.Length} planks, paint on {string.Join(",", run.Paint)}, {posts.Length} post faces, saved file {(built == sample ? "equals" : "differs from")} the sample");
    }
}
