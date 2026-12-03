using System.Globalization;
using System.Numerics;

namespace Carve.Core;

/// <summary>What the wall, prism and sweep generators share.</summary>
internal static class GeneratorSupport
{
    public static string F(float x) => x.ToString(CultureInfo.InvariantCulture);

    /// <summary>The mesh with the faces' UVs and every edge of every loop a seam.</summary>
    public static PolygonMesh WithSeamedUvs(PolygonMesh mesh, MeshUvs uvs, IEnumerable<IReadOnlyList<int>> loops)
    {
        var edges = loops.SelectMany(loop => loop.Select((v, k) => (v, loop[(k + 1) % loop.Count])));
        return mesh.WithUvs(uvs.WithSeams(edges.Select(e => e.v < e.Item2 ? e : (e.Item2, e.v)).Distinct(), true));
    }
}
