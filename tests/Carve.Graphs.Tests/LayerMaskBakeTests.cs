using Carve.Core;
using Carve.Core.Baking;
using Carve.Core.Tests;
using Xunit;

namespace Carve.Graphs.Tests;

/// <summary>
/// T-266: a layer's mask evaluated on the layered crate (samples/crate-layered.carve, T-265's sample) by
/// <see cref="LayerMaskBake"/>, each term worked by hand, the refusals and the key.
/// </summary>
[Trait("Tier", "unit")]
public class LayerMaskBakeTests(ITestOutputHelper output)
{
    internal const string Wood = "crate-wood";

    internal static Model Crate() =>
        CarveFile.Read(File.ReadAllText(Path.Combine(MeshNodesTests.Root(), "samples", "crate-layered.carve")), Path.Combine(MeshNodesTests.Root(), "samples")).Model!;

    internal static MaterialLayer Layer(Model model, string name) => model.FindMaterial(Wood)!.Layers[model.FindMaterial(Wood)!.Layers.IndexOf(name)];

    private static MaterialLayer With(LayerMask mask, string name = "paint") => new(name, mask);

    private static BakeImage Image(Model model, MaterialLayer layer, int size) => LayerMaskBake.Image(model, "crate", Wood, layer, size);

    private static MaterialGraph Breakup(string output) =>
        new(Path.Combine(MeshNodesTests.Root(), "samples", "graphs", "breakup.texgraph"), output, 1024);

    private static bool Side(PolygonMesh m, int f) => MathF.Abs(m.FaceNormal(f).Y) < 0.5f;

    // How far along its side a texel is from the crate's middle (|x| on a face looking along z, |z| on one looking along x): the 5 cm corner posts'
    // inner walls stand at 0.25, so a texel under 0.25 is on a plank, and one under 0.15 is 10 cm or more from a post wall, where the air is open.
    private static float Along(PolygonMesh m, int face, System.Numerics.Vector3 p) => MathF.Abs(m.FaceNormal(face).Z) > 0.5f ? MathF.Abs(p.X) : MathF.Abs(p.Z);

    [Fact]
    public void The_faces_term_is_exactly_1_on_the_masked_planks_texels_and_0_elsewhere()
    {
        var model = Crate();
        var mesh = model.Meshes[0].Mesh;
        var paint = mesh.Style!.FacesOfMask(Wood, "paint")!.ToHashSet();
        Assert.Equal(8, paint.Count);
        var layout = BakeLayout.Create(mesh, 256).Layout!;
        var image = Image(model, With(new LayerMask(Faces: true)), 256);
        int on = 0, off = 0;
        foreach (var t in layout.Texels())
        {
            var expected = paint.Contains(t.Face) ? 1f : 0f;
            Assert.Equal(expected, image[t.X, t.Y]);
            if (expected == 1f) on++; else off++;
        }
        output.WriteLine($"faces term at 256: {on} texels 1, {off} texels 0");
        Assert.True(on > 1000 && off > on);
    }

