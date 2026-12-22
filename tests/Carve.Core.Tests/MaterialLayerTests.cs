using System.Numerics;
using Xunit;
using static Carve.Core.Tests.TestMeshes;

namespace Carve.Core.Tests;

/// <summary>
/// T-265 (Opus): a material's layer stack, its face masks on the meshes, the Model edits T-267's tools call, Carve file
/// version 15 (the spec's "version 12": 12, 13 and 14 were taken first) and samples/crate-layered.carve.
/// Set CARVE_WRITE_LAYERED_SAMPLE=1 to rewrite the sample from what this builds.
/// </summary>
[Trait("Tier", "unit")]
public class MaterialLayerTests
{
    private static string Samples()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(dir.FullName, "samples"))) dir = dir.Parent!;
        return Path.Combine(dir.FullName, "samples");
    }

    private static MaterialGraph Graph(string file, string output) =>
        new(Path.Combine(Samples(), "graphs", file), output, 1024);

    // ---- The crate --------------------------------------------------------------------------------------------------

    /// <summary>An edge of <paramref name="m"/> along <paramref name="axis"/> (0 x, 1 y, 2 z), its lower end first, so a fraction runs from the low side.</summary>
    private static (int, int) EdgeAlong(PolygonMesh m, int axis)
    {
        foreach (var f in m.LiveFaces)
        {
            var loop = m.Faces[f].Loop;
            for (var k = 0; k < loop.Count; k++)
            {
                var (a, b) = (loop[k], loop[(k + 1) % loop.Count]);
                var d = m.Vertices[b] - m.Vertices[a];
                var along = axis switch { 0 => d.X, 1 => d.Y, _ => d.Z };
                if (MathF.Abs(along) > 0.5f && MathF.Abs(along) > d.Length() - 1e-5f) return along > 0 ? (a, b) : (b, a);
            }
        }
        throw new InvalidOperationException("no edge along the axis");
    }

    private static PolygonMesh Cut(PolygonMesh m, int axis, params double[] at) => Ok(LoopCut.Cut(m, EdgeAlong(m, axis), at).Edit);

    private static bool Side(PolygonMesh m, int f) => MathF.Abs(m.FaceNormal(f).Y) < 0.5f;

    /// <summary>
    /// M-30's crate: a 0.6 m box on the ground, four planks a side (loop cuts at a quarter, a half and three quarters; the
    /// cuts cross the lid too, so it is a 4 x 4 grid), a band 8 cm tall round the top and the bottom and a 5 cm post at each upright corner, extruded 3 cm proud together,
    /// and unwrapped. Every face wears crate-wood. The paint faces are the middle row's second and fourth planks of each side.
    /// </summary>
    internal static (PolygonMesh Mesh, int[] Paint) Crate()
    {
        var (box, errors) = Primitives.Build(Primitives.Box(new Vector3(0.6f, 0.6f, 0.6f), new Vector3(0, 0.3f, 0)));
        Assert.True(box is not null, string.Join("; ", errors));
        // The corner posts (the person's decision, T-269's frame review): a cut 5 cm from each upright corner, so a post is 5 cm wide
        // and the planks keep their 15 cm (the two outer ones are 10 cm).
        double[] at = [0.05 / 0.6, 0.25, 0.5, 0.75, 1 - 0.05 / 0.6];
        var m = Cut(box, 0, at);
        m = Cut(m, 2, at);
        m = Cut(m, 1, 0.08 / 0.6, 0.52 / 0.6);
        var top = m.LiveFaces.Where(f => Side(m, f) && m.FaceCentre(f).Y > 0.52f).ToArray();
        var bottom = m.LiveFaces.Where(f => Side(m, f) && m.FaceCentre(f).Y < 0.08f).ToArray();
        Assert.Equal((24, 24), (top.Length, bottom.Length));
        var row = m.LiveFaces.Where(f => Side(m, f) && m.FaceCentre(f).Y is > 0.1f and < 0.5f).ToArray();
        var posts = row.Where(f => MathF.Abs(m.FaceCentre(f).X) > 0.27f && MathF.Abs(m.FaceNormal(f).Z) > 0.5f
            || MathF.Abs(m.FaceCentre(f).Z) > 0.27f && MathF.Abs(m.FaceNormal(f).X) > 0.5f).ToArray();
        Assert.Equal(8, posts.Length);
        var planks = row.Except(posts).OrderBy(f => MathF.Atan2(m.FaceCentre(f).Z, m.FaceCentre(f).X)).ToArray();
        Assert.Equal(16, planks.Length);
        // one region with the bands, so the frame is extruded as one piece
        m = Ok(MeshEdits.Extrude(m, top.Concat(bottom).Concat(posts).Order().ToArray(), 0.03f));
        // Every sharp edge (the angle between its faces over 30 degrees) a seam, as the scenario does with select and mark_edges.
        var sharp = m.LiveFaces.SelectMany(f => m.Faces[f].Loop.Select((a, i) => (Edge: (Lo: Math.Min(a, m.Faces[f].Loop[(i + 1) % m.Faces[f].Loop.Count]), Hi: Math.Max(a, m.Faces[f].Loop[(i + 1) % m.Faces[f].Loop.Count])), Face: f)))
            .GroupBy(e => e.Edge).Where(g => g.Count() == 2 && Vector3.Dot(m.FaceNormal(g.First().Face), m.FaceNormal(g.Last().Face)) < MathF.Cos(30 * MathF.PI / 180))
            .Select(g => (A: g.Key.Lo, B: g.Key.Hi)).ToArray();
        m = m.WithUvs((m.Uvs ?? MeshUvs.None).WithSeams(sharp, true));
        // The faces on the outer shell get metre-true UVs by CrateUvs (the planks' grooves continue across the edges); the 3 cm step walls are unwrapped into the right-hand strip.
        Vector3[] Corners(int f) => m.Faces[f].Loop.Select(v => m.Vertices[v]).ToArray();
        var outer = m.LiveFaces.Where(f => CrateUvs(Corners(f)) is not null).ToArray();
        var (unwrapped, problems) = Unwrap.Run(m, m.LiveFaces.Except(outer).ToArray(), (0.875, 0, 1, 1), 0.0078125);
        Assert.True(unwrapped is not null, string.Join("; ", problems));
        m = unwrapped.Mesh;
        m = m.WithUvs(m.Uvs!.WithFaces(outer.Select(f => KeyValuePair.Create(f, (IReadOnlyList<Vector2>?)CrateUvs(Corners(f))))));
        var paint = planks.Where((_, i) => i % 2 == 1).Order().ToArray();
        return (m.WithStyle(FaceStyle.None.WithMaterial(m.LiveFaces, "crate-wood")), paint);
    }

    /// <summary>UV units per metre of the crate's layout: twenty grooves (the crate-planks graph's sixteen per unit, a 13.2 cm pitch) round the 2.64 m outer ring, so the four sides' phases close.</summary>
    private const float UvScale = 0.3125f / 0.66f;

    /// <summary>
    /// A face of the crate's outer shell (a plane 29 cm or more out from the crate's centre): its UVs, metre-true and grain upright, in the group of its normal. Each group's u offset
    /// is chosen so the planks' grooves (every 1/16 of u; every group's u offset is a multiple of that, so a groove sits at the middle of each face) continue round the four upright corners and across the lid's front and back edges; the sides sit in two rows
    /// of two and the lid and the underside below. Null for any other face, the 3 cm walls of the bands and posts.
    /// </summary>
    internal static Vector2[]? CrateUvs(Vector3[] c)
    {
        var mid = c.Aggregate(Vector3.Zero, (s, p) => s + p) / c.Length;
        var n = Vector3.Zero;
        for (var i = 0; i < c.Length; i++) n += Vector3.Cross(c[i], c[(i + 1) % c.Length]);
        n = Vector3.Normalize(n);
        if (Vector3.Dot(n, mid - new Vector3(0, 0.3f, 0)) <= 0.29f) return null;
        // the group by normal: u and v from the position, then the group's offset
        return c.Select(p =>
        {
            var (a, b, u0, v0) = MathF.Abs(n.Z) > 0.5f ? (n.Z > 0 ? (p.X, -p.Y, 0.1875f, 0.686f) : (-p.X, -p.Y, 0.1875f, 0.984f))
                : MathF.Abs(n.X) > 0.5f ? (n.X > 0 ? (-p.Z, -p.Y, 0.625f, 0.344f) : (p.Z, -p.Y, 0.625f, 0.644f))
                : n.Y > 0 ? (p.X, p.Z, 0.1875f, 0.18f) : (p.X, -p.Z, 0.6875f, 0.82f);
            return new Vector2(UvScale * a + u0, UvScale * b + v0);
        }).ToArray();
    }

    internal static Model CrateModel()
    {
        var (crate, paint) = Crate();
        var wood = new Material("crate-wood",
            BaseColourTexture: Graph("crate-planks.texgraph", "base_colour"), MetallicRoughnessTexture: Graph("crate-planks.texgraph", "roughness"),
            NormalTexture: Graph("crate-planks.texgraph", "normal"), OcclusionTexture: Graph("crate-planks.texgraph", "occlusion"));
        var model = Model.Empty.WithMaterial(wood).With("crate", crate);
        model = model.WithLayer("crate-wood", new MaterialLayer("paint",
            new LayerMask(Faces: true, Breakup: Graph("breakup.texgraph", "speckle")),
            BaseColour: LayerChannel.Flat("#2E5E3A"), Roughness: LayerChannel.Flat(0.6f)), null,
            new Dictionary<string, IReadOnlyList<int>> { ["crate"] = paint }, out var problem)!;
        Assert.Null(problem);
        model = model.WithLayer("crate-wood", new MaterialLayer("dirt",
            new LayerMask(Map: MaskMap.Occlusion(32, 0.1f, 0.75f, 0.98f, invert: true), Breakup: Graph("breakup.texgraph", "grime")),
            BaseColour: LayerChannel.Flat("#3B2A1C"), Roughness: LayerChannel.Flat(1f), Mode: BlendMode.Multiply), null, null, out problem)!;
        Assert.Null(problem);
        return model;
    }

    [Fact]
    public void The_crate_has_its_planks_bands_and_paint_and_every_face_its_own_texels()
    {
        var (crate, paint) = Crate();
        Assert.Equal(8, paint.Length);
        Assert.True(crate.Uvs is not null && crate.LiveFaces.All(f => crate.Uvs.Of(f) is not null));
        var layout = Baking.BakeLayout.Create(crate, 1024);
        Assert.True(layout.Error is null && layout.Unmapped.Count == 0, layout.Error);
    }

    [Fact]
    public void The_layered_crate_sample_equals_what_is_built()
    {
        var folder = Samples();
        var text = CarveFile.Write(CrateModel(), folder);
        var path = Path.Combine(folder, "crate-layered.carve");
        if (Environment.GetEnvironmentVariable("CARVE_WRITE_LAYERED_SAMPLE") == "1") File.WriteAllText(path, text);
        var read = CarveFile.Read(File.ReadAllText(path).ReplaceLineEndings("\n"), folder);
        Assert.True(read.Succeeded, string.Join("; ", read.Errors));
        Assert.Equal(CarveFile.LayersVersion, read.Version);
        Assert.Equal(text, CarveFile.Write(read.Model!, folder));
        var wood = read.Model!.FindMaterial("crate-wood")!;
        Assert.Equal(["paint", "dirt"], wood.Layers.Select(l => l.Name));
        Assert.Equal(8, read.Model.Find("crate")!.Style!.FacesOfMask("crate-wood", "paint")!.Count);
    }

    // ---- Types and equality ---------------------------------------------------------------------------------------

    [Fact]
    public void A_material_without_layers_is_equal_to_one_made_before_them()
    {
        var plain = new Material("m", Roughness: 0.5f);
        Assert.Equal(plain, new Material("m", Roughness: 0.5f) { Layers = LayerStack.Of([]) });
        var layer = new MaterialLayer("a", new LayerMask(Group: "g"), BaseColour: LayerChannel.Flat("#FF0000"));
        Assert.Equal(plain with { Layers = LayerStack.Of([layer]) }, plain with { Layers = LayerStack.Of([layer with { }]) });
        Assert.NotEqual(plain, plain with { Layers = LayerStack.Of([layer]) });
    }

    [Theory]
    [InlineData("mask", "a mask has at least one term")]
    [InlineData("mask.map.range", "0 <= lo < hi <= 1")]
    [InlineData("mask.map.occlusion.rays", "from 1 to 1024")]
    [InlineData("roughness", "from 0 to 1")]
    [InlineData("base_colour", "#RRGGBB")]
    [InlineData("opacity", "from 0 to 1")]
    public void A_bad_layer_names_its_field(string field, string words)
    {
        var good = new MaterialLayer("a", new LayerMask(Group: "g"));
        var bad = field switch
        {
            "mask" => good with { Mask = new LayerMask() },
            "mask.map.range" => good with { Mask = new LayerMask(Map: MaskMap.Curvature(0.01f, 0.9f, 0.5f)) },
            "mask.map.occlusion.rays" => good with { Mask = new LayerMask(Map: MaskMap.Occlusion(0, 0.1f, 0, 1)) },
            "roughness" => good with { Roughness = LayerChannel.Flat(2f) },
            "base_colour" => good with { BaseColour = LayerChannel.Flat(0.5f) },
            _ => good with { Opacity = -1 },
        };
        var problems = Material.Problems(new Material("m") { Layers = LayerStack.Of([good with { Name = "b" }, bad]) });
        Assert.Contains(problems, p => p.Field == $"layers[1].{field}" && p.Problem.Contains(words, StringComparison.Ordinal));
    }

    // ---- The Model edits ------------------------------------------------------------------------------------------

    private static Model Cube(out Material m)
    {
        m = new Material("m");
        return Model.Empty.WithMaterial(m).With("box", TestMeshes.Cube().WithStyle(FaceStyle.None.WithMaterial([0, 1, 2, 3, 4, 5], "m")));
    }

    private static MaterialLayer Faces(string name) => new(name, new LayerMask(Faces: true), BaseColour: LayerChannel.Flat("#00FF00"));

    private static MaterialLayer Grouped(string name) => new(name, new LayerMask(Group: "g"), Metallic: LayerChannel.Flat(1f));

    private static Dictionary<string, IReadOnlyList<int>> On(params int[] faces) => new() { ["box"] = faces };

    [Fact]
    public void Layers_are_added_at_an_index_replaced_in_place_moved_and_deleted()
    {
        var model = Cube(out _);
        model = model.WithLayer("m", Grouped("a"), null, null, out _)!;
        model = model.WithLayer("m", Grouped("b"), null, null, out _)!;
        model = model.WithLayer("m", Grouped("c"), 0, null, out _)!;
        string Names() => string.Join(",", model.FindMaterial("m")!.Layers.Select(l => l.Name));
        Assert.Equal("c,a,b", Names());
        model = model.WithLayer("m", Grouped("a") with { Opacity = 0.5f }, null, null, out _)!;
        Assert.Equal("c,a,b", Names());
        Assert.Equal(0.5f, model.FindMaterial("m")!.Layers[1].Opacity);
        model = model.WithLayer("m", Grouped("a"), 2, null, out _)!;
        Assert.Equal("c,b,a", Names());
        model = model.WithLayerMoved("m", "c", 2, out _)!;
        Assert.Equal("b,a,c", Names());
        model = model.WithoutLayer("m", "a", out _)!;
        Assert.Equal("b,c", Names());
    }

    [Theory]
    [InlineData("material", "material: no material named 'x'")]
    [InlineData("index", "index: 5 is outside 0 to 0")]
    [InlineData("mesh", "mask.faces: no mesh named 'nope'")]
    [InlineData("face", "mask.faces.box:")]
    [InlineData("noterm", "mask.faces: face ids are given, and the mask has no faces term")]
    [InlineData("move", "name: 'm' has no layers")]
    [InlineData("delete", "name: 'm' has no layers")]
    public void A_refused_edit_says_why_and_changes_nothing(string what, string words)
    {
        var model = Cube(out _);
        string? problem;
        var next = what switch
        {
            "material" => model.WithLayer("x", Faces("a"), null, null, out problem),
            "index" => model.WithLayer("m", Faces("a"), 5, null, out problem),
            "mesh" => model.WithLayer("m", Faces("a"), null, new Dictionary<string, IReadOnlyList<int>> { ["nope"] = [0] }, out problem),
            "face" => model.WithLayer("m", Faces("a"), null, On(99), out problem),
            "noterm" => model.WithLayer("m", Grouped("a"), null, On(1), out problem),
            "move" => model.WithLayerMoved("m", "a", 0, out problem),
            _ => model.WithoutLayer("m", "a", out problem),
        };
        Assert.Null(next);
        Assert.StartsWith(words, problem);
    }

    [Fact]
    public void A_face_mask_goes_when_its_layer_is_replaced_without_one_or_deleted_and_stays_when_faces_are_not_given()
    {
        var model = Cube(out _).WithLayer("m", Faces("p"), null, On(4, 1), out _)!;
        IReadOnlyList<int>? Mask(Model x) => x.Find("box")!.Style!.FacesOfMask("m", "p");
        Assert.Equal([1, 4], Mask(model));
        var recoloured = model.WithLayer("m", Faces("p") with { Opacity = 0.5f }, null, null, out _)!;
        Assert.Equal([1, 4], Mask(recoloured));
        Assert.Null(Mask(model.WithLayer("m", Grouped("p"), null, null, out _)!));
        Assert.Null(Mask(model.WithoutLayer("m", "p", out _)!));
        Assert.Equal([2], Mask(model.WithLayer("m", Faces("p"), null, On(2), out _)!));
    }

    // ---- Face masks follow the faces ------------------------------------------------------------------------------

    [Fact]
    public void A_face_mask_is_carried_through_extrude_delete_and_subdivide_and_dropped_by_define_mesh()
    {
        var model = Cube(out _).WithLayer("m", Faces("p"), null, On(3), out _)!;
        var mesh = model.Find("box")!;
        var extruded = MeshEdits.Extrude(mesh, [3], 0.2f);
        var walls = extruded.NewFaces;
        var after = Ok(extruded).Style!.FacesOfMask("m", "p")!;
        Assert.Equal([3, .. walls.Order()], after);

        var deleted = Ok(MeshDelete.Delete(mesh, null, [3])).Style?.FacesOfMask("m", "p");
        Assert.Null(deleted);
        var kept = Cube(out _).WithLayer("m", Faces("p"), null, On(3, 4), out _)!.Find("box")!;
        Assert.Equal([4], Ok(MeshDelete.Delete(kept, null, [3])).Style!.FacesOfMask("m", "p"));

        var subdivided = Ok(MeshEdits.Subdivide(mesh, 1));
        var masked = subdivided.Style!.FacesOfMask("m", "p")!;
        Assert.Equal(4, masked.Count);
        // The four faces made from face 3, the ones facing its way (Catmull-Clark rounds the cube, so not exactly).
        Assert.All(masked, f => Assert.True(Vector3.Dot(subdivided.FaceNormal(f), mesh.FaceNormal(3)) > 0.8f));
        Assert.Equal(4, subdivided.LiveFaces.Count(f => Vector3.Dot(subdivided.FaceNormal(f), mesh.FaceNormal(3)) > 0.8f));

        var redefined = model.With("box", TestMeshes.Cube().WithStyle(FaceStyle.None.WithMaterial([0, 1, 2, 3, 4, 5], "m")));
        Assert.Null(redefined.Find("box")!.Style!.FacesOfMask("m", "p"));
    }

    // ---- The file -------------------------------------------------------------------------------------------------

    private static string Folder => Samples();

    private static Model Layered()
    {
        var model = Cube(out _).WithLayer("m", Faces("paint") with { Roughness = LayerChannel.Of(Graph("grime.texgraph", "roughness")), Opacity = 0.75f }, null, On(1, 2), out _)!;
        model = model.WithLayer("m", new MaterialLayer("edges", new LayerMask(Material: "m", Map: MaskMap.Curvature(0.01f, 0.6f, 0.95f)),
            Emissive: LayerChannel.Flat("#101010"), Occlusion: LayerChannel.Flat(0.5f), Normal: Graph("crate-planks.texgraph", "normal"), Mode: BlendMode.Difference), null, null, out _)!;
        return model.WithLayer("m", new MaterialLayer("dirt", new LayerMask(Group: "g", Map: MaskMap.Occlusion(16, 0.05f, 0.5f, 1f, invert: true),
            Breakup: Graph("grime.texgraph", "base_colour")), Metallic: LayerChannel.Flat(0f), Mode: BlendMode.Max), null, null, out _)!;
    }

    [Fact]
    public void A_layered_model_round_trips_by_content_and_bytes_as_version_14()
    {
        var model = Layered();
        var text = CarveFile.Write(model, Folder);
        var read = CarveFile.Read(text, Folder);
        Assert.True(read.Succeeded, string.Join("; ", read.Errors));
        Assert.Equal(CarveFile.LayersVersion, read.Version);
        Assert.Equal(model.Materials, read.Model!.Materials);
        Assert.Equal([1, 2], read.Model.Find("box")!.Style!.FacesOfMask("m", "paint"));
        Assert.Equal(text, CarveFile.Write(read.Model, Folder));
        Assert.Contains("""{"name": "paint", "base_colour": "#00FF00", "roughness": {"graph": "graphs/grime.texgraph", "output": "roughness", "size": 1024}, "mode": "mix", "opacity": 0.75, "mask": {"faces": true}}""", text);
        Assert.Contains("""{"material": "m", "layer": "paint", "faces": [1, 2]}""", text);
        Assert.Contains("""{"group": "g", "map": {"occlusion": {"rays": 16, "reach": 0.05}, "range": [0.5, 1], "invert": true}, "breakup": {"graph": "graphs/grime.texgraph", "output": "base_colour", "size": 1024}}""", text);
    }

    private static IReadOnlyList<int>? LevelMask(Model model) => model.FindPart("box")!.Levels[0].Mesh.Style?.FacesOfMask("m", "paint");

    private static Model Reopened(Model model)
    {
        var text = CarveFile.Write(model);
        var read = CarveFile.Read(text);
        Assert.True(read.Succeeded, string.Join("; ", read.Errors));
        Assert.Equal(text, CarveFile.Write(read.Model!));
        return read.Model!;
    }

    [Fact]
    public void A_kept_levels_face_mask_round_trips_through_the_file()
    {
        var model = Cube(out _).WithLayer("m", Faces("paint"), null, On(1), out _)!.WithLevel("box", 0);
        Assert.Equal([1], LevelMask(model));
        var read = Reopened(model);
        Assert.Equal(CarveFile.LayersVersion, CarveFile.Read(CarveFile.Write(model)).Version);
        Assert.Equal([1], LevelMask(read));
        Assert.Equal([1], read.Find("box")!.Style!.FacesOfMask("m", "paint"));
    }

    [Fact]
    public void A_layered_model_with_a_relationship_is_version_15_and_keeps_both()
    {
        var related = Cube(out _).WithRelationship(Relationship.Declared("floor", RelationshipKind.RestsOn, "box", null, null, null, null, null, null));
        Assert.Equal(CarveFile.RelationshipsVersion, CarveFile.Read(CarveFile.Write(related)).Version);
        var model = related.WithLayer("m", Faces("paint"), null, On(1), out _)!;
        var read = Reopened(model);
        Assert.Equal(CarveFile.LayersVersion, CarveFile.Read(CarveFile.Write(model)).Version);
        Assert.Equal(related.Relationships, read.Relationships);
        Assert.Equal([1], read.Find("box")!.Style!.FacesOfMask("m", "paint"));
    }

    [Fact]
    public void A_kept_levels_face_mask_goes_with_its_layer_so_a_reused_name_does_not_bring_it_back()
    {
        // RV-165: define_layer paint faces [1], keep_level 0, delete_layer paint, define_layer paint faces [4].
        var kept = Cube(out _).WithLayer("m", Faces("paint"), null, On(1), out _)!.WithLevel("box", 0);
        var deleted = kept.WithoutLayer("m", "paint", out _)!;
        Assert.Null(LevelMask(deleted));
        var again = deleted.WithLayer("m", Faces("paint"), null, On(4), out _)!;
        Assert.Equal([4], again.Find("box")!.Style!.FacesOfMask("m", "paint"));
        Assert.Null(LevelMask(again));
        var reopened = Reopened(again);
        Assert.Null(LevelMask(reopened));
        Assert.Equal([4], reopened.Find("box")!.Style!.FacesOfMask("m", "paint"));
        // the same calls with a save and reopen after the delete give the same model
        Assert.Equal(CarveFile.Write(again), CarveFile.Write(Reopened(deleted).WithLayer("m", Faces("paint"), null, On(4), out _)!));

        // replacing the layer with a group mask, or the material without it, drops the level's mask too
        Assert.Null(LevelMask(kept.WithLayer("m", Grouped("paint"), null, null, out _)!));
        Assert.Null(LevelMask(kept.WithMaterial(new Material("m"))));
        // faces not given keeps the masks the layer had, the level's too
        Assert.Equal([1], LevelMask(kept.WithLayer("m", Faces("paint") with { Opacity = 0.5f }, null, null, out _)!));
    }

    [Fact]
    public void A_model_whose_layers_are_gone_is_written_byte_for_byte_as_before()
    {
        var (model, _) = (Cube(out _), 0);
        var before = CarveFile.Write(model);
        var layered = model.WithLayer("m", Faces("p"), null, On(1), out _)!;
        Assert.Equal(before, CarveFile.Write(layered.WithoutLayer("m", "p", out _)!));
        Assert.DoesNotContain("\"carve\": 15", before);
        // A face mask left behind on a mesh (a material defined again without its layers) is not written.
        var redefined = layered.WithMaterial(new Material("m"));
        Assert.Equal(before, CarveFile.Write(redefined));
    }

    [Fact]
    public void Every_committed_sample_but_the_layered_crate_the_lodded_rover_and_the_labels_is_below_version_15()
    {
        foreach (var path in Directory.GetFiles(Folder, "*.carve"))
        {
            var read = CarveFile.Read(File.ReadAllText(path), Folder);
            Assert.True(read.Succeeded, path);
            var name = Path.GetFileName(path);
            if (name == "crate-layered.carve") Assert.Equal(CarveFile.LayersVersion, read.Version);
            else if (name == "rover-lods.carve") Assert.Equal(CarveFile.LodsVersion, read.Version);
            else if (name == "labels.carve") Assert.Equal(CarveFile.SlotParametersVersion, read.Version);
            else Assert.True(read.Version < CarveFile.LayersVersion, $"{name} is version {read.Version}");
        }
    }

    public static TheoryData<string, string, string> Refusals() => new()
    {
        { "\"range\": [0.5, 1]", "\"range\": [0.9, 0.2]", "materials[0].layers[2].mask.map.range" },
        { "\"range\": [0.5, 1]", "\"range\": [0.5]", "materials[0].layers[2].mask.map.range" },
        { "\"mode\": \"max\"", "\"mode\": \"overlay\"", "materials[0].layers[2].mode" },
        { "\"opacity\": 0.75", "\"opacity\": 2", "materials[0].layers[0].opacity" },
        { "\"mask\": {\"faces\": true}", "\"mask\": {}", "materials[0].layers[0].mask" },
        { "\"mask\": {\"faces\": true}", "\"mask\": {\"faces\": [1]}", "materials[0].layers[0].mask.faces" },
        { "\"mask\": {\"faces\": true}", "\"mask\": {\"faces\": true, \"group\": \"g\"}", "materials[0].layers[0].mask" },
        { "{\"occlusion\": {\"rays\": 16, \"reach\": 0.05}", "{\"occlusion\": {\"rays\": 16}", "materials[0].layers[2].mask.map.occlusion.reach" },
        { "{\"occlusion\": {\"rays\": 16, \"reach\": 0.05}", "{\"occlusion\": {\"rays\": 16, \"reach\": 0.05}, \"curvature\": {\"width\": 1}", "materials[0].layers[2].mask.map" },
        { "\"name\": \"edges\"", "\"name\": \"paint\"", "materials[0].layers[1].name" },
        { "\"name\": \"edges\"", "\"name\": \"edges\", \"colour\": 1", "materials[0].layers[1].colour" },
        { "\"emissive\": \"#101010\"", "\"emissive\": 3", "materials[0].layers[1].emissive" },
        { "\"normal\": {\"graph\"", "\"normal\": \"x\", \"n\": {\"graph\"", "materials[0].layers[1].normal" },
        { "\"layer\": \"paint\"", "\"layer\": \"edges\"", "meshes[0].face_masks[0].layer" },
        { "\"layer\": \"paint\"", "\"layer\": \"nope\"", "meshes[0].face_masks[0].layer" },
        { "\"faces\": [1, 2]}", "\"faces\": [1, 99]}", "meshes[0].face_masks[0].faces[1]" },
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public void Reading_refuses_a_bad_layer_and_names_where_it_is(string find, string replace, string at)
    {
        var text = CarveFile.Write(Layered(), Folder);
        Assert.Contains(find, text);
        var read = CarveFile.Read(text.Replace(find, replace, StringComparison.Ordinal), Folder);
        Assert.False(read.Succeeded);
        Assert.Contains(read.Errors, e => e.Element == at);
    }

    [Fact]
    public void A_version_14_file_does_not_take_layers()
    {
        var text = CarveFile.Write(Layered(), Folder).Replace("\"carve\": 15", "\"carve\": 14", StringComparison.Ordinal);
        var read = CarveFile.Read(text, Folder);
        Assert.False(read.Succeeded);
        Assert.Contains(read.Errors, e => e.Element == "materials[0].layers");
        Assert.Contains(read.Errors, e => e.Element == "meshes[0].face_masks");
    }
}
