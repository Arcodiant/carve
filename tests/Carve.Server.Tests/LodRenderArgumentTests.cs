extern alias carve;
using System.Numerics;
using Carve.Core;
using Carve.Rover;
using Silhouettes = carve::Carve.Server.Silhouettes;
using RenderTool = carve::Carve.Server.RenderTool;
using static Carve.Server.Tests.CarveProcess;

namespace Carve.Server.Tests;

/// <summary>
/// T-329: render's <c>lod</c> and <c>compare</c> with no device: what is refused, by argument, the silhouette count worked by
/// hand on small masks, the captions' words, and the frame thread putting an LOD in and taking it out again.
/// </summary>
[Trait("Tier", "unit")]
public class LodRenderArgumentTests
{
    /// <summary>
    /// Two boxes seen from +z. Their numbers are pixels of a 512 frame, orthographic, a hundredth of a metre each: the frame is
    /// 0.84 of 256 pixels from its centre to the bounds' edge, 215.04. Main, near black, is 200 x 160 px (its kept level 0 is
    /// 200 x 240, wider than live) and Side is 115 x 100. LOD 1 drops Side; LOD 2 also takes Main to level 0.
    /// </summary>
    internal static Model TwoBoxes()
    {
        static PolygonMesh Box(float x0, float x1, float halfHeight) => RoverSpec.Mesh(RoverSpec.Box(new Vector3(x0, -halfHeight, -50) / 100, new Vector3(x1, halfHeight, 50) / 100));
        var live = Box(-215.04f, -15, 80);
        return Model.Empty
            .With("Main", Box(-215.04f, -15, 120)).WithLevel("Main", 0)
            .With("Main", live.WithStyle(FaceStyle.None.WithColour(live.LiveFaces, "#000000")))
            .With("Side", Box(100, 215.04f, 50))
            .WithLod(new Lod(1) { Budget = 700, Cuts = [new LodCut { Part = "Side", Drop = true }] })
            .WithLod(new Lod(2) { Cuts = [new LodCut { Part = "Side", Drop = true }, new LodCut { Part = "Main", Level = 0 }] });
    }

    [Theory]
    [InlineData("""{"lod":-1}""", "lod: -1 is not an LOD; 0 is the live model")]
    [InlineData("""{"lod":3}""", "lod: there is no LOD 3; the model's LODs are 0 to 2")]
    [InlineData("""{"lod":1,"level":0}""", "lod: not with level;")]
    [InlineData("""{"lod":1,"pose":{}}""", "lod: not with pose;")]
    [InlineData("""{"lod":1,"clip":"walk","time":0}""", "lod: not with clip;")]
    [InlineData("""{"lod":1,"targets":{"Bulk":1}}""", "lod: not with targets;")]
    [InlineData("""{"lod":1,"weights":"Hip"}""", "lod: not with weights;")]
    [InlineData("""{"lod":1,"mode":"uvs","mesh":"Main"}""", "lod: not with mode 'uvs'")]
    [InlineData("""{"compare":true}""", "compare: needs lod")]
    [InlineData("""{"compare":true,"lod":0}""", "compare: lod 0 is the live model")]
    [InlineData("""{"compare":true,"lod":1,"views":["+x","-x"]}""", "compare: not with views;")]
    [InlineData("""{"compare":true,"lod":1,"labels":"faces"}""", "compare: not with labels;")]
    [InlineData("""{"compare":true,"lod":1,"highlight":{"faces":[0]}}""", "compare: not with highlight;")]
    [InlineData("""{"compare":true,"lod":1,"mode":"wireframe"}""", "compare: not with mode 'wireframe';")]
    [InlineData("""{"compare":true,"lod":1,"layer":{"material":"a","name":"b"}}""", "compare: not with layer;")]
    [InlineData("""{"compare":true,"lod":1,"mode":"uvs","mesh":"Main"}""", "compare: not with mode 'uvs'")]
    public async Task What_an_lod_or_a_comparison_cannot_take_is_refused_naming_it(string arguments, string expected)
    {
        await using var carve = new ToolHarness();
        await carve.InitializeAsync();
        Assert.NotNull(carve.Store.OpenModel(TwoBoxes(), "open"));
        var result = await carve.CallToolAsync("render", arguments);
        Assert.True(IsError(result), TextOf(result));
        Assert.Contains(expected, TextOf(result));
    }

    [Fact]
    public async Task A_model_with_no_lods_says_so_and_compare_false_or_the_defaults_are_no_refusal()
    {
        await using var carve = new ToolHarness();
        await carve.InitializeAsync();
        carve.Store.OpenModel(RoverSpec.Build(), "open");
        Assert.Contains("lod: there is no LOD 1; the model has none but LOD 0, the live model", TextOf(await carve.CallToolAsync("render", """{"lod":1}""")));
        carve.Store.OpenModel(TwoBoxes(), "open");
        foreach (var fine in new[] { """{"lod":0}""", """{"compare":false}""", """{"lod":1,"compare":true,"mode":"shaded","labels":"none"}""", """{"lod":1,"views":["+x","-x"]}""" })
            Assert.Contains(ToolHarness.NoEngine, TextOf(await carve.CallToolAsync("render", fine)));
    }

