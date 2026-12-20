using System.Numerics;
using Carve.Core;
using Carve.Scenario.Cuts;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>T-316: the rounds stage's circle (<c>RoundsPlan</c>, linked from the Cuts scenario) against <c>MeshBevel</c>'s segments-3 block, before the scenario meets the product (M-4, M-9).</summary>
[Trait("Tier", "unit")]
public class RoundsPlanTests
{
    private static readonly Vector3[] Corners =
    [
        new(-0.5f, 0, 0.3f), new(0.5f, 0, 0.3f), new(0.5f, 0.6f, 0.3f), new(-0.5f, 0.6f, 0.3f),
        new(-0.5f, 0, -0.3f), new(0.5f, 0, -0.3f), new(0.5f, 0.6f, -0.3f), new(-0.5f, 0.6f, -0.3f),
    ];

    private static readonly int[][] BoxFaces = [[0, 1, 2, 3], [5, 4, 7, 6], [1, 5, 6, 2], [4, 0, 3, 7], [3, 2, 6, 7], [4, 5, 1, 0]];

    /// <summary>The worst distance, in widths, of any strip vertex from the nearest of its quad's two arc points, over the four strips.</summary>
    private static double Worst(bool bezier)
    {
        var mesh = PolygonMesh.Create(Corners, BoxFaces.Select(f => new Face(f)).ToArray()).Mesh!;
        var done = MeshBevel.Bevel(mesh, [(3, 2), (2, 6), (6, 7), (1, 2)], 0.1f, 3);
        Assert.True(done.Succeeded, string.Join("; ", done.Errors));
        var worst = 0.0;
        var edges = new[] { (1, 2), (2, 3), (2, 6), (6, 7) };
        for (var e = 0; e < 4; e++)
        {
            var (lo, hi) = edges[e];
            var both = Enumerable.Range(0, 6).Where(f => BoxFaces[f].Contains(lo) && BoxFaces[f].Contains(hi)).ToArray();
            Vector3 Normal(int f) => Vector3.Normalize(Enumerable.Range(0, 4).Aggregate(Vector3.Zero, (s, i) => s + Vector3.Cross(Corners[BoxFaces[f][i]], Corners[BoxFaces[f][(i + 1) % 4]])));
            bool Runs(int f) => Enumerable.Range(0, 4).Any(i => BoxFaces[f][i] == lo && BoxFaces[f][(i + 1) % 4] == hi);
            var first = both.First(Runs);
            var (n1, n2) = (Normal(first), Normal(both.Single(f => f != first)));
            for (var j = 0; j < 3; j++)
            foreach (var v in done.Mesh!.Faces[6 + 3 * e + j].Corners)
            {
                var p = done.Mesh.Vertices[v];
                worst = Math.Max(worst, Math.Min(
                    RoundsPlan.Off(p, Corners[lo], Corners[hi] - Corners[lo], n1, n2, 0.1f, j, 3, bezier),
                    RoundsPlan.Off(p, Corners[lo], Corners[hi] - Corners[lo], n1, n2, 0.1f, j + 1, 3, bezier)));
            }
        }

        return worst;
    }

    [Fact]
    public void The_circle_is_where_the_strips_vertices_are_and_a_Bezier_is_not() => Assert.True(Worst(false) < 1e-4 && Worst(true) > 0.02, $"circle {Worst(false)}, Bezier {Worst(true)}");

    [Fact]
    public void A_strips_normal_is_the_chords_and_the_Bezier_chord_differs()
    {
        var (n1, n2) = (Vector3.UnitZ, Vector3.UnitY);
        Assert.True(Vector3.Distance(RoundsPlan.StripNormal(n1, n2, 1, 3, false), Vector3.Normalize(n1 + n2)) < 1e-5f);
        Assert.True(Vector3.Distance(RoundsPlan.StripNormal(n1, n2, 0, 3, false), RoundsPlan.StripNormal(n1, n2, 0, 3, true)) > 0.01f);
    }
}
