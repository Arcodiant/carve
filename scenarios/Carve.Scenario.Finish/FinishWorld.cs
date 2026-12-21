using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Finish;

/// <summary>CARVE_FINISH_BREAK: each value makes the scenario wrong on purpose, and it must then fail. Unset it is the scenario.</summary>
internal static class FinishBreak
{
    /// <summary><c>mirror</c>, <c>no-mudguard-instance</c>, <c>soft-rims</c> (the predicted normals with the hard rims soft), <c>before-as-after</c>,
    /// <c>flat-view</c> (B-37: the crate seen along T-317's (1, 0.6, 1), its faces 15 apart), <c>levels</c> (every shaded prediction 3 levels up) or
    /// <c>one-miss</c> (one normals probe 5 levels off, one fill and one undrawn edge expected).</summary>
    public static readonly string? Value = Environment.GetEnvironmentVariable("CARVE_FINISH_BREAK") is { Length: > 0 } b ? b : null;
}

/// <summary>One mesh as <c>get_mesh</c> gives it: part-local, slot by slot (a deleted slot has no loop).</summary>
internal sealed record MeshData(Vector3[] Vertices, int[][] Faces, string?[] Colours)
{
    public static MeshData Read(JsonElement mesh)
    {
        var at = mesh.GetProperty("vertices").EnumerateArray()
            .Select(v => v.ValueKind == JsonValueKind.Null ? Vector3.Zero : new Vector3(v.GetProperty("at")[0].GetSingle(), v.GetProperty("at")[1].GetSingle(), v.GetProperty("at")[2].GetSingle())).ToArray();
        var faces = mesh.GetProperty("faces").EnumerateArray()
            .Select(f => f.ValueKind == JsonValueKind.Null ? [] : f.GetProperty("vertices").EnumerateArray().Select(i => i.GetInt32()).ToArray()).ToArray();
        var colours = new string?[faces.Length];
        foreach (var group in mesh.GetProperty("colours").EnumerateArray())
            foreach (var f in group.GetProperty("faces").EnumerateArray()) colours[f.GetInt32()] = group.GetProperty("colour").GetString();
        return new MeshData(at, faces, colours);
    }
}

/// <summary>A mesh's shading as the scenario set it: smooth or flat, and the hard edges <c>set_shading</c> reported.</summary>
internal sealed record MeshShading(bool Smooth, HashSet<(int, int)> Hard)
{
    public static readonly MeshShading Flat = new(false, []);

    public static MeshShading Of(JsonElement answer) =>
        new(true, [.. answer.GetProperty("hard_edges").EnumerateArray().Select(e => (Math.Min(e[0].GetInt32(), e[1].GetInt32()), Math.Max(e[0].GetInt32(), e[1].GetInt32())))]);
}

/// <summary>A triangle of a face placed in the model, with the normal at each corner as the product's shading rule gives it.</summary>
internal sealed record Tri(Vector3 A, Vector3 B, Vector3 C, Vector3 NA, Vector3 NB, Vector3 NC, Vector3 Face, string? Colour, int Id);

/// <summary>What a draw should show, worked here from <c>get_mesh</c> and <c>get_parts</c>: the placed triangles, their corner normals, the bounds.</summary>
internal sealed class FinishWorld
{
    public required Tri[] Tris { get; init; }

    /// <summary>Each face's edges where the wireframe draws them: lifted <see cref="LineLift"/> of <see cref="Radius"/> along the mean of the edge's faces' normals.</summary>
    public required (Vector3 A, Vector3 B, int Id)[] Edges { get; init; }

    /// <summary>The normals look's spikes: a tenth of <see cref="Radius"/> out along each corner's normal of a smooth mesh, or from a flat face's middle.</summary>
    public required (Vector3 From, Vector3 To)[] Spikes { get; init; }
    public required Vector3 Min { get; init; }
    public required Vector3 Max { get; init; }

    /// <summary>How far <c>render</c> draws a line off its faces, in half-diagonals of the box (the product's <c>LookMeshes.LineLift</c>).</summary>
    public const float LineLift = 0.004f;

    /// <summary>Half the box's diagonal: 1 in the space <c>render</c> draws in.</summary>
    public float Radius => (Max - Min).Length() / 2;

    private static (int, int) Key(int a, int b) => (Math.Min(a, b), Math.Max(a, b));

