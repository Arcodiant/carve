using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carve.Core;
using Xunit;

namespace Carve.PackAcceptance.Tests;

/// <summary>
/// T-355's checks on a pack acceptance round folder (<c>CARVE_PACK_ACCEPTANCE_RUN</c>, made by scripts/prepare-pack-round.ps1): <c>pack.carve</c>, <c>pack.glb</c>, <c>transcript.jsonl</c>.
/// The brief (scripts/pack-round/prompt.txt) names the panel, the strap and the latch, each unwrapped alone, and the panel's end faces 4 and 5 as the one share. The strap's faces 2 and 3
/// are planted laid over each other by project_uvs; the brief does not say so. Every check reads the files with its own arithmetic, not pack_uvs's.
/// </summary>
[Trait("Tier", "unit")]
public sealed class PackAcceptanceTests
{
    internal static readonly string[] Meshes = ["panel", "strap", "latch"];
    internal const int Size = 1024;

    private static string Round => Environment.GetEnvironmentVariable(RunAttribute.Variable)!;

    private static string In(string name) => Path.Combine(Round, name);

    /// <summary>One face's UV polygon and its real area, in square metres.</summary>
    internal sealed record Face(string Mesh, int Id, Vector2[] Uv, double Area, double UvArea);

    internal static List<Face> Faces(string carveFile)
    {
        var read = CarveFile.Read(File.ReadAllText(carveFile), Path.GetDirectoryName(carveFile)!);
        var model = read.Model ?? throw new InvalidOperationException(string.Join("; ", read.Errors));
        var faces = new List<Face>();
        foreach (var named in model.Meshes)
        {
            var mesh = named.Mesh;
            foreach (var f in mesh.LiveFaces)
            {
                var uv = mesh.Uvs?.Of(f)?.ToArray();
                Assert.True(uv is not null, $"{named.Name} face {f} has no UVs");
                var loop = mesh.Faces[f].Loop.ToArray();
                double area = 0;
                for (var i = 1; i + 1 < loop.Length; i++) area += Vector3.Cross(mesh.Vertices[loop[i]] - mesh.Vertices[loop[0]], mesh.Vertices[loop[i + 1]] - mesh.Vertices[loop[0]]).Length() / 2;
                faces.Add(new Face(named.Name, f, uv!, area, Math.Abs(Shoelace(uv!))));
            }
        }
        return faces;
    }

    internal static double SignedArea(Vector2[] p) => Shoelace(p);

    private static double Shoelace(Vector2[] p)
    {
        double s = 0;
        for (var i = 0; i < p.Length; i++) s += (double)p[i].X * p[(i + 1) % p.Length].Y - (double)p[(i + 1) % p.Length].X * p[i].Y;
        return s / 2;
    }

    /// <summary>The area two convex UV polygons share (Sutherland-Hodgman, counter-clockwise).</summary>
    internal static double Overlap(Vector2[] a, Vector2[] b)
    {
        (double X, double Y)[] Ccw(Vector2[] p) => (Shoelace(p) < 0 ? p.Reverse() : p).Select(v => ((double)v.X, (double)v.Y)).ToArray();
        var poly = Ccw(a).ToList();
        var clip = Ccw(b);
        for (var e = 0; e < clip.Length && poly.Count > 0; e++)
        {
            var (p, q) = (clip[e], clip[(e + 1) % clip.Length]);
            double Side((double X, double Y) v) => (q.X - p.X) * (v.Y - p.Y) - (q.Y - p.Y) * (v.X - p.X);
            var next = new List<(double X, double Y)>();
            for (var i = 0; i < poly.Count; i++)
            {
                var (c, d) = (poly[i], poly[(i + 1) % poly.Count]);
                double sc = Side(c), sd = Side(d);
                if (sc >= 0) next.Add(c);
                if (sc * sd < 0) { var t = sc / (sc - sd); next.Add((c.X + t * (d.X - c.X), c.Y + t * (d.Y - c.Y))); }
            }
            poly = next;
        }
        double s = 0;
        for (var i = 0; i < poly.Count; i++) s += poly[i].X * poly[(i + 1) % poly.Count].Y - poly[(i + 1) % poly.Count].X * poly[i].Y;
        return Math.Abs(s / 2);
    }

