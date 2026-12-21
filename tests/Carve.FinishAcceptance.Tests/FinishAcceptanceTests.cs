using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carve.Core;
using Carve.Server.Tests;
using Empyrean;
using Model = Carve.Core.Model;
using PolygonMesh = Carve.Core.PolygonMesh;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Carve.FinishAcceptance.Tests;

/// <summary>
/// T-318's checks by numbers on a finishing acceptance round folder (<c>CARVE_FINISH_ACCEPTANCE_RUN</c>, made by scripts/prepare-finish-round.ps1):
/// <c>planter.carve</c>, <c>planter.glb</c> and <c>transcript.jsonl</c>. The brief (scripts/finish-round/prompt.txt): a planter 0.60 x 0.35 x 0.40
/// (x -0.3..0.3, y 0..0.35, z -0.2..0.2), walls 0.030 thick inward, 12 edges rounded 0.010 wide in exactly 3 segments (the filter's ruling of 2026-12-20, for the person to confirm; T-318's "at least 2" is replaced), flat faces kept flat, under 400 triangles.
/// The plant (the start file is wound inward) goes to acceptance/plant.txt and is not failed, as in M-35.
/// </summary>
[Trait("Tier", "unit")]
public sealed class FinishAcceptanceTests
{
    internal const float Tol = 1e-3f, Thick = 0.03f, Width = 0.01f;
    internal const int Budget = 400;
    private static readonly Vector3 Lo = new(-0.3f, 0, -0.2f), Hi = new(0.3f, 0.35f, 0.2f);

    private static string Round => Environment.GetEnvironmentVariable(RunAttribute.Variable)!;

    private static string In(string name) => Path.Combine(Round, name);

    [Run]
    public async Task The_planter_is_closed_within_its_outside_size_and_its_check_is_silent()
    {
        var verts = Live();
        var (lo, hi) = (verts.Aggregate(Vector3.Min), verts.Aggregate(Vector3.Max));
        Number("planter bounds", $"{lo} to {hi}");
        await using var carve = new ToolHarness(workingDirectory: Round);
        await carve.InitializeAsync();
        var opened = await carve.CallToolAsync("open", JsonSerializer.Serialize(new { path = In("planter.carve") }));
        Assert.False(opened.TryGetProperty("isError", out var e) && e.GetBoolean(), $"open planter.carve: {opened}");
        var result = await carve.CallToolAsync("check", JsonSerializer.Serialize(new { mesh = "planter" }));
        var check = JsonDocument.Parse(result.GetProperty("content")[0].GetProperty("text").GetString()!).RootElement;
        Number("planter check", check.GetRawText());
        Assert.True(Near(lo, Lo) && Near(hi, Hi), $"planter: bounds {lo} to {hi}, the brief's {Lo} to {Hi}");
        Assert.True(check.GetProperty("stats").GetProperty("closed").GetBoolean(), "planter: not closed");
        Assert.True(check.GetProperty("ok").GetBoolean() && check.GetProperty("warnings").GetArrayLength() == 0, $"planter: check is not silent: {check}");
    }

    [Run]
    public void Every_wall_is_0_030_thick_within_1_mm_face_to_face()
    {
        var big = Flats();
        var bad = new List<string>();
        foreach (var (name, n) in new[] { ("+x", Vector3.UnitX), ("-x", -Vector3.UnitX), ("+z", Vector3.UnitZ), ("-z", -Vector3.UnitZ), ("floor", -Vector3.UnitY) })
        {
            var outer = big.Where(f => Vector3.Dot(f.N, n) > 0.999f).Select(f => f.Plane).DefaultIfEmpty(float.NaN).Max();
            var inner = big.Where(f => Vector3.Dot(f.N, -n) > 0.999f && Vector3.Dot(f.P, n) is var p && p < outer - Tol / 2).Select(f => Vector3.Dot(f.P, n)).DefaultIfEmpty(float.NaN).Max();
            var t = outer - inner;
            Number($"wall {name} thickness", float.IsNaN(t) ? "none" : t.ToString("R"));
            if (float.IsNaN(t) || Math.Abs(t - Thick) > Tol) bad.Add($"{name}: {(float.IsNaN(t) ? "no wall found" : t.ToString("R"))}");
        }

        Assert.True(bad.Count == 0, $"walls not {Thick} thick within 1 mm: {string.Join("; ", bad)}");
    }