    [Fact]
    public void An_inverted_occlusion_term_is_0_on_the_lid_and_mid_plank_and_above_half_within_1cm_of_a_band()
    {
        const int size = 512; // metre-true UVs of the crate give about 120 texels a metre at 256, too few of them within 1 cm of a band for the count below
        var model = Crate();
        var mesh = model.Meshes[0].Mesh;
        var map = MaskMap.Occlusion(32, 0.1f, 0.75f, 0.98f, invert: true);
        var image = Image(model, With(new LayerMask(Map: map), "dirt"), size);
        var occlusion = new MeshBakeSource(model, "crate").Occlusion(size, 32, 0.1f);
        var layout = BakeLayout.Create(mesh, size).Layout!;
        float lidMax = 0, midMax = 0, nearMin = 1, rawNear = 1, rawMid = 0;
        int lid = 0, mid = 0, near = 0;
        foreach (var t in layout.Texels())
        {
            var v = image[t.X, t.Y];
            var y = t.Position.Y;
            if (t.FaceNormal.Y > 0.9f && y > 0.59f) { lid++; lidMax = Math.Max(lidMax, v); }
            // the middle row's planks, between the bands (0.08 to 0.52 up)
            if (!Side(mesh, t.Face) || mesh.FaceCentre(t.Face).Y is <= 0.1f or >= 0.5f) continue;
            if (y is > 0.25f and < 0.35f && Along(mesh, t.Face, t.Position) < 0.15f) { mid++; midMax = Math.Max(midMax, v); rawMid = Math.Max(rawMid, occlusion[t.X, t.Y]); }
            if (Along(mesh, t.Face, t.Position) < 0.25f && (y < 0.09f || y > 0.51f)) { near++; nearMin = Math.Min(nearMin, v); rawNear = Math.Min(rawNear, occlusion[t.X, t.Y]); }
        }
        output.WriteLine($"at {size}: lid {lid} texels, mask at most {lidMax}; mid-plank {mid}, mask at most {midMax} (occlusion at most {rawMid}); within 1 cm of a band {near}, mask at least {nearMin} (occlusion at least {rawNear})");
        Assert.True(lid > 1000 && mid > 1000 && near > 500);
        Assert.Equal(0f, lidMax);
        Assert.Equal(0f, midMax);
        Assert.True(nearMin > 0.5f, $"the mask within 1 cm of a band falls to {nearMin}");
    }

    [Fact]
    public void The_mask_is_the_product_of_its_terms()
    {
        var model = Crate();
        var layout = BakeLayout.Create(model.Meshes[0].Mesh, 256).Layout!;
        var faces = Image(model, With(new LayerMask(Faces: true)), 256);
        var speckle = Image(model, With(new LayerMask(Breakup: Breakup("speckle"))), 256);
        var both = Image(model, Layer(model, "paint"), 256);
        foreach (var t in layout.Texels()) Assert.Equal(faces[t.X, t.Y] * speckle[t.X, t.Y], both[t.X, t.Y]);
        // the speckle chips the paint: some masked texels are 0 and most are 1
        var masked = layout.Texels().Where(t => faces[t.X, t.Y] == 1f).Select(t => both[t.X, t.Y]).ToList();
        var cover = masked.Count(v => v >= 0.5f) / (double)masked.Count;
        output.WriteLine($"paint mask at 256: {100 * cover:0.0}% of the masked planks' texels at 0.5 or more");
        Assert.InRange(cover, 0.75, 0.95);
    }

    [Fact]
    public void The_faces_term_is_carried_after_an_extrude()
    {
        var model = Crate();
        var mesh = model.Meshes[0].Mesh;
        var face = mesh.Style!.FacesOfMask(Wood, "paint")![0];
        var extruded = TestMeshes.Ok(MeshEdits.Extrude(mesh, [face], 0.02f));
        var walls = Enumerable.Range(mesh.Faces.Count, extruded.Faces.Count - mesh.Faces.Count).ToList();
        Assert.Equal(4, walls.Count);
        Assert.Superset(new HashSet<int>([.. walls, face]), extruded.Style!.FacesOfMask(Wood, "paint")!.ToHashSet());
        // unwrapped again so the walls have texels; the mask is then the 8 planks and the 4 walls
        var unwrapped = Unwrap.Run(extruded).Result!.Mesh;
        var masked = unwrapped.Style!.FacesOfMask(Wood, "paint")!.ToHashSet();
        Assert.Equal(12, masked.Count);
        // the walls stand across the plank, round it: their normals are square to its
        var plank = extruded.FaceNormal(face);
        walls = [.. masked.Where(f => MathF.Abs(System.Numerics.Vector3.Dot(unwrapped.FaceNormal(f), plank)) < 0.5f && System.Numerics.Vector3.Distance(unwrapped.FaceCentre(f), extruded.FaceCentre(face)) < 0.25f)];
        Assert.Equal(4, walls.Count);
        var edited = model.With("crate", unwrapped);
        var image = Image(edited, With(new LayerMask(Faces: true)), 256);
        var layout = BakeLayout.Create(unwrapped, 256).Layout!;
        var wallTexels = 0;
        foreach (var t in layout.Texels())
        {
            Assert.Equal(masked.Contains(t.Face) ? 1f : 0f, image[t.X, t.Y]);
            if (walls.Contains(t.Face)) wallTexels++;
        }
        Assert.True(wallTexels > 0, "the walls have texels");
    }