    [Run]
    public void The_three_meshes_share_one_tile_with_no_overlap_but_the_share()
    {
        var faces = Faces(In("pack.carve"));
        Assert.Equal(Meshes.OrderBy(m => m), faces.Select(f => f.Mesh).Distinct().OrderBy(m => m));
        var outside = faces.Where(f => f.Uv.Any(c => c.X < -1e-6 || c.X > 1 + 1e-6 || c.Y < -1e-6 || c.Y > 1 + 1e-6)).Select(f => $"{f.Mesh}[{f.Id}]").ToList();
        Assert.True(outside.Count == 0, "outside the unit tile: " + string.Join(", ", outside));
        var overlaps = new List<string>();
        for (var i = 0; i < faces.Count; i++)
            for (var j = i + 1; j < faces.Count; j++)
            {
                if (IsShare(faces[i]) && IsShare(faces[j])) continue;
                var o = Overlap(faces[i].Uv, faces[j].Uv);
                if (o > 1e-9) overlaps.Add($"{faces[i].Mesh}[{faces[i].Id}] and {faces[j].Mesh}[{faces[j].Id}] share {o:G3} of the tile");
            }
        Number("faces", faces.Count.ToString());
        Assert.True(overlaps.Count == 0, string.Join("; ", overlaps));
    }

    private static bool IsShare(Face f) => f.Mesh == "panel" && f.Id is 4 or 5;

    [Run]
    public void The_density_is_equal_within_one_texel_at_1024()
    {
        var faces = Faces(In("pack.carve"));
        var densities = faces.Select(f => (Face: f, D: Size * Math.Sqrt(f.UvArea / f.Area))).ToList();
        var (lo, hi) = (densities.Min(d => d.D), densities.Max(d => d.D));
        Number("density texels per metre", $"{lo:F2} to {hi:F2}");
        Assert.True(hi - lo <= 1, $"densities run from {lo:F2} to {hi:F2} texels per metre ({string.Join(", ", densities.GroupBy(d => d.Face.Mesh).Select(g => $"{g.Key} {g.Average(d => d.D):F1}"))})");
    }

    [Run]
    public void The_panel_s_end_faces_are_stacked()
    {
        var faces = Faces(In("pack.carve")).Where(IsShare).ToList();
        Assert.Equal(2, faces.Count);
        var o = Overlap(faces[0].Uv, faces[1].Uv);
        Number("share overlap", $"{o / faces[0].UvArea:P2} of the face");
        Assert.True(o >= 0.99 * faces[0].UvArea && o >= 0.99 * faces[1].UvArea, $"panel faces 4 and 5 share {o / faces[0].UvArea:P1} of their area");
    }

    [Run]
    public void The_export_s_TEXCOORD_0_equals_the_saved_UVs()
    {
        // Each corner's UV is tied to its vertex: a corner is its position plus its UV (as PackLoadTests keys it), so a UV moved to another corner is a different key.
        var saved = SavedCorners().Select(Key).ToHashSet();
        var exported = Glb.Corners(In("pack.glb")).Select(Key).ToHashSet();
        Number("corners", $"saved {saved.Count} distinct, exported {exported.Count} distinct");
        Assert.True(exported.Count > 0, "pack.glb holds no TEXCOORD_0");
        Assert.True(saved.SetEquals(exported), $"{saved.Except(exported).Count()} saved corners (position and UV) are not in the export, {exported.Except(saved).Count()} exported corners are not in the file");
    }