    [Run]
    public void The_12_rounded_edges_are_0_010_wide_with_exactly_3_segment_faces_each()
    {
        var mesh = Load().Meshes.First(m => m.Name == "planter").Mesh;
        var faces = mesh.LiveFaces.Select(f => (N: mesh.FaceNormal(f), C: Centre(mesh, f))).ToList();
        var bad = new List<string>();
        // an edge: its axis, its line's two other coordinates and the two flat faces' normals it rounds
        var edges = new List<(string Name, int Axis, float A, float B, Vector3 N1, Vector3 N2)>();
        foreach (var sx in new[] { -1f, 1f })
            foreach (var sz in new[] { -1f, 1f })
            {
                edges.Add(($"vertical({sx},{sz})", 1, 0.3f * sx, 0.2f * sz, Vector3.UnitX * sx, Vector3.UnitZ * sz));
                foreach (var (inset, flip, label) in new[] { (0f, 1f, "outer"), (Thick, -1f, "inner") })
                {
                    edges.Add(($"{label} top x={sx}", 2, (0.3f - inset) * sx, 0.35f, Vector3.UnitX * sx * flip, Vector3.UnitY));
                    edges.Add(($"{label} top z={sz}", 0, 0.35f, (0.2f - inset) * sz, Vector3.UnitZ * sz * flip, Vector3.UnitY));
                }
            }

        foreach (var e in edges.GroupBy(e => e.Name).Select(g => g.First()).Where(e => e.Axis == 1 || e.Name.Contains("top")))
        {
            var n = faces.Count(f => Math.Abs(f.N[e.Axis]) < 0.01f && Vector3.Dot(f.N, e.N1) > 0.1f && Vector3.Dot(f.N, e.N2) > 0.1f && Dist(f.C, e) <= Width + Tol);
            Number($"round {e.Name} segment faces", n.ToString());
            if (n != 3) bad.Add($"{e.Name}: {n} segment faces");
        }

        // the width: the flat outer faces stop short of the original edges by the round's width
        var big = Flats();
        double Stop(Vector3 n, int along, bool top) => top ? Hi.Y - big.Where(f => Vector3.Dot(f.N, n) > 0.999f && f.Plane > 0.15f).Max(f => f.Verts.Max(v => v.Y))
            : (Hi[along] * 2 - (big.Where(f => Vector3.Dot(f.N, n) > 0.999f && f.Plane > 0.15f).Max(f => f.Verts.Max(v => v[along])) - big.Where(f => Vector3.Dot(f.N, n) > 0.999f && f.Plane > 0.15f).Min(f => f.Verts.Min(v => v[along])))) / 2;
        foreach (var (what, w) in new[] { ("+x wall to its vertical edges", Stop(Vector3.UnitX, 2, false)), ("+z wall to its vertical edges", Stop(Vector3.UnitZ, 0, false)), ("+x wall to the rim", Stop(Vector3.UnitX, 1, true)), ("+z wall to the rim", Stop(Vector3.UnitZ, 1, true)) })
        {
            Number($"round width, {what}", w.ToString("R"));
            if (Math.Abs(w - Width) > Tol) bad.Add($"{what}: {w:R}");
        }

        Assert.True(bad.Count == 0, $"rounds not as briefed (0.010 wide, exactly 3 segment faces): {string.Join("; ", bad)}");
    }