    [Fact]
    public void Every_refusal()
    {
        var model = Crate();
        var group = Assert.Throws<MeshMaskException>(() => Image(model, With(new LayerMask(Group: "lid")), 64));
        Assert.Contains("no group 'lid'", group.Message);
        var material = Assert.Throws<MeshMaskException>(() => Image(model, With(new LayerMask(Material: "steel")), 64));
        Assert.Contains("no material 'steel'", material.Message);
        var range = Assert.Throws<LayerMaskException>(() => Image(model, With(new LayerMask(Map: MaskMap.Occlusion(32, 0.1f, 0.9f, 0.5f))), 64));
        Assert.StartsWith("mask.map.range: ", range.Message);
        var none = Assert.Throws<LayerMaskException>(() => Image(model, With(new LayerMask()), 64));
        Assert.StartsWith("mask: ", none.Message);
        var unknown = Assert.Throws<GraphOutputException>(() => Image(model, With(new LayerMask(Breakup: Breakup("rust"))), 64));
        Assert.Equal("the graph has no output 'rust'; its outputs are grime, speckle", unknown.Message);
        var colour = new MaterialGraph(Path.Combine(MeshNodesTests.Root(), "samples", "graphs", "planks.texgraph"), "base_colour", 1024);
        Assert.Contains("colour output", Assert.Throws<GraphOutputException>(() => Image(model, With(new LayerMask(Breakup: colour)), 64)).Message);
        Assert.Throws<GraphMissingException>(() => Image(model, With(new LayerMask(Breakup: Breakup("speckle") with { Path = Path.Combine(MeshNodesTests.Root(), "samples", "graphs", "gone.texgraph") })), 64));
    }

    [Fact]
    public void Past_the_padding_a_selection_term_reads_0()
    {
        var model = Crate();
        var layout = BakeLayout.Create(model.Meshes[0].Mesh, 256).Layout!;
        // texels the padding does not reach: -1 left after padding an image of 1 on every covered texel
        var reach = layout.NewImage(1);
        reach.Values.Fill(-1f);
        foreach (var t in layout.Texels()) reach[t.X, t.Y] = 1f;
        reach = Bake.Pad(reach, layout, MeshBakeSource.Padding);
        var beyond = Enumerable.Range(0, 256 * 256).Where(i => reach.Values[i] < 0).ToList();
        Assert.NotEmpty(beyond);
        var faces = Image(model, With(new LayerMask(Faces: true)), 256);
        var lid = Image(model, With(new LayerMask(Material: Wood)), 256);
        // the person's rule (2026-12-19, RV-165): a layer stays off the UV gutter, so a selection reads 0 there, not mesh_mask's neutral 1
        Assert.All(beyond, i => Assert.Equal(0f, faces.Values[i]));
        Assert.All(beyond, i => Assert.Equal(0f, lid.Values[i]));
        // and the padding carries the islands' values out: every covered-or-padded texel of the faces term is 0 or 1
        Assert.All(Enumerable.Range(0, 256 * 256), i => Assert.True(faces.Values[i] is 0f or 1f));
    }