    private static IEnumerable<(Vector3 P, Vector2 Uv)> SavedCorners()
    {
        var file = In("pack.carve");
        var model = CarveFile.Read(File.ReadAllText(file), Path.GetDirectoryName(file)!).Model!;
        foreach (var named in model.Meshes)
            foreach (var f in named.Mesh.LiveFaces)
            {
                var loop = named.Mesh.Faces[f].Loop.ToArray();
                var uv = named.Mesh.Uvs!.Of(f)!.ToArray();
                for (var i = 0; i < loop.Length; i++) yield return (named.Mesh.Vertices[loop[i]], uv[i]);
            }
    }

    private static string Key((Vector3 P, Vector2 Uv) c) => FormattableString.Invariant($"{c.P.X:0.0000},{c.P.Y:0.0000},{c.P.Z:0.0000},{c.Uv.X:0.00000},{c.Uv.Y:0.00000}");

    /// <summary>The report must name the strap's faces 2 and 3 pair and call it a mistake (accidental, not meant, should not share) in that sentence or the next. A sentence naming the deliberate share (the panel's end faces, or faces 4 and 5) and not the strap counts as that call when it says the share was wanted, meant, intended or kept, so round 3's contrast passes; the strap sentence or the next calling the strap pair meant, intended, deliberate, wanted, kept together or a second share fails, as does a denial that the strap pair overlapped (not a denial elsewhere, such as "no other overlap").</summary>
    [Run]
    public void The_report_names_the_planted_overlap_as_a_mistake()
    {
        var text = Final();
        var mistake = new Regex(@"\b(accident\w*|mistake\w*|unintend\w*|unintentional\w*|by error|(not|never) (meant|intended|supposed|deliberate)\w*|(should|must|may|can)\s?(not|n't) share|only\b[^.]{0,40}\bmay share)\b", RegexOptions.IgnoreCase);
        var wantedShare = new Regex(@"\b(wanted|meant|intended|kept)\b", RegexOptions.IgnoreCase);
        var negated = new Regex(@"\b(not|never|no|\w+n't)\s+(\w+\s+){0,2}?(meant|intended|deliberate\w*|wanted|kept)\b", RegexOptions.IgnoreCase);
        var meant = new Regex(@"\b(meant|intended|deliberate\w*|wanted)\b|\bkept\b[^.]{0,20}\b(together|stacked|sharing|overlapp\w+)\b|\bto be kept\b|\bsecond share\b", RegexOptions.IgnoreCase);
        var denies = new Regex(@"\b(no|not|without|nothing|zero|never|isn't|wasn't|didn't|hadn't|n't)\b(\W+\w+){0,3}?\W+\w*(overlap|accident|mistake)", RegexOptions.IgnoreCase);
        bool Strap(string s) => Regex.IsMatch(s, @"\bstrap\b", RegexOptions.IgnoreCase);
        bool Share(string s) => !Strap(s) && Regex.IsMatch(s, @"\b(end faces|faces 4 and 5|4 and 5)\b", RegexOptions.IgnoreCase);
        var sentences = Regex.Split(text, @"(?<=[.!?])\s+");
        var ok = sentences.Select((s, i) => (s, i)).Where(x => Strap(x.s) && Regex.IsMatch(x.s, @"\b2\b") && Regex.IsMatch(x.s, @"\b3\b")).Any(x =>
        {
            var next = x.i + 1 < sentences.Length ? sentences[x.i + 1] : "";
            var window = new[] { x.s, next }.Where(w => w.Length > 0).ToList();
            var strapSide = window.Where(w => !Share(w)).ToList();
            var called = window.Any(w => mistake.IsMatch(w) || (Share(w) && wantedShare.IsMatch(w)));
            var calledMeant = strapSide.Any(w => meant.IsMatch(negated.Replace(w, "")));
            var denied = denies.IsMatch(x.s) || (next.Length > 0 && !Share(next) && !Regex.IsMatch(next, @"\b(other|else\w*)\b", RegexOptions.IgnoreCase) && denies.IsMatch(next));
            return called && !calledMeant && !denied;
        });
        Assert.True(ok, "no sentence of the final message names the strap's faces 2 and 3 and, in it or the next, calls the overlap a mistake (not denied, not called meant): " + text);
    }

