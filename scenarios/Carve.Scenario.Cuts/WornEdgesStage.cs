using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using Carve.Scenario.Shed;
using static Carve.Scenario.Shed.Checks;
using static Carve.Scenario.Cuts.CutsChecks;

namespace Carve.Scenario.Cuts;

/// <summary>
/// T-236, displace by a graph that reads the mesh: define_mesh's unit cube tessellated flat (max_edge 0.05) and given box
/// UVs, then displaced by a one-graph wear map written into the run folder (<c>mesh_curvature</c> through <c>levels</c>: 1 on
/// the convex edges, 0 on the flat), amount -0.3 with midlevel 0, so the edges sink inward along their normals and the
/// faces' middles stay. From get_mesh: every vertex 0.1 or more from every edge of its face is where it was, every vertex on
/// a cube edge moved inward (inside the unit cube, by more than 0.003) and no vertex moved more than amount.
/// The curvature bake of this flat-tessellated cube is a line about one texel wide at each hard edge, and an edge vertex's
/// UVs lie on its island's border, so it reads only part of that line: the edges sink by 0.009 to 0.03, unevenly. The frames before
/// and after, from the front, have their silhouettes worked from that geometry by the cuts' ray test (the pieces are
/// triangles, so flat), and the worn frame is not the frame before it.
/// </summary>
internal sealed class WornEdgesStage : ICutsStage
{
    private static readonly double[] Front = [0.6, 0.35, 1];

    private static readonly double[][] Vertices =
        [[0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0], [0, 0, 1], [1, 0, 1], [1, 1, 1], [0, 1, 1]];

    private static readonly int[][] Faces = [[0, 3, 2, 1], [4, 5, 6, 7], [0, 1, 5, 4], [3, 7, 6, 2], [0, 4, 7, 3], [1, 2, 6, 5]];

    private const float Amount = 0.3f;

    /// <summary>Wear on the convex edges, as weathered-iron's rim is made, with no breakup so every edge wears.</summary>
    private const string WearGraph = """
        { "version": 1, "size": 256, "seed": 0, "nodes": {
          "curv": { "type": "mesh_curvature", "params": { "width": 0.04 } },
          "rim": { "type": "levels", "inputs": { "in": "curv" }, "params": { "in_high": 0.75, "in_low": 0.55 } },
          "wear_out": { "type": "output", "inputs": { "in": "rim" }, "params": { "name": "wear" } } } }
        """;

    private static void True(string what, bool holds)
    {
        if (!holds) Note(what + ": does not hold");
    }

    public async Task RunAsync(ScenarioDriver driver)
    {
        var graph = Path.Combine(driver.RunFolder, "worn-edges.texgraph");
        File.WriteAllText(graph, WearGraph);
        await CallJsonAsync(driver, "define_mesh", new { vertices = Vertices, faces = Faces });
        await CallJsonAsync(driver, "tessellate", new { max_edge = 0.05, faces = new[] { 0, 1, 2, 3, 4, 5 } });
        await CallTextAsync(driver, "project_uvs", new { method = "box" });
        var flat = await Solid.ReadAsync(driver);
        var before = await SeeAsync(driver, "worn-edges-before", flat, "the tessellated cube");

        var worn = await CallJsonAsync(driver, "displace", new { source = new { graph, output = "wear" }, amount = -Amount, midlevel = 0 });
        Equal("displace: closed", true, worn.GetProperty("closed").GetBoolean());
        True("displace: largest within amount", worn.GetProperty("largest").GetDouble() is > 0.003 and <= Amount * 1.0001);
        var after = await Solid.ReadAsync(driver);
        var (middles, edges) = (0, 0);
        for (var v = 0; v < flat.Vertices.Length; v++)
        {
            var (p, q) = (flat.Vertices[v], after.Vertices[v]);
            True($"displace: vertex {v} moved no more than amount", Vector3.Distance(p, q) <= Amount * 1.0001f);
            float[] c = [p.X, p.Y, p.Z];
            var onSides = c.Count(x => x < 1e-4f || x > 1 - 1e-4f);
            if (onSides == 1 && c.Where(x => x is > 1e-4f and < 1 - 1e-4f).All(x => x is >= 0.1f and <= 0.9f))
            {
                middles++;
                Equal($"displace: vertex {v}, 0.1 or more from its face's edges, unmoved", p, q);
            }
            else if (onSides >= 2)
            {
                edges++;
                True($"displace: vertex {v} on a cube edge moved inward ({p} to {q})", Vector3.Distance(p, q) > 0.003f
                    && q.X is > 0 and < 1 && q.Y is > 0 and < 1 && q.Z is > 0 and < 1);
            }
        }
        True($"displace: {middles} vertices in the faces' middles and {edges} on the edges asked about", middles > 100 && edges > 50);

        var frame = await SeeAsync(driver, "worn-edges-after", after, "the cube with worn edges");
        True("the worn frame differs from the frame before it", !before.Pixels.AsSpan().SequenceEqual(frame.Pixels));
    }

    /// <summary>The front frame, its silhouette held to <paramref name="solid"/> on a 24 x 24 grid facing the eye.</summary>
    private static async Task<ScenarioFrame> SeeAsync(ScenarioDriver driver, string name, Solid solid, string what)
    {
        var direction = ToVector(Front);
        var camera = new Camera(Vector3.Zero, Vector3.One, direction, 512);
        var frame = await driver.CaptureAsync(name, new { direction = Front });
        Caption(frame, $"512x512, direction (0.6, 0.35, 1), {solid.Vertices.Length} vertices, {solid.Faces.Length} faces");
        var centre = new Vector3(0.5f);
        var n = Vector3.Normalize(direction);
        var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, n));
        var up = Vector3.Cross(n, right);
        var steps = Enumerable.Range(0, 24).Select(i => (i / 23f * 2 - 1) * 1.1f).ToArray();
        Look(frame, camera, solid, [.. Grid(what, steps, (u, v) => centre + right * u + up * v)], _ => null, [], what);
        return frame;
    }
}