    /// <summary>A mask of one row, W covered, . background, e one sample of four covered, as the resolved target shows it.</summary>
    private static byte[] Mask(string row) => [.. row.SelectMany(c => c switch { 'W' => new byte[] { 255, 255, 255, 255 }, 'e' => [142, 143, 143, 255], _ => [48, 52, 56, 255] })];

    [Fact]
    public void The_difference_is_grey_red_cyan_or_black_and_the_share_is_of_lod_0()
    {
        var found = Silhouettes.Of(Mask("WWWWe..."), Mask("WW...We."));
        Assert.Equal((5, 3, 2), (found.Reference, found.Lost, found.Gained));
        byte[] grey = [128, 128, 128, 255], red = [230, 40, 40, 255], cyan = [40, 200, 230, 255], black = [0, 0, 0, 255];
        Assert.Equal([.. grey, .. grey, .. red, .. red, .. red, .. cyan, .. cyan, .. black], found.Map);
        Assert.Equal("silhouette 5 of 5 px differ (100.00%): 3 lost, 2 gained", found.Caption);
    }

    [Fact]
    public void The_caption_counts_as_agreed()
    {
        Assert.Equal("silhouette 312 of 18,420 px differ (1.69%): 280 lost, 32 gained", new Silhouettes([], 18420, 280, 32).Caption);
        Assert.Equal("silhouette 0 of 9 px differ (0.00%): 0 lost, 0 gained", new Silhouettes([], 9, 0, 0).Caption);
        Assert.Equal("silhouette: lod 0 covers no px, so there is no share: 0 lost, 4 gained", new Silhouettes([], 0, 0, 4).Caption);

        var model = TwoBoxes();
        Assert.Equal("12 triangles (budget 700)", RenderTool.LodTriangles(model, 1, null));
        Assert.Equal("12 triangles", RenderTool.LodTriangles(model, 2, null));
        Assert.Equal("12 of 24 triangles", RenderTool.LodTriangles(model, 0, "Side"));
        Assert.Equal("0 of 12 triangles (budget 700)", RenderTool.LodTriangles(model, 1, "Side"));
    }

    private sealed class Scene : IRenderScene
    {
        public List<(PolygonMesh Mesh, PolygonMesh FramedOn)> Shows { get; } = [];
        public List<RenderRequest> Rendered { get; } = [];
        public void ShowMesh(PolygonMesh mesh) => Shows.Add((mesh, mesh));
        public void ShowMesh(PolygonMesh mesh, PolygonMesh frameOn) => Shows.Add((mesh, frameOn));
        public void ApplyView(RenderSpec spec) { }
        public void Render(RenderRequest request) => Rendered.Add(request);
        public void Report(Exception exception, string message) { }
    }

    [Fact]
    public void The_frame_thread_draws_an_lod_framed_on_live_when_asked_and_a_plain_render_after_its_lod_is_gone()
    {
        var (store, scene) = (new ModelStore(), new Scene());
        var queue = new RenderQueue(store);
        var pump = new RenderPump(queue, store, scene);
        void Steps() { for (var i = 0; i < 6; i++) pump.Step(); }
        var model = TwoBoxes();
        store.OpenModel(model, "open");
        var plain = new RenderSpec(CameraSpec.ForView(RenderView.Front));

        _ = queue.Post(plain with { Lod = 1 });
        Steps();
        Assert.Equal((6, 6), (scene.Shows[^1].Mesh.Faces.Count, scene.Shows[^1].FramedOn.Faces.Count));
        _ = queue.Post(plain with { Lod = 1, FrameOnLive = true });
        Steps();
        Assert.Equal((6, 12), (scene.Shows[^1].Mesh.Faces.Count, scene.Shows[^1].FramedOn.Faces.Count));
        Assert.Same(model, scene.Rendered[^1].ServedModel);

        // The LOD drawn last is deleted: the scene cannot show it, but a plain render does not ask for it.
        store.OpenModel(model.WithLods([]), "open");
        Steps();
        var gone = queue.Post(plain with { Lod = 1, FrameOnLive = true });
        _ = queue.Post(plain);
        Steps();
        Assert.Contains("there is no LOD 1", gone.Exception!.GetBaseException().Message);
        Assert.Equal(3, scene.Rendered.Count);
        Assert.Equal(12, scene.Shows[^1].Mesh.Faces.Count);

        // A face the LOD lacks is the live model's own: the check is on what the request draws, not on what was drawn before it.
        store.OpenModel(model, "open");
        _ = queue.Post(plain with { Lod = 1 });
        _ = queue.Post(plain with { Highlight = Highlight.Of([], [], [11]) });
        Steps();
        Assert.Equal(5, scene.Rendered.Count);
    }
}
