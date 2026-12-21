using System.Numerics;
using Carve.Debug;
using Carve.Rover;
using Carve.Scenario.Cuts;
using Carve.Scenario.Parts;
using Carve.Scenario.Shed;
using static Carve.Rover.RoverLodsSpec;

namespace Carve.Scenario.Lods;

/// <summary>
/// The scenario's break switch (T-331): each value makes the scenario wrong on purpose, and it must then fail. Unset it is the scenario.
/// <c>cut-ignored</c> (LOD 1 expected to draw the live model), <c>drop-ignored</c> (the drop expected not to leave the lamp out),
/// <c>lods-swapped</c> (LODs 1 and 2 expected the other's way round) or <c>mirror</c> (every frame read left for right).
/// </summary>
internal static class LodsBreak
{
    public static readonly string? Value = Environment.GetEnvironmentVariable("CARVE_LODS_BREAK") is { Length: > 0 } b ? b : null;
}

/// <summary>
/// The rover's geometry as the product holds it (<c>get_mesh</c>, live and at each kept level 0 to 2), placed by the spec's tree, and
/// each LOD resolved here from <see cref="RoverLodsSpec"/>'s cuts by the rule as the milestone states it, apart from the product:
/// a cut covers a part (and its subtree) or every part at a depth or deeper; a covered part draws its newest kept level at or
/// below the cut's, a drop leaves it out, the coarsest cut wins, and an uncovered part draws live.
/// </summary>
internal sealed class LodsWorld
{
    private readonly Dictionary<string, LocalMesh> _live = [];
    private readonly Dictionary<(string, int), LocalMesh> _level = [];

    public LocalMesh Live(string part) => _live[part];

    public LocalMesh? Level(string part, int level) => _level.GetValueOrDefault((part, level));

    public static async Task<LodsWorld> ReadAsync(ScenarioDriver driver)
    {
        var world = new LodsWorld();
        foreach (var part in RoverSpec.GeometryParts)
        {
            world._live[part] = LocalMesh.Read(await Checks.CallJsonAsync(driver, "get_mesh", new { mesh = part }));
            foreach (var n in new[] { 0, 1, 2 })
            {
                var got = await Checks.CallJsonAsync(driver, "get_mesh", new { mesh = part, level = n });
                if (got.GetProperty("level").GetProperty("shown").GetInt32() == n) world._level[(part, n)] = LocalMesh.Read(got);
            }
        }

        return world;
    }

    private LocalMesh? At(string source, int level) =>
        Enumerable.Range(0, level + 1).Reverse().Select(n => _level.GetValueOrDefault((source, n))).FirstOrDefault(m => m is not null);

    public static Matrix4x4 WorldOf(string name)
    {
        var p = RoverSpec.Find(name);
        var local = Matrix4x4.CreateFromQuaternion(p.Rotation) * Matrix4x4.CreateTranslation(p.Translation);
        return p.Parent is { } parent ? local * WorldOf(parent) : local;
    }

    private static bool Under(RoverSpec.PartSpec p, string root) => p.Name == root || (p.Parent is { } parent && Under(RoverSpec.Find(parent), root));

    private static int DepthOf(RoverSpec.PartSpec p) => p.Parent is { } parent ? 1 + DepthOf(RoverSpec.Find(parent)) : 0;

    /// <summary>The LOD's cuts as the scenario expects them (the breaks change them).</summary>
    private static CutSpec[] CutsOf(int lod)
    {
        if (LodsBreak.Value == "cut-ignored" && lod == 1) return [];
        if (LodsBreak.Value == "lods-swapped" && lod is 1 or 2) lod = 3 - lod;
        var cuts = LodList[lod].Cuts;
        return LodsBreak.Value == "drop-ignored" ? [.. cuts.Where(c => !c.Drop)] : cuts;
    }

    /// <summary>Does the LOD draw this part, and at which level (null: the live mesh)?</summary>
    public static (bool Drawn, int? Level) Resolve(RoverSpec.PartSpec p, int lod)
    {
        var covering = CutsOf(lod).Where(c => c.Part is { } root ? Under(p, root) : DepthOf(p) >= c.Depth).ToArray();
        if (covering.Any(c => c.Drop)) return (false, null);
        return (true, covering.Length == 0 ? null : covering.Min(c => c.Level));
    }

    /// <summary>The draw of <paramref name="part"/>'s subtree (the whole model when null) at LOD <paramref name="lod"/> (live when null), parts in pre-order.</summary>
    public Placed Draw(string? part, int? lod)
    {
        var (vertices, faces, colours, occurrences) = (new List<Vector3>(), new List<(int[], int[][])>(), new List<string?>(), new List<(string, int, int)>());
        var (min, max, live, liveFaces) = (new Vector3(float.MaxValue), new Vector3(float.MinValue), 0, 0);
        foreach (var p in RoverSpec.Tree)
        {
            if (part is not null && !Under(p, part)) continue;
            var source = p.InstanceOf ?? p.Name;
            if (!RoverSpec.GeometryParts.Contains(source)) continue;
            var (drawn, level) = lod is { } n ? Resolve(p, n) : (true, null);
            if (!drawn) continue;
            var mesh = level is { } l ? At(source, l) : _live[source];
            if (mesh is null) continue;
            var world = WorldOf(p.Name);
            var first = vertices.Count;
            for (var i = 0; i < mesh.Vertices.Length; i++)
            {
                var at = Vector3.Transform(mesh.Vertices[i], world);
                vertices.Add(at);
                if (!mesh.LiveVertex[i]) continue;
                (min, max) = (Vector3.Min(min, at), Vector3.Max(max, at));
            }

            occurrences.Add((p.Name, faces.Count, mesh.Faces.Length));
            for (var f = 0; f < mesh.Faces.Length; f++)
            {
                faces.Add((mesh.Faces[f].Select(v => v + first).ToArray(), []));
                colours.Add(mesh.Colours[f]);
            }

            (live, liveFaces) = (live + mesh.LiveVertexCount, liveFaces + mesh.LiveFaceCount);
        }

        return new Placed
        {
            Solid = new Solid([.. vertices], [.. faces]), Colours = [.. colours], Occurrences = occurrences,
            Min = min, Max = max, VertexCount = live, FaceCount = liveFaces,
        };
    }

    /// <summary>The triangles a draw holds: each live face's corners less 2 (no face of this rover has a hole).</summary>
    public static int Triangles(Placed placed) => placed.Solid.Faces.Sum(f => Math.Max(0, f.Loop.Length - 2));
}