    private static Vector3 Newell(Vector3[] v, int[] loop)
    {
        var n = Vector3.Zero;
        for (var k = 0; k < loop.Length; k++)
        {
            var (a, b) = (v[loop[k]], v[loop[(k + 1) % loop.Length]]);
            n += new Vector3((a.Y - b.Y) * (a.Z + b.Z), (a.Z - b.Z) * (a.X + b.X), (a.X - b.X) * (a.Y + b.Y));
        }

        return Vector3.Normalize(n);
    }

    /// <summary>
    /// The normal at each corner: a face's own when flat; smooth, the sum of the face normals round the vertex weighted by the angle there,
    /// over the faces joined through a shared edge that is not hard (and has exactly two faces), as D-5 says and the product does it.
    /// </summary>
    public static Vector3[][] Corners(MeshData m, MeshShading shading)
    {
        var normals = m.Faces.Select(f => f.Length == 0 ? Vector3.Zero : Newell(m.Vertices, f)).ToArray();
        var result = m.Faces.Select((f, i) => Enumerable.Repeat(normals[i], f.Length).ToArray()).ToArray();
        if (!shading.Smooth) return result;
        var hard = FinishBreak.Value == "soft-rims" ? [] : shading.Hard;
        var uses = new Dictionary<(int, int), List<int>>();
        var around = new Dictionary<int, List<(int Face, int Corner)>>();
        for (var f = 0; f < m.Faces.Length; f++)
            for (var k = 0; k < m.Faces[f].Length; k++)
            {
                var (a, b) = (m.Faces[f][k], m.Faces[f][(k + 1) % m.Faces[f].Length]);
                var key = (Math.Min(a, b), Math.Max(a, b));
                if (!uses.TryGetValue(key, out var list)) uses[key] = list = [];
                list.Add(f);
                if (!around.TryGetValue(a, out var corners)) around[a] = corners = [];
                corners.Add((f, k));
            }

        foreach (var (v, corners) in around)
        {
            var parent = Enumerable.Range(0, corners.Count).ToArray();
            int Find(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
            for (var i = 0; i < corners.Count; i++)
            {
                var loop = m.Faces[corners[i].Face];
                foreach (var other in new[] { loop[(corners[i].Corner + 1) % loop.Length], loop[(corners[i].Corner + loop.Length - 1) % loop.Length] })
                {
                    var key = (Math.Min(v, other), Math.Max(v, other));
                    if (uses[key].Count != 2 || hard.Contains(key)) continue;
                    var j = corners.FindIndex(c => c.Face != corners[i].Face && uses[key].Contains(c.Face));
                    if (j >= 0) parent[Find(i)] = Find(j);
                }
            }

            foreach (var group in Enumerable.Range(0, corners.Count).GroupBy(Find).Where(g => g.Count() > 1))
            {
                var sum = Vector3.Zero;
                foreach (var i in group)
                {
                    var (f, k) = corners[i];
                    var loop = m.Faces[f];
                    var at = m.Vertices[v];
                    var (p, q) = (m.Vertices[loop[(k + 1) % loop.Length]] - at, m.Vertices[loop[(k + loop.Length - 1) % loop.Length]] - at);
                    sum += (float)Math.Atan2(Vector3.Cross(p, q).Length(), Vector3.Dot(p, q)) * normals[f];
                }

                var n = sum.LengthSquared() > 0 ? Vector3.Normalize(sum) : Vector3.Zero;
                foreach (var i in group) if (n != Vector3.Zero) result[corners[i].Face][corners[i].Corner] = n;
            }
        }

        return result;
    }

    /// <summary>The world from placements: (part, its source mesh, its world matrix). <paramref name="shading"/> is by source mesh.</summary>
    public static FinishWorld Build(IEnumerable<(string Source, Matrix4x4 World)> placements, Func<string, MeshData> mesh, Func<string, MeshShading> shading)
    {
        var (tris, lines, spikes) = (new List<Tri>(), new List<(Vector3 A, Vector3 B, Vector3 Out, int Id)>(), new List<(Vector3 At, Vector3 Normal)>());
        var (min, max, id) = (new Vector3(float.MaxValue), new Vector3(float.MinValue), 0);
        foreach (var (source, world) in placements)
        {
            var m = mesh(source);
            var corners = Corners(m, shading(source));
            var v = m.Vertices.Select(p => Vector3.Transform(p, world)).ToArray();
            var sums = new Dictionary<(int, int), Vector3>();
            foreach (var l in m.Faces.Where(l => l.Length > 0))
                for (var k = 0; k < l.Length; k++)
                {
                    var key = Key(l[k], l[(k + 1) % l.Length]);
                    sums[key] = sums.GetValueOrDefault(key) + Newell(m.Vertices, l);
                }

            for (var f = 0; f < m.Faces.Length; f++)
            {
                var loop = m.Faces[f];
                if (loop.Length == 0) continue;
                id++;
                var n = Vector3.Normalize(Vector3.TransformNormal(Newell(m.Vertices, loop), world));
                var cn = corners[f].Select(c => Vector3.Normalize(Vector3.TransformNormal(c, world))).ToArray();
                if (shading(source).Smooth) spikes.AddRange(loop.Select((i, k) => (v[i], cn[k])));
                else spikes.Add((loop.Aggregate(Vector3.Zero, (sum, i) => sum + v[i]) / loop.Length, n));
                // The product's ear clipping cuts a convex loop into a fan about its last corner, which matters where the corner normals differ.
                var last = loop.Length - 1;
                for (var k = 0; k < last - 1; k++)
                    tris.Add(new Tri(v[loop[last]], v[loop[k]], v[loop[k + 1]], cn[last], cn[k], cn[k + 1], n, m.Colours[f], id));
                for (var k = 0; k < loop.Length; k++)
                {
                    (min, max) = (Vector3.Min(min, v[loop[k]]), Vector3.Max(max, v[loop[k]]));
                    var (a, b) = (loop[k], loop[(k + 1) % loop.Length]);
                    var mean = sums[Key(a, b)];
                    lines.Add((v[a], v[b], mean.Length() < 1e-6f ? Vector3.Zero : Vector3.Normalize(Vector3.TransformNormal(mean, world)), id));
                }
            }
        }

        if (FinishBreak.Value == "one-miss")
        {
            var widest = tris.MaxBy(t => Vector3.Cross(t.B - t.A, t.C - t.A).LengthSquared())!; // its middle line is no edge of the mesh
            lines.Insert(0, ((widest.A + widest.B) / 2, (widest.A + widest.C) / 2, widest.Face, widest.Id));
        }

        var radius = (max - min).Length() / 2;
        return new FinishWorld
        {
            Tris = [.. tris],
            Edges = [.. lines.Select(l => (l.A + (LineLift * radius * l.Out), l.B + (LineLift * radius * l.Out), l.Id))],
            Spikes = [.. spikes.Select(s => (s.At, s.At + (0.1f * radius * s.Normal)))],
            Min = min,
            Max = max,
        };
    }

    /// <summary>The crate: one mesh, no parts.</summary>
    public static async Task<FinishWorld> CrateAsync(ScenarioDriver driver, MeshShading shading)
    {
        var mesh = MeshData.Read(await CallJsonAsync(driver, "get_mesh", new { }));
        return Build([("mesh", Matrix4x4.Identity)], _ => mesh, _ => shading);
    }

    /// <summary>The rover: every part with geometry or an instance, placed by <c>get_parts</c>' tree.</summary>
    public static async Task<FinishWorld> RoverAsync(ScenarioDriver driver, Func<string, MeshShading> shading)
    {
        var parts = (await CallJsonAsync(driver, "get_parts", new { })).GetProperty("parts").EnumerateArray().ToArray();
        var worlds = new Dictionary<string, Matrix4x4>();
        var placements = new List<(string, Matrix4x4)>();
        var meshes = new Dictionary<string, MeshData>();
        foreach (var p in parts)
        {
            var name = p.GetProperty("name").GetString()!;
            var instance = p.TryGetProperty("instance_of", out var i) && i.ValueKind == JsonValueKind.String ? i.GetString() : null;
            var r = p.GetProperty("rotation");
            var rotation = new Quaternion(r[0].GetSingle(), r[1].GetSingle(), r[2].GetSingle(), r[3].GetSingle());
            if (FinishBreak.Value == "no-mudguard-instance" && instance is not null && name.StartsWith("Mudguard_", StringComparison.Ordinal)) rotation = Quaternion.Identity;
            var t = p.GetProperty("translation");
            var local = Matrix4x4.CreateFromQuaternion(rotation) * Matrix4x4.CreateTranslation(t[0].GetSingle(), t[1].GetSingle(), t[2].GetSingle());
            var world = p.GetProperty("parent").ValueKind == JsonValueKind.String ? local * worlds[p.GetProperty("parent").GetString()!] : local;
            worlds[name] = world;
            var source = instance ?? (p.GetProperty("geometry").GetBoolean() ? name : null);
            if (source is null) continue;
            if (!meshes.ContainsKey(source)) meshes[source] = MeshData.Read(await CallJsonAsync(driver, "get_mesh", new { mesh = source }));
            placements.Add((source, world));
        }

        return Build(placements, s => meshes[s], shading);
    }
}