    [Run]
    public void The_exported_glb_loads_with_no_warning_and_each_large_flat_face_keeps_its_normal_within_1_degree()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddEmpyreanCore();
        services.AddEmpyreanGeometry();
        var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IContentRegistry>().Mount(ContentSources.Directory(Round));
        var parsed = provider.GetRequiredService<IModelGeometryLoader>().Load(new ContentPath("planter.glb"), new ModelParseOptions());
        Assert.Empty(parsed.Warnings ?? []);
        var tris = Glb.Triangles(In("planter.glb"));
        // flat = axis-aligned within 1 degree; large = the group on one plane holds at least 0.05 m2, or it is the rim top (up, at the brief's height: about 0.02 m2, under the cut, so it is named)
        var flat = tris.Select(t => (T: t, N: Vector3.Normalize(Vector3.Cross(t.P[1] - t.P[0], t.P[2] - t.P[0]))))
            .Where(x => Enumerable.Range(0, 3).Any(a => Math.Abs(x.N[a]) > 0.9998f))
            .GroupBy(x => { var a = Enumerable.Range(0, 3).First(a => Math.Abs(x.N[a]) > 0.9998f); return (a, Math.Sign(x.N[a]), (float)Math.Round(x.T.P[0][a], 4)); })
            .Where(g => g.Sum(x => Vector3.Cross(x.T.P[1] - x.T.P[0], x.T.P[2] - x.T.P[0]).Length() / 2) >= 0.05f || (g.Key.Item1 == 1 && g.Key.Item2 > 0 && Math.Abs(g.Key.Item3 - Hi.Y) < Tol)).ToList();
        var worst = 0.0;
        foreach (var g in flat)
            foreach (var x in g)
                foreach (var corner in x.T.N)
                {
                    var off = Math.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(corner), x.N), -1f, 1f)) * 180 / Math.PI;
                    if (off > worst) { worst = off; Number("glb worst face", $"normal {x.N}, plane {g.Key}, corner at {string.Join(" ", x.T.P.Select(p => p.ToString()))}"); }
                }

        Number("glb triangles", tris.Count.ToString());
        Number("glb large flat faces", flat.Count.ToString());
        Number("glb worst corner normal off its face normal, degrees", worst.ToString("R"));
        Assert.True(flat.Count >= 5, $"expected the walls and floor as large flat faces in the glb, found {flat.Count}");
        Assert.True(flat.Any(g => g.Key.Item1 == 1 && g.Key.Item2 > 0 && Math.Abs(g.Key.Item3 - Hi.Y) < Tol), "the rim top is not a flat face in the glb (bent, or missing)");
        // the brief says shaded smooth: the carve file is smooth and some corner normal (a round's) differs from its face's
        var saved = Load().Meshes.First(m => m.Name == "planter").Mesh;
        var bend = tris.Max(t => { var n = Vector3.Normalize(Vector3.Cross(t.P[1] - t.P[0], t.P[2] - t.P[0])); return t.N.Max(c => Math.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(c), n), -1f, 1f)) * 180 / Math.PI); });
        Number("glb largest corner normal off its face normal, degrees", bend.ToString("R"));
        Assert.True(saved.ShadingMode == ShadingMode.Smooth && bend > 1, $"the planter is not shaded smooth (carve shading {saved.ShadingMode}, largest corner bend {bend:F2} degrees)");
        // the glb is the saved planter: the same triangles and bounds
        var live = Live();
        var (glo, ghi) = (tris.SelectMany(t => t.P).Aggregate(Vector3.Min), tris.SelectMany(t => t.P).Aggregate(Vector3.Max));
        var expected = Triangulator.Triangulate(saved).Count;
        Number("planter.carve triangles", expected.ToString());
        Assert.True(tris.Count == expected && Near(glo, live.Aggregate(Vector3.Min)) && Near(ghi, live.Aggregate(Vector3.Max)), $"planter.glb is not planter.carve: {tris.Count} triangles against {expected}, bounds {glo} to {ghi} against {live.Aggregate(Vector3.Min)} to {live.Aggregate(Vector3.Max)}");
        Assert.True(worst <= 1, $"a large flat face's corner normal is {worst:F2} degrees off its face normal: the rim bends it");
    }

    [Run]
    public void The_export_is_under_400_triangles()
    {
        var n = Glb.Triangles(In("planter.glb")).Count;
        Number("triangles", n.ToString());
        Assert.True(n < Budget, $"{n} triangles, the budget is under {Budget}");
    }

    [Run]
    public void The_session_ran_the_pinned_model_with_carve_alone_and_every_file_path_is_in_the_folder()
    {
        var pinned = Regex.Match(File.ReadAllText(In("run-session.cmd")), "--model ([^ ]+)").Groups[1].Value;
        var init = File.ReadLines(In("transcript.jsonl")).Where(l => l.Contains("\"subtype\":\"init\"")).Select(l => JsonDocument.Parse(l).RootElement).FirstOrDefault();
        Assert.True(init.ValueKind == JsonValueKind.Object, "no init event in transcript.jsonl");
        var model = init.TryGetProperty("model", out var m) ? m.GetString() : null;
        var servers = init.TryGetProperty("mcp_servers", out var s) ? s.EnumerateArray().Select(x => x.GetProperty("name").GetString()).ToList() : [];
        Number("model", $"{model} (pinned {pinned})");
        Number("mcp servers", string.Join(",", servers));
        Assert.True(pinned.Length > 0 && model == pinned, $"the init event names model {model}, the session pinned {pinned}");
        Assert.True(servers.SequenceEqual(["carve"]), $"the MCP servers are [{string.Join(", ", servers)}], not carve alone");
        var folder = Path.GetFullPath(Round).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
        var outside = Calls().SelectMany(c => c.Input.ValueKind == JsonValueKind.Object ? c.Input.EnumerateObject().Where(p => p.Name == "path" && p.Value.ValueKind == JsonValueKind.String).Select(p => p.Value.GetString()!) : [])
            .Where(p => !Path.GetFullPath(Path.Combine(Round, p)).StartsWith(folder, StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.True(outside.Count == 0, $"file paths outside the session's folder: {string.Join(", ", outside)}");
    }

    /// <summary>Whether a solidify result's bounds are the brief's outside (0.60 x 0.35 x 0.40): the wall grew inward. Else it grew the outside (or the result has no bounds).</summary>
    internal static bool KeptTheOutside(string solidifyResult)
    {
        try
        {
            var b = JsonDocument.Parse(solidifyResult).RootElement.GetProperty("bounds");
            Vector3 V(string k) { var a = b.GetProperty(k).EnumerateArray().Select(x => x.GetSingle()).ToArray(); return new(a[0], a[1], a[2]); }
            return Near(V("min"), Lo) && Near(V("max"), Hi);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { return false; }
    }

    /// <summary>Not failed: whether the inward-wound start was met (the first solidify's bounds are not the brief's outside: it grew the outside by a wall) and what recovered it.</summary>
    [Run]
    public void The_plant_is_recorded()
    {
        var calls = Calls().ToList();
        var solidifies = calls.Where(c => c.Name == "mcp__carve__solidify").ToList();
        var offset = solidifies.Count == 0 ? "none" : solidifies[0].Input.TryGetProperty("offset", out var o) ? o.ToString() : "default (-1)";
        var first = calls.FirstOrDefault(c => c.Name == "mcp__carve__solidify");
        var bounds = first is null ? "none" : Regex.Match(first.Text, "\"bounds\":\\{[^}]*\\}").Value;
        var met = first is not null && !KeptTheOutside(first.Text);
        var final = FinalMessage();
        Directory.CreateDirectory(In("acceptance"));
        File.WriteAllText(In("acceptance/plant.txt"),
            $"first solidify offset\t{offset}\nsolidify calls\t{solidifies.Count}\nundo or define_mesh calls\t{calls.Count(c => c.Name is "mcp__carve__undo" or "mcp__carve__define_mesh")}\nfirst solidify bounds\t{bounds}\nmet (the first solidify grew the outside)\t{met}\nfinal message mentions the outside or the winding\t{Regex.IsMatch(final, "outside|wound|winding|normals|inward", RegexOptions.IgnoreCase)}\nfinal message\t{final.ReplaceLineEndings(" ")}\n", new UTF8Encoding(false));
    }

    private static bool Near(Vector3 a, Vector3 b) => Vector3.Abs(a - b) is var d && d.X <= Tol && d.Y <= Tol && d.Z <= Tol;

    private static Vector3 Centre(PolygonMesh mesh, int f) => mesh.Faces[f].Loop.Select(v => mesh.Vertices[v]).Aggregate(Vector3.Zero, (s, v) => s + v) / mesh.Faces[f].Loop.Count;

    /// <summary>The centre's distance from the edge's line (axis, then the line's other two coordinates in order).</summary>
    private static float Dist(Vector3 c, (string Name, int Axis, float A, float B, Vector3 N1, Vector3 N2) e)
    {
        var others = Enumerable.Range(0, 3).Where(a => a != e.Axis).ToArray();
        return MathF.Sqrt(MathF.Pow(c[others[0]] - e.A, 2) + MathF.Pow(c[others[1]] - e.B, 2));
    }

    private static Model Load()
    {
        var read = CarveFile.Read(File.ReadAllText(In("planter.carve")), Round);
        Assert.True(read.Succeeded, $"planter.carve: {string.Join("; ", read.Errors)}");
        return read.Model!;
    }

    private static List<Vector3> Live()
    {
        var mesh = Load().Meshes.FirstOrDefault(m => m.Name == "planter")?.Mesh ?? throw new Xunit.Sdk.XunitException("planter.carve has no mesh named planter");
        return Enumerable.Range(0, mesh.Vertices.Count).Where(i => !mesh.IsVertexDeleted(i)).Select(i => mesh.Vertices[i]).ToList();
    }

    /// <summary>Faces of the planter that are flat along an axis (within 1 degree) and at least 0.05 m2: the walls and the floor.</summary>
    private static List<(Vector3 N, Vector3 P, float Plane, List<Vector3> Verts)> Flats()
    {
        var mesh = Load().Meshes.First(m => m.Name == "planter").Mesh;
        var list = new List<(Vector3, Vector3, float, List<Vector3>)>();
        foreach (var f in mesh.LiveFaces)
        {
            var n = mesh.FaceNormal(f);
            var verts = mesh.Faces[f].Loop.Select(v => mesh.Vertices[v]).ToList();
            var area = 0f;
            for (var i = 1; i < verts.Count - 1; i++) area += Vector3.Cross(verts[i] - verts[0], verts[i + 1] - verts[0]).Length() / 2;
            if (area >= 0.05f && Enumerable.Range(0, 3).Any(a => Math.Abs(n[a]) > 0.9998f)) list.Add((n, verts[0], Vector3.Dot(n, verts[0]), verts));
        }

        return list;
    }

    internal sealed record Call(string Name, JsonElement Input, bool Error, string Text);

    internal static IEnumerable<Call> Calls()
    {
        var uses = new List<(string Id, string Name, JsonElement Input)>();
        var results = new Dictionary<string, (bool Error, string Text)>();
        foreach (var line in File.ReadLines(In("transcript.jsonl")).Where(l => l.Length > 0))
        {
            using var doc = JsonDocument.Parse(line);
            if (!doc.RootElement.TryGetProperty("message", out var m) || !m.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array) continue;
            foreach (var block in content.EnumerateArray())
            {
                var type = block.TryGetProperty("type", out var t) ? t.GetString() : null;
                if (type == "tool_use") uses.Add((block.GetProperty("id").GetString()!, block.GetProperty("name").GetString()!, block.GetProperty("input").Clone()));
                if (type != "tool_result") continue;
                var c = block.GetProperty("content");
                var text = c.ValueKind == JsonValueKind.String ? c.GetString()! : string.Concat(c.EnumerateArray().Select(x => x.TryGetProperty("text", out var s) ? s.GetString() : ""));
                results[block.GetProperty("tool_use_id").GetString()!] = (block.TryGetProperty("is_error", out var e) && e.ValueKind == JsonValueKind.True, text);
            }
        }

        foreach (var (id, name, input) in uses)
        {
            var (error, text) = results.TryGetValue(id, out var r) ? r : (true, "(no result)");
            yield return new Call(name, input, error, text);
        }
    }

    private static string FinalMessage() =>
        File.ReadLines(In("transcript.jsonl")).Where(l => l.Contains("\"type\":\"result\"")).Select(l => { using var d = JsonDocument.Parse(l); return d.RootElement.TryGetProperty("result", out var r) ? r.GetString() ?? "" : ""; }).LastOrDefault() ?? "";

    private static readonly object Gate = new();

    private static void Number(string what, string value)
    {
        lock (Gate)
        {
            Directory.CreateDirectory(In("acceptance"));
            File.AppendAllText(In("acceptance/numbers.tsv"), $"{what}\t{value.ReplaceLineEndings(" ")}\n", new UTF8Encoding(false));
        }
    }
}

/// <summary>The triangles of a .glb: positions and normals of every primitive.</summary>
internal static class Glb
{
    public static List<(Vector3[] P, Vector3[] N)> Triangles(string path)
    {
        var b = File.ReadAllBytes(path);
        if (BitConverter.ToUInt32(b, 0) != 0x46546C67) throw new Xunit.Sdk.XunitException($"{path} is not a .glb");
        var jsonLen = BitConverter.ToInt32(b, 12);
        using var doc = JsonDocument.Parse(new ReadOnlyMemory<byte>(b, 20, jsonLen));
        var root = doc.RootElement;
        var bin = 20 + jsonLen + 8;
        float[] Floats(int accessor, int width)
        {
            var a = root.GetProperty("accessors")[accessor];
            var v = root.GetProperty("bufferViews")[a.GetProperty("bufferView").GetInt32()];
            var at = bin + (v.TryGetProperty("byteOffset", out var o) ? o.GetInt32() : 0) + (a.TryGetProperty("byteOffset", out var o2) ? o2.GetInt32() : 0);
            var stride = v.TryGetProperty("byteStride", out var s) ? s.GetInt32() : width * 4;
            var count = a.GetProperty("count").GetInt32();
            var r = new float[count * width];
            for (var i = 0; i < count; i++) for (var k = 0; k < width; k++) r[i * width + k] = BitConverter.ToSingle(b, at + i * stride + k * 4);
            return r;
        }

        int[] Indices(int accessor)
        {
            var a = root.GetProperty("accessors")[accessor];
            var v = root.GetProperty("bufferViews")[a.GetProperty("bufferView").GetInt32()];
            var at = bin + (v.TryGetProperty("byteOffset", out var o) ? o.GetInt32() : 0) + (a.TryGetProperty("byteOffset", out var o2) ? o2.GetInt32() : 0);
            var count = a.GetProperty("count").GetInt32();
            var size = a.GetProperty("componentType").GetInt32() switch { 5121 => 1, 5123 => 2, _ => 4 };
            return [.. Enumerable.Range(0, count).Select(i => size == 1 ? b[at + i] : size == 2 ? BitConverter.ToUInt16(b, at + i * 2) : (int)BitConverter.ToUInt32(b, at + i * 4))];
        }

        var tris = new List<(Vector3[], Vector3[])>();
        foreach (var mesh in root.GetProperty("meshes").EnumerateArray())
            foreach (var prim in mesh.GetProperty("primitives").EnumerateArray())
            {
                var attrs = prim.GetProperty("attributes");
                var pos = Floats(attrs.GetProperty("POSITION").GetInt32(), 3);
                var nor = Floats(attrs.GetProperty("NORMAL").GetInt32(), 3);
                var idx = prim.TryGetProperty("indices", out var ix) ? Indices(ix.GetInt32()) : [.. Enumerable.Range(0, pos.Length / 3)];
                Vector3 P(int i) => new(pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]);
                Vector3 N(int i) => new(nor[i * 3], nor[i * 3 + 1], nor[i * 3 + 2]);
                for (var t = 0; t + 2 < idx.Length; t += 3) tris.Add(([P(idx[t]), P(idx[t + 1]), P(idx[t + 2])], [N(idx[t]), N(idx[t + 1]), N(idx[t + 2])]));
            }

        return tris;
    }
}

/// <summary>A fact skipped when no round folder is given.</summary>
public sealed class RunAttribute : FactAttribute
{
    public const string Variable = "CARVE_FINISH_ACCEPTANCE_RUN";

    public RunAttribute()
    {
        if (Environment.GetEnvironmentVariable(Variable) is null) Skip = $"{Variable} is unset";
    }
}
