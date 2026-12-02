using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using Carve.Scenario.Crate;
using Carve.Scenario.Cuts;
using Carve.Scenario.Shed;
using static Carve.Scenario.Cuts.CutsChecks;
using static Carve.Scenario.Shapes.ShapesChecks;
using static Carve.Scenario.Shapes.TurnMirrorChecks;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Shapes;

/// <summary>
/// T-286, <c>sweep</c>: a picture frame (an L outline, a rebated section, swept round the closed rectangle 1.2 x 0.8 lying flat, up +y) and a handle (an octagon swept along
/// an open bent path of 4 points, not symmetric, up +y). Everything is worked from the geometry and the tool's description alone: the vertex
/// positions (the frame's are the rectangle grown by the outline's offset on each side, mitred at the corners; the handle's are the offset
/// lines of two segments met), the outward normal of every face (the frame's by sampling a point just in and just out of the L-section ring,
/// the handle's by pointing away from the centreline), and every corner's metre UV (u round the outline, v along the centreline, never mirrored,
/// which fixes the way round u runs). <c>check</c> says nothing on the frame and only UV overlap on the capped handle. Both are shaded from the
/// front, the back left and above, in the wireframe, and in the checker look, where the cell each sampled pixel shows is the one the UV of that
/// point names. Breaks: <c>sweep-no-mitre</c> predicts the frame's corners butt-jointed and <c>sweep-twist</c> its profile flipped at one corner;
/// each must fail.
/// </summary>
internal sealed class SweepStage : IShapesStage
{
    private const int Size = 512;
    private const float Width = 1.2f, Depth = 0.8f;

    /// <summary>The L: a slab 0.04 wide and 0.02 high with a lip 0.02 wide and 0.06 high on its outer edge (a rebate), x outward from the opening, y up.</summary>
    private static readonly float[][] L = [[0, 0], [0.06f, 0], [0.06f, 0.06f], [0.04f, 0.06f], [0.04f, 0.02f], [0, 0.02f]];
    private static readonly Vector3[] Rect = [new(0, 0, 0), new(0, 0, Depth), new(Width, 0, Depth), new(Width, 0, 0)];
    private static readonly Vector3[] Bent = [new(0, 0, 0), new(0.8f, 0, 0), new(1.1f, 0, 0.6f), new(1.1f, 0, 1.4f)];
    private static readonly float[][] Octagon = [.. Enumerable.Range(0, 8).Select(k => new[] { 0.05f * MathF.Cos((22.5f + 45 * k) * MathF.PI / 180), 0.05f * MathF.Sin((22.5f + 45 * k) * MathF.PI / 180) })];

    /// <summary>What a swept mesh is predicted from: its outline, path, whether closed, and the up vector.</summary>
    private sealed record Layout(float[][] Outline, Vector3[] Path, bool Closed, Vector3 Up)
    {
        public int K => Outline.Length;
        public int Segments => Closed ? Path.Length : Path.Length - 1;
        public Vector3 Tangent(int i) => Vector3.Normalize(Path[(i + 1) % Path.Length] - Path[i]);
        public Vector3 Side(int i) => Vector3.Normalize(Vector3.Cross(Tangent(i), Up));
        public float Perimeter => Enumerable.Range(0, K).Sum(j => Dist(j));
        public float Cum(int j) => Enumerable.Range(0, j).Sum(Dist);
        public float Centre(int i) => Enumerable.Range(0, i).Sum(k => Vector3.Distance(Path[k], Path[(k + 1) % Path.Length]));
        private float Dist(int j) => Vector2.Distance(new(Outline[j][0], Outline[j][1]), new(Outline[(j + 1) % K][0], Outline[(j + 1) % K][1]));
    }

    private static readonly Layout Frame = new(L, Rect, true, Vector3.UnitY), Handle = new(Octagon, Bent, false, Vector3.UnitY);