    [Fact]
    public void The_key_changes_with_each_of_its_fields()
    {
        var model = Crate();
        var dirt = Layer(model, "dirt");
        var files = GraphSlotBake.Read(dirt.Mask.Breakup!.Path);
        string Key(Model m, MaterialLayer layer, int size = 256, GraphSlotFiles? f = null) =>
            LayerMaskBake.Key(m, "crate", Wood, layer, size, layer.Mask.Breakup is null ? null : f ?? files);
        LayerMask Mask(MaskMap map) => dirt.Mask with { Map = map };
        var map = dirt.Mask.Map!;
        var key = Key(model, dirt);
        Assert.Equal(key, Key(model, dirt));
        var shifted = model.Meshes[0].Mesh.Vertices.ToArray();
        shifted[0] += new System.Numerics.Vector3(0.001f, 0, 0);
        var moved = model.With("crate", model.Meshes[0].Mesh.WithVertices(shifted));
        var paint = Layer(model, "paint");
        var fewer = model.With("crate", model.Meshes[0].Mesh.WithStyle(model.Meshes[0].Mesh.Style!.WithFaceMask(Wood, "paint", model.Meshes[0].Mesh.Style!.FacesOfMask(Wood, "paint")!.Skip(1))));
        var changed = new (string What, string Key)[]
        {
            ("the files' hash", Key(model, dirt, f: files with { Hash = "0" })),
            ("the size", Key(model, dirt, 512)),
            ("the breakup's output", Key(model, dirt with { Mask = dirt.Mask with { Breakup = dirt.Mask.Breakup! with { Output = "speckle" } } })),
            ("no breakup", Key(model, dirt with { Mask = dirt.Mask with { Breakup = null } })),
            ("lo", Key(model, dirt with { Mask = Mask(map with { Lo = 0.7f }) })),
            ("hi", Key(model, dirt with { Mask = Mask(map with { Hi = 0.99f }) })),
            ("invert", Key(model, dirt with { Mask = Mask(map with { Invert = false }) })),
            ("rays", Key(model, dirt with { Mask = Mask(map with { Rays = 64 }) })),
            ("reach", Key(model, dirt with { Mask = Mask(map with { Reach = 0.2f }) })),
            ("curvature", Key(model, dirt with { Mask = Mask(MaskMap.Curvature(0.1f, 0.75f, 0.98f, true)) })),
            ("no map", Key(model, dirt with { Mask = dirt.Mask with { Map = null } })),
            ("a group", Key(model, dirt with { Mask = dirt.Mask with { Group = "g" } })),
            ("a material", Key(model, dirt with { Mask = dirt.Mask with { Material = Wood } })),
            ("faces", Key(model, dirt with { Mask = dirt.Mask with { Faces = true } })),
            ("the mesh's surface", Key(moved, dirt)),
            ("a breakup's parameters", Key(model, dirt with { Mask = dirt.Mask with { Breakup = dirt.Mask.Breakup! with { Parameters = Labelled("A") } } })),
            ("a breakup's other parameters", Key(model, dirt with { Mask = dirt.Mask with { Breakup = dirt.Mask.Breakup! with { Parameters = Labelled("B") } } })),
        };
        var all = new HashSet<string> { key };
        foreach (var (what, k) in changed) Assert.True(all.Add(k), $"{what} leaves the key as it was or as another change's");
        // a faces term keys the layer's face ids on the mesh
        Assert.NotEqual(Key(model, paint), Key(fewer, paint));
        // a breakup alone that reads no mesh serves every surface
        var alone = paint with { Mask = new LayerMask(Breakup: paint.Mask.Breakup) };
        Assert.Equal(Key(model, alone, f: GraphSlotBake.Read(alone.Mask.Breakup!.Path)), Key(moved, alone, f: GraphSlotBake.Read(alone.Mask.Breakup!.Path)));
    }

    private static GraphSlotParameters Labelled(string text) => GraphSlotParameters.Of([new("label", GraphSlotValue.Of(text))]);
}