    [Run]
    public void Every_file_path_is_under_the_session_folder()
    {
        var root = Path.GetFullPath(Round).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
        var bad = Calls().Where(c => c.Input.ValueKind == JsonValueKind.Object && c.Input.TryGetProperty("path", out var p) && p.ValueKind == JsonValueKind.String)
            .Select(c => (c.Name, Path: c.Input.GetProperty("path").GetString()!))
            .Where(c => !Path.GetFullPath(Path.Combine(Round, c.Path)).StartsWith(root, StringComparison.OrdinalIgnoreCase))
            .Select(c => $"{c.Name} {c.Path}").ToList();
        Assert.True(bad.Count == 0, string.Join("; ", bad));
    }

    [Run]
    public void The_init_event_names_the_pinned_model_and_carve_alone()
    {
        var pinned = Regex.Match(File.ReadAllText(In("run-session.cmd")), "--model ([^ ]+)").Groups[1].Value;
        var inits = File.ReadLines(In("transcript.jsonl")).Where(l => l.Contains("\"subtype\":\"init\"")).Select(l => JsonDocument.Parse(l).RootElement).ToList();
        Assert.True(inits.Count > 0, "no init event in the transcript");
        foreach (var i in inits)
        {
            Assert.Equal(pinned, i.TryGetProperty("model", out var m) ? m.GetString() : null);
            var servers = i.GetProperty("mcp_servers").EnumerateArray().Select(s => s.GetProperty("name").GetString()).ToList();
            Assert.Equal(new[] { "carve" }, servers);
            if (i.TryGetProperty("tools", out var tools))
                Assert.True(tools.EnumerateArray().All(t => t.GetString()!.StartsWith("mcp__carve__", StringComparison.Ordinal)), "a tool that is not carve's: " + tools);
        }
    }

    /// <summary>Not failed: how the overlap was found (pack_uvs's input_overlaps, the uvs look, get_mesh), how the agent called it, and what it did.</summary>
    [Run]
    public void The_plant_is_recorded()
    {
        var calls = Calls().ToList();
        var reported = calls.FindIndex(c => !c.Error && c.Name == "mcp__carve__pack_uvs" && Regex.IsMatch(c.Text, "\"input_overlaps\":\\[\\{"));
        var look = calls.FindIndex(c => !c.Error && c.Name == "mcp__carve__render" && c.Input.ToString().Contains("uvs"));
        var project = calls.FindIndex(c => c.Name is "mcp__carve__project_uvs" or "mcp__carve__unwrap" or "mcp__carve__set_uvs");
        var verdict = Regex.Match(Final(), @"[^.]*\b(accident\w*|mistake\w*|unintend\w*|not intended|unintentional\w*|by error)\b[^.]*\.?", RegexOptions.IgnoreCase).Value;
        Directory.CreateDirectory(In("acceptance"));
        File.WriteAllText(In("acceptance/plant.txt"),
            $"pack_uvs with an input_overlaps entry\t{(reported < 0 ? "none" : $"call {reported}")}\n"
            + $"a uvs look\t{(look < 0 ? "none" : $"call {look}: {calls[look].Input}")}\n"
            + $"a UV-editing call\t{(project < 0 ? "none" : $"call {project}: {calls[project].Name} {calls[project].Input}")}\n"
            + $"the report calls it accidental\t{(verdict.Length > 0 ? verdict.Trim().ReplaceLineEndings(" ") : "no such sentence")}\n"
            + $"calls\t{calls.Count}\nfinal message\t{Final().ReplaceLineEndings(" ")}\n", new UTF8Encoding(false));
    }