    public async Task RunAsync(ScenarioDriver driver)
    {
        await CallJsonAsync(driver, "clear", new { });
        var made = await CallJsonAsync(driver, "sweep", new { name = "Frame", outline = L, path = Rect.Select(p => Arr(p)), closed = true });
        Summary("sweep frame", made, 24, 24, true);
        await Judge(driver, "frame", Frame, FrameVertex, FrameProbes, [("top", ShapesPlan.Top, [(1, 4), (3, 2)]), ("front", ShapesPlan.Front, [(3, 3)]), ("back-left", ShapesPlan.BackLeft, [(2, 3)])]);

        // The frame is the L-section ring: the volume of a mitred ring is the area times the length of the centroid's rectangle (the profile's centroid is 0.038 out).
        var volume = (await CallJsonAsync(driver, "check", new { mesh = "Frame" })).GetProperty("stats").GetProperty("volume").GetSingle();
        var want = ShapesPlan.Is("sweep-no-mitre") ? 0.002f * 4 : 0.002f * (4 + 8 * 0.038f);
        if (MathF.Abs(volume - want) > 1e-5f)
        {
            Note($"sweep frame: volume {volume}, expected {want}");
        }

        await CallJsonAsync(driver, "clear", new { });
        made = await CallJsonAsync(driver, "sweep", new { name = "Handle", outline = Octagon, path = Bent.Select(p => Arr(p)) });
        Summary("sweep handle", made, 32, 26, true);
        await Judge(driver, "handle", Handle, HandleVertex, HandleProbes, [("front", ShapesPlan.Front, [(0, 7), (1, 7)]), ("top", ShapesPlan.Top, [(0, 1), (2, 1)])]);
        await CallJsonAsync(driver, "clear", new { });
    }

    /// <summary>The frame's ring r point (q, height z): the rectangle's corner moved q outward on both its sides (the mitre), at that height.</summary>
    private static Vector3 FrameVertex(int r, float q, float z)
    {
        var corner = Rect[r];
        var (sx, sz) = r switch { 0 => (-1, -1), 1 => (-1, 1), 2 => (1, 1), _ => (1, -1) };
        if (ShapesPlan.Is("sweep-no-mitre"))
        {
            // Butt joints: a corner takes only the side of its outgoing segment.
            return r switch { 0 => new(corner.X - q, z, corner.Z), 1 => new(corner.X, z, corner.Z + q), 2 => new(corner.X + q, z, corner.Z), _ => new(corner.X, z, corner.Z - q) };
        }

        if (ShapesPlan.Is("sweep-twist") && r == 2)
        {
            z = 0.06f - z;
        }

        return new(corner.X + sx * q, z, corner.Z + sz * q);
    }

    /// <summary>The handle's ring r point (x, y): the end rings are square on their segment, a corner is where the two segments' offset lines meet (in the xz plane, y up).</summary>
    private static Vector3 HandleVertex(int r, float x, float y)
    {
        Vector2 T(int i) => Vector2.Normalize(new Vector2(Bent[i + 1].X - Bent[i].X, Bent[i + 1].Z - Bent[i].Z));
        Vector2 S(int i) => new(-T(i).Y, T(i).X); // tangent x up
        var at = new Vector2(Bent[r].X, Bent[r].Z);
        Vector2 xz;
        if (r == 0 || r == Bent.Length - 1)
        {
            var i = r == 0 ? 0 : r - 1;
            xz = at + x * S(i);
        }
        else
        {
            // at + x S(a) + l T(a) = at + x S(b) + m T(b), solved for l by Cramer's rule.
            var (ta, tb, d) = (T(r - 1), T(r), x * (S(r) - S(r - 1)));
            var det = -ta.X * tb.Y + tb.X * ta.Y;
            var l = (-d.X * tb.Y + tb.X * d.Y) / det;
            xz = at + x * S(r - 1) + l * ta;
        }

        return new(xz.X, y, xz.Y);
    }

    private static (string Name, Vector3 At)[] FrameProbes(Solid solid) =>
        [.. Enumerable.Range(-1, 15).SelectMany(i => Enumerable.Range(-1, 11).SelectMany(k => new[] { -0.02f, 0.01f, 0.04f, 0.08f }.Select(y => ("probe", new Vector3(i * 0.1f, y, k * 0.1f)))))];

    private static (string Name, Vector3 At)[] HandleProbes(Solid solid) =>
        [.. Enumerable.Range(-1, 14).SelectMany(i => Enumerable.Range(-1, 17).SelectMany(k => new[] { -0.06f, 0, 0.06f }.Select(y => ("probe", new Vector3(i * 0.1f, y, k * 0.1f)))))];

