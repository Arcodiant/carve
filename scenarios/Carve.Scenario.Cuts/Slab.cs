using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;
using static Carve.Scenario.Cuts.CutsChecks;

namespace Carve.Scenario.Cuts;

/// <summary>
/// M-42's slab, 4 x 0.5 x 4, its top (face 0) in group <c>top</c>, which the refine, flip, feature and decimate stages
/// displace, and the checks they share on it. Each was written once per stage first; the checks are unchanged.
/// </summary>
internal static class Slab
{
    public static readonly double[] View = [0.8, 0.4, 1];

    public static readonly double[][] Vertices =
        [[0, 0, 0], [4, 0, 0], [4, 0, 4], [0, 0, 4], [0, 0.5, 0], [4, 0.5, 0], [4, 0.5, 4], [0, 0.5, 4]];

    public static readonly int[][] Faces = [[4, 7, 6, 5], [0, 1, 2, 3], [0, 4, 5, 1], [3, 2, 6, 7], [0, 3, 7, 4], [1, 5, 6, 2]];

    /// <summary>Defines the slab and its group <c>top</c>; with <paramref name="uvs"/>, maps the top planar from above.</summary>
    public static async Task DefineAsync(ScenarioDriver driver, bool uvs = false)
    {
        await CallJsonAsync(driver, "define_mesh", new { vertices = Vertices, faces = Faces });
        await CallJsonAsync(driver, "define_group", new { name = "top", faces = new[] { 0 } });
        if (uvs) await CallTextAsync(driver, "project_uvs", new { method = "planar", view = "+y", faces = new[] { 0 } });
    }

    /// <summary>
    /// Checks the mesh read back (closed, the sides' corners kept and, with <paramref name="sidesOnPlane"/>, every side's
    /// point on its plane, the slab's corners unmoved) and its wireframe and shaded frames from <see cref="View"/>.
    /// </summary>
    public static async Task<Solid> SeeAsync(ScenarioDriver driver, string name, JsonElement report, string what, bool sidesOnPlane)
    {
        Equal($"{what}: closed", true, report.GetProperty("closed").GetBoolean());
        var solid = await Solid.ReadAsync(driver);
        // The four sides keep their corners in order and gain only points on the top's rim; the bottom is untouched.
        for (var f = 1; f < Faces.Length; f++)
        {
            SameList($"{what}: faces[{f}] corners kept", Faces[f].Select(v => $"{v}"), solid.Faces[f].Loop.Where(v => v < Vertices.Length).Select(v => $"{v}"));
            if (!sidesOnPlane) continue;
            foreach (var v in solid.Faces[f].Loop)
                Equal($"{what}: faces[{f}] vertex {v} on its plane", true, OnPlane(solid.Vertices[v], f));
        }
        for (var v = 0; v < Vertices.Length; v++) Equal($"{what}: vertex {v} unmoved", ToVector(Vertices[v]), solid.Vertices[v]);

        var bounds = report.GetProperty("bounds");
        Vector3 Corner(string key) => new(bounds.GetProperty(key)[0].GetSingle(), bounds.GetProperty(key)[1].GetSingle(), bounds.GetProperty(key)[2].GetSingle());
        var (min, max) = (Corner("min"), Corner("max"));
        var camera = new Camera(min, max, ToVector(View), 512);
        var probes = Probes(min, max, ToVector(View));
        var counts = $"{report.GetProperty("vertices").GetInt32()} vertices, {report.GetProperty("faces").GetInt32()} faces";
        var wire = await driver.CaptureAsync($"{name}-wireframe", new { direction = View, mode = "wireframe" });
        Caption(wire, $"512x512, direction (0.8, 0.4, 1), wireframe, {counts}");
        Look(wire, camera, solid, probes, _ => null, [], $"{what}, in the wireframe");
        var shaded = await driver.CaptureAsync($"{name}-shaded", new { direction = View });
        Caption(shaded, $"512x512, direction (0.8, 0.4, 1), {counts}");
        Look(shaded, camera, solid, probes, _ => null, [], $"{what}, shaded");
        return solid;
    }

    /// <summary>The top's height at (x, z), from the top triangle (face 0 or a new face) it lies in.</summary>
    public static float TopHeight(Solid solid, float x, float z)
    {
        for (var f = 0; f < solid.Faces.Length; f++)
        {
            if (f is > 0 and < 6) continue;
            var l = solid.Faces[f].Loop;
            var (a, b, c) = (solid.Vertices[l[0]], solid.Vertices[l[1]], solid.Vertices[l[2]]);
            static float Cross(Vector3 p, Vector3 q, float px, float pz) => (q.X - p.X) * (pz - p.Z) - (q.Z - p.Z) * (px - p.X);
            var area = Cross(a, b, c.X, c.Z);
            var (wa, wb) = (Cross(b, c, x, z) / area, Cross(c, a, x, z) / area);
            if (wa < -1e-6f || wb < -1e-6f || 1 - wa - wb < -1e-6f) continue;
            return wa * a.Y + wb * b.Y + (1 - wa - wb) * c.Y;
        }
        throw new InvalidOperationException($"({x}, {z}) is on no top triangle");
    }

    /// <summary>Whether a side's point lies on that side's plane (faces 1..5: bottom y = 0, back z = 0, front z = 4, left x = 0, right x = 4).</summary>
    private static bool OnPlane(Vector3 p, int face) => face switch
    {
        1 => p.Y == 0,
        2 => p.Z == 0,
        3 => p.Z == 4,
        4 => p.X == 0,
        _ => p.X == 4,
    };

    /// <summary>A 32 x 32 grid on the plane through the bounds' centre facing the eye, reaching past the silhouette on every side.</summary>
    private static (string, Vector3)[] Probes(Vector3 min, Vector3 max, Vector3 toEye)
    {
        var centre = (min + max) / 2;
        var radius = (max - min).Length() / 2;
        var n = Vector3.Normalize(toEye);
        var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, n));
        var up = Vector3.Cross(n, right);
        var steps = Enumerable.Range(0, 32).Select(i => (i / 31f * 2 - 1) * radius).ToArray();
        return [.. Grid("the slab's plane", steps, (u, v) => centre + right * u + up * v)];
    }
}