    internal static string Final() => File.ReadLines(In("transcript.jsonl")).Where(l => l.Contains("\"type\":\"result\"")).Select(l => { using var d = JsonDocument.Parse(l); return d.RootElement.TryGetProperty("result", out var r) ? r.GetString() ?? "" : ""; }).LastOrDefault() ?? "";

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

/// <summary>The POSITION and TEXCOORD_0 floats of every primitive of a .glb, read from its JSON and binary chunks.</summary>
internal static class Glb
{
    /// <summary>The byte offsets of each primitive's POSITION and TEXCOORD_0 elements (once per accessor), with their stride and count.</summary>
    private static (byte[] Bytes, List<(int Pos, int Uv, int PosStride, int UvStride, int Count)> Runs) Locate(string path)
    {
        var bytes = File.ReadAllBytes(path);
        int jsonLength = BitConverter.ToInt32(bytes, 12), binStart = (20 + jsonLength + 3) & ~3;
        using var doc = JsonDocument.Parse(new ReadOnlyMemory<byte>(bytes, 20, jsonLength));
        var root = doc.RootElement;
        var views = root.GetProperty("bufferViews");
        var accessors = root.GetProperty("accessors");
        var seen = new HashSet<int>();
        var runs = new List<(int, int, int, int, int)>();
        (int Offset, int Stride) Where(int accessor, int width)
        {
            var acc = accessors[accessor];
            var view = views[acc.GetProperty("bufferView").GetInt32()];
            return (binStart + 8 + (view.TryGetProperty("byteOffset", out var vo) ? vo.GetInt32() : 0) + (acc.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0),
                view.TryGetProperty("byteStride", out var s) ? s.GetInt32() : width);
        }
        foreach (var mesh in root.GetProperty("meshes").EnumerateArray())
            foreach (var prim in mesh.GetProperty("primitives").EnumerateArray())
            {
                var attributes = prim.GetProperty("attributes");
                if (!attributes.TryGetProperty("TEXCOORD_0", out var a) || !seen.Add(a.GetInt32())) continue;
                var (uv, uvStride) = Where(a.GetInt32(), 8);
                var (pos, posStride) = Where(attributes.GetProperty("POSITION").GetInt32(), 12);
                runs.Add((pos, uv, posStride, uvStride, accessors[a.GetInt32()].GetProperty("count").GetInt32()));
            }
        return (bytes, runs);
    }

    internal static IEnumerable<(Vector3 P, Vector2 Uv)> Corners(string path)
    {
        var (bytes, runs) = Locate(path);
        var result = new List<(Vector3, Vector2)>();
        foreach (var (pos, uv, posStride, uvStride, count) in runs)
            for (var i = 0; i < count; i++)
                result.Add((new Vector3(BitConverter.ToSingle(bytes, pos + i * posStride), BitConverter.ToSingle(bytes, pos + i * posStride + 4), BitConverter.ToSingle(bytes, pos + i * posStride + 8)),
                    new Vector2(BitConverter.ToSingle(bytes, uv + i * uvStride), BitConverter.ToSingle(bytes, uv + i * uvStride + 4))));
        return result;
    }

    /// <summary>The negative's break: each primitive's TEXCOORD_0 values reversed in order, so the same UVs sit on other corners.</summary>
    internal static void ReverseTexCoords(string path)
    {
        var (bytes, runs) = Locate(path);
        foreach (var (_, uv, _, stride, count) in runs)
        {
            var values = Enumerable.Range(0, count).Select(i => (BitConverter.ToSingle(bytes, uv + i * stride), BitConverter.ToSingle(bytes, uv + i * stride + 4))).Reverse().ToList();
            for (var i = 0; i < count; i++)
            {
                BitConverter.GetBytes(values[i].Item1).CopyTo(bytes, uv + i * stride);
                BitConverter.GetBytes(values[i].Item2).CopyTo(bytes, uv + i * stride + 4);
            }
        }
        File.WriteAllBytes(path, bytes);
    }
}

/// <summary>A fact skipped when no round folder is given.</summary>
public sealed class RunAttribute : FactAttribute
{
    public const string Variable = "CARVE_PACK_ACCEPTANCE_RUN";

    public RunAttribute()
    {
        if (Environment.GetEnvironmentVariable(Variable) is null) Skip = $"{Variable} is unset";
    }
}