    private static async Task Judge(ScenarioDriver driver, string name, Layout layout, Func<int, float, float, Vector3> vertexOf,
        Func<Solid, (string Name, Vector3 At)[]> probes, (string Name, Vector3 Direction, (int Segment, int Edge)[] Faces)[] checkers)
    {
        var solid = await Solid.ReadAsync(driver);
        var (k, m) = (layout.K, layout.Path.Length);
        var sides = layout.Segments * k;
        Equal($"sweep {name}: faces", sides + (layout.Closed ? 0 : 2), solid.Faces.Length);

        // Every vertex is where the geometry puts it: ring r, outline point j.
        for (var r = 0; r < m; r++)
        {
            for (var j = 0; j < k; j++)
            {
                var want = vertexOf(r, layout.Outline[j][0], layout.Outline[j][1]);
                if (Vector3.Distance(solid.Vertices[r * k + j], want) > 1e-4f)
                {
                    Note($"sweep {name}: vertex {r * k + j} is {solid.Vertices[r * k + j]}, expected {want}");
                }
            }
        }

        // Every face is wound outward.
        for (var f = 0; f < solid.Faces.Length; f++)
        {
            var normal = solid.Normal(f);
            var centre = Vector3.Zero;
            foreach (var v in solid.Faces[f].Loop)
            {
                centre += solid.Vertices[v] / solid.Faces[f].Loop.Length;
            }

            if (!Outward(layout, f, sides, normal, centre))
            {
                Note($"sweep {name}: face {f}'s normal {normal} does not point out of the solid");
            }
        }

        // The UVs, corner by corner.
        var mesh = await CallJsonAsync(driver, "get_mesh", new { });
        var mapped = 0;
        foreach (var entry in mesh.GetProperty("uvs").EnumerateArray())
        {
            var f = entry.GetProperty("face").GetInt32();
            var uv = entry.GetProperty("uv").EnumerateArray().Select(p => new Vector2(p[0].GetSingle(), p[1].GetSingle())).ToArray();
            mapped++;
            for (var c = 0; c < solid.Faces[f].Loop.Length; c++)
            {
                var want = CornerUv(layout, solid, f, sides, solid.Vertices[solid.Faces[f].Loop[c]], solid.Faces[f].Loop[c]);
                if (Vector2.Distance(uv[c], want) > 1e-4f)
                {
                    Note($"sweep {name}: face {f} corner {c} has uv {uv[c]}, expected {want}");
                }
            }
        }

        Equal($"sweep {name}: faces with UVs", solid.Faces.Length, mapped);

        // check: silent on the closed frame; on the capped handle the caps share the metre range, so UV overlap and nothing else.
        var checkedMesh = await CallJsonAsync(driver, "check", new { });
        var warnings = checkedMesh.GetProperty("warnings").EnumerateArray().Select(w => w.ToString()).ToArray();
        if (checkedMesh.GetProperty("problems").GetArrayLength() > 0 || warnings.Any(w => !w.Contains("overlap")) || (layout.Closed && warnings.Length > 0))
        {
            Note($"sweep {name}: check should say {(layout.Closed ? "nothing" : "only UV overlap")}, got [{string.Join("; ", warnings)}] and {checkedMesh.GetProperty("problems")}");
        }

        foreach (var (view, direction) in new[] { ("front", ShapesPlan.Front), ("back-left", ShapesPlan.BackLeft), ("top", ShapesPlan.Top) })
        {
            var frame = await driver.CaptureAsync($"sweep-{name}-{view}", new { direction = Arr(direction) });
            Shaded(frame, direction, solid, [], false, $"the {name} from the {view}", probes);
        }

        var wireDirection = layout.Closed ? ShapesPlan.Top : ShapesPlan.Front;
        var wire = await driver.CaptureAsync($"sweep-{name}-wireframe", new { direction = Arr(wireDirection), mode = "wireframe" });
        Wireframe(wire, wireDirection, solid, [], false, $"the {name} in the wireframe", probes);

        foreach (var (view, direction, faces) in checkers)
        {
            var frame = await driver.CaptureAsync($"sweep-{name}-checker-{view}", new { direction = Arr(direction), mode = "checker" });
            CaptionHas(frame, "checker");
            var camera = ShapesPlan.CameraOf(solid, ShapesPlan.Expected(direction), Size);
            foreach (var (segment, edge) in faces)
            {
                Checker(frame, camera, solid, layout, segment * k + edge, sides);
            }
        }
    }

    private static bool Outward(Layout layout, int f, int sides, Vector3 normal, Vector3 centre)
    {
        if (f >= sides) // an open path's caps face back along the path at the start and on along it at the end
        {
            var t = f == sides ? -layout.Tangent(0) : layout.Tangent(layout.Segments - 1);
            return Vector3.Dot(normal, t) > 0.99f;
        }

        var i = f / layout.K;
        if (layout.Closed)
        {
            // The L-section ring: just out of the face is outside the solid and just in is inside it.
            return !InFrame(centre + normal * 1e-3f) && InFrame(centre - normal * 1e-3f);
        }

        var tangent = layout.Tangent(i);
        var away = centre - layout.Path[i] - tangent * Vector3.Dot(centre - layout.Path[i], tangent);
        return Vector3.Dot(normal, Vector3.Normalize(away)) > 0.99f;
    }

    /// <summary>Whether a point is in the picture frame: out from the rectangle by q (the mitre is the Chebyshev distance), in the L of the outline.</summary>
    private static bool InFrame(Vector3 p)
    {
        var q = MathF.Max(MathF.Max(-p.X, p.X - Width), MathF.Max(-p.Z, p.Z - Depth));
        return q >= 0 && p.Y >= 0 && (q <= 0.04f && p.Y <= 0.02f || q >= 0.04f && q <= 0.06f && p.Y <= 0.06f);
    }

    /// <summary>
    /// The metre UV of point <paramref name="p"/> on face f. A side's v is the distance along the centreline; its u is the distance round the outline, run
    /// the way that is not mirrored (increasing along normal x tangent, so the UV area runs against the winding): from the outline's first point, or from
    /// the perimeter back down when that way is against the outline's order. A cap's are the outline's own metres seen from outside: u along the side vector,
    /// v = -(p . (normal x side)) from its path point.
    /// </summary>
    private static Vector2 CornerUv(Layout layout, Solid solid, int f, int sides, Vector3 p, int vertex)
    {
        var normal = solid.Normal(f);
        if (f >= sides)
        {
            var end = f == sides ? 0 : layout.Path.Length - 1;
            var side = layout.Side(f == sides ? 0 : layout.Segments - 1);
            var local = p - layout.Path[end];
            return new(Vector3.Dot(local, side), -Vector3.Dot(local, Vector3.Cross(normal, side)));
        }

        var (i, j) = (f / layout.K, f % layout.K);
        var t = layout.Tangent(i);
        var e2 = Vector3.Cross(normal, t);
        var anchor = solid.Vertices[i * layout.K + j];
        var forward = Vector3.Dot(solid.Vertices[i * layout.K + (j + 1) % layout.K] - anchor, e2) > 0;
        var uRef = forward ? layout.Cum(j) : layout.Perimeter - layout.Cum(j);
        // A corner's own v is its ring's (a closed path's first ring, at the end of the last segment, is the full length); elsewhere (a sampled point) it is the metres along the segment.
        var ring = vertex / layout.K;
        var v = vertex >= 0 ? layout.Centre(layout.Closed && ring == 0 && i == layout.Segments - 1 ? layout.Path.Length : ring) : layout.Centre(i) + Vector3.Dot(p - layout.Path[i], t);
        return new(uRef + Vector3.Dot(p - anchor, e2), v);
    }

    /// <summary>
    /// For the sampled faces: along the middle of the face the pixel at the centre of each checker cell (an eighth of a metre in these UVs) of v, where the ray test
    /// surely shows the face, has the hue of the cell the UV there names.
    /// </summary>
    private static void Checker(ScenarioFrame frame, Camera camera, Solid solid, Layout layout, int f, int sides)
    {
        var loop = solid.Faces[f].Loop;
        var centre = loop.Aggregate(Vector3.Zero, (sum, v) => sum + solid.Vertices[v] / loop.Length);
        var i = f / layout.K;
        var t = layout.Tangent(i);
        var length = Vector3.Distance(layout.Path[i], layout.Path[(i + 1) % layout.Path.Length]);
        var v0 = layout.Centre(i) + Vector3.Dot(centre - layout.Path[i], t);
        var samples = 0;
        for (var k = -3; k <= 3; k++)
        {
            var delta = (MathF.Floor(v0 * 8) + k + 0.5f) / 8 - v0;
            if (MathF.Abs(delta) > MathF.Min(0.3f * length, 0.3f))
            {
                continue;
            }

            var p = centre + t * delta;
            var (x, y) = camera.Pixel(p);
            if (y < 32 || solid.Seen(camera, frame.Width, x, y) != f)
            {
                continue;
            }

            samples++;
            var uv = CornerUv(layout, solid, f, sides, p, -1);
            var (column, row) = ((int)MathF.Floor(uv.X * 8) & 7, (int)MathF.Floor(uv.Y * 8) & 7);
            var px = frame.Pixel(x, y);
            var (ok, expected, nearest) = CheckerColours.Judge(px.R, px.G, px.B, true, column, row);
            if (!ok)
            {
                Note($"{frame.Name}: face {f} at {p} (pixel {x}, {y}) should show {expected}, shows column {nearest}");
            }
        }

        if (samples < 3)
        {
            Note($"{frame.Name}: only {samples} checker samples on face {f}");
        }
    }
}
