using System.Numerics;
using Carve.Core;
using Empyrean;
using Microsoft.Extensions.Logging;
// Carve.Core has its own Material (T-74); the render one is the engine's.
using Material = Empyrean.Material;

namespace Carve.Server;

/// <summary>
/// Holds the scene and does what <see cref="RenderPump"/> decides, on the frame thread. The scene
/// itself is built here in the first <see cref="Update"/>; a failure to build it is the engine's.
/// </summary>
internal sealed class RenderSystem(
    ISceneManager scenes,
    IEntityManager entities,
    IGraphicsResourceManager resources,
    IOffscreenRenderer renderer,
    IRenderTargetReadback readback,
    IImmediateSurfaceRegistry surfaces,
    ITextureLoader textures,
    IAssetResidency residency,
    RenderComposition composition,
    IModelLoader models,
    RenderQueue queue,
    ModelStore store,
    GraphBakes bakes,
    ILogger<RenderSystem> log) : ISystem, IRenderScene, LookHolder<Mesh>.IParts
{
    private const string Scene = "carve";

    private Entity _light;
    private readonly List<Entity> _cameras = [];
    private Entity? _meshEntity;
    private Material? _nextMaterial;
    private Material[]? _nextSubmeshMaterials;
    private Entity? _edgeLines;
    private Entity? _orangeLines;
    private Entity? _seamLines;
    private readonly Dictionary<Vector4, Material> _lineMaterials = [];
    private Material? _layoutMaterial;
    // T-121: the image under the layout, as asked by the view being applied; its textures and materials, and the ones now drawn.
    private MaterialTexture? _uvImage;
    // T-351: the meshes of a tile of several, as asked by the view being applied.
    private UvTile? _uvTile;
    private UvImageDraw? _nextUv;
    private UvImageDraw? _uv;
    private UvWindow _uvWindow = UvWindow.Unit;
    private Vector4 _nextEdgeColour = LookMeshes.Edge;
    private LookHolder<Mesh>? _looks;
    private MeshReport? _report;
    private Vector3 _drawnHalf;
    private DrawnSpace _space;
    private ViewFrame? _frame;
    private bool _composed;
    private RenderPump? _pump;
    private float[]? _weights;
    private Texture? _checker;
    private Material? _checkerMaterial;
    private PbrMaterials? _pbr;
    private IReadOnlyList<Carve.Core.Material> _materials = [];
    // The Carve materials of the submesh materials Make chose, and of those the mesh entity draws now (RV-47).
    private Carve.Core.Material[] _nextDrawn = [];
    private Carve.Core.Material[] _drawn = [];

    /// <summary>
    /// The engine materials of the model's materials, made on the frame thread (T-78); each is released, with any texture
    /// no kept material samples, once the model no longer has it and the mesh entity no longer draws it (RV-47).
    /// </summary>
    private PbrMaterials Pbr => _pbr ??= new PbrMaterials(resources, textures, residency);

    /// <summary>The model's materials, for the faces of the next mesh shown that use one (T-78).</summary>
    public void ShowMaterials(IReadOnlyList<Carve.Core.Material> materials) => _materials = materials;

    private GlbScene? _glb;
    private Entity? _glbEntity;
    private (byte[] Bytes, Empyrean.Model Model)? _loaded;

    private LookHolder<Mesh> Looks => _looks ??= new LookHolder<Mesh>(this);

    /// <summary>
    /// The checker (<see cref="CheckerTexture"/>) as an engine texture, made on the frame thread the first time a look asks
    /// for it, sRGB, sampled nearest with repeat and no mipmaps, and held for the process's life, as the cameras and light
    /// are. A render that never asks for it makes nothing. T-58's layout look draws it again.
    /// </summary>
    internal Texture Checker => _checker ??= resources.CreateTexture(
        CheckerTexture.Pixels.Span, CheckerTexture.Size, CheckerTexture.Size, TextureFormat.Rgba8Srgb, SamplerDescriptions.PixelArt, generateMipmaps: false);

    /// <summary>The checker look's one material: lit from the mesh's normals, the checker times each vertex's colour.</summary>
    private Material CheckerMaterial => _checkerMaterial ??= Material.LitTextured(Checker);

    /// <summary>
    /// The <c>uvs</c> look's material (T-58): the checker unlit, times each vertex's colour, made the first time that look is
    /// drawn and held for the process's life. Without <see cref="MaterialFlags.Lit"/> the surface colour is emitted as it is.
    /// </summary>
    private Material LayoutMaterial => _layoutMaterial ??= new Material(
        MaterialFlags.Textured, Vector4.One, Checker, null!, 0, 1, Vector3.Zero, 1, null!, null!, null!, 0, default, null, 0, false);

    /// <summary>
    /// The image of a <c>uvs</c> look as the engine draws it (T-121), made on the frame thread: the PNG decoded to RGBA8 and
    /// uploaded as it is (sRGB, so the bytes read back as stored), and again with each channel halved, rounded up
    /// (<c>(c + 1) / 2</c>), for the padding's ground. SAMPLING, probed with the layout look: both are sampled nearest, with no
    /// mipmaps and no filtering (<see cref="SamplerDescriptions.PixelArt"/>), so a frame pixel shows the one texel
    /// <c>floor(uv * size)</c> and never a blend, which is what makes a pixel predictable from the PNG; the sRGB texture and the
    /// sRGB target round-trip the stored bytes, and the material is unlit, so nothing else touches them.
    /// </summary>
    private sealed record UvImageDraw(Texture Full, Texture Half, Material FullMaterial, Material HalfMaterial);

    private UvImageDraw MakeUvImage(MaterialTexture image)
    {
        var decoded = textures.DecodeCpu(image.Png.ToArray());
        var full = decoded.Pixels.ToArray();
        var half = new byte[full.Length];
        for (var i = 0; i < full.Length; i++) half[i] = i % 4 == 3 ? full[i] : (byte)((full[i] + 1) / 2);
        var fullTexture = resources.CreateTexture(full, decoded.Width, decoded.Height, TextureFormat.Rgba8Srgb, SamplerDescriptions.PixelArt, generateMipmaps: false);
        var halfTexture = resources.CreateTexture(half, decoded.Width, decoded.Height, TextureFormat.Rgba8Srgb, SamplerDescriptions.PixelArt, generateMipmaps: false);
        static Material Unlit(Texture t) => new(
            MaterialFlags.Textured, Vector4.One, t, null!, 0, 1, Vector3.Zero, 1, null!, null!, null!, 0, default, null, 0, false);
        return new UvImageDraw(fullTexture, halfTexture, Unlit(fullTexture), Unlit(halfTexture));
    }

    private void DestroyUnused(UvImageDraw? draw)
    {
        if (draw is null || ReferenceEquals(draw, _uv)) return;
        resources.Destroy(draw.Full);
        resources.Destroy(draw.Half);
    }

    public void Initialise()
    {
    }

    public void FixedUpdate()
    {
    }

    public void Update()
    {
        if (_pump is null)
        {
            BuildScene();
            _pump = new RenderPump(queue, store, this, bakes);
            return;
        }

        _pump.Step();

        // Nothing waiting: a large size composed for the frames just drawn is let go (T-398).
        if (!queue.TryPeek(out _))
        {
            try
            {
                UseLarge(null);
            }
            catch (Exception e)
            {
                Report(e, "The large render's targets could not be let go.");
            }
        }
    }

    public void Report(Exception exception, string message) => log.LogError(exception, "{Message}", message);

    private void BuildScene()
    {
        scenes.CreateScene(Scene);

        _light = RenderLights.Add(scenes, entities, Scene, ViewFraming.LightOrientation(RenderView.Front));

        // The near and far here are placeholders: each view sets the whole projection by hand,
        // because the headless host does not apply a camera's projection. A large size's camera is drawn only while
        // its stage is composed (T-398); a tagged camera no stage names draws nothing.
        foreach (var size in RenderComposition.AllSizes)
        {
            var camera = scenes.CreateEntity(Scene);
            entities.AddCamera3D(camera, ViewFraming.FieldOfViewY, 0.1f, 100f);
            entities.AddComponent(camera, new RenderTag(RenderComposition.CameraTag(size)));
            _cameras.Add(camera);
        }
    }

    public void ShowMesh(Carve.Core.PolygonMesh mesh) => ShowMesh(mesh, mesh);

    public void ShowMesh(Carve.Core.PolygonMesh mesh, Carve.Core.PolygonMesh frameOn) => ShowMesh(mesh, frameOn, null);

    public void ShowMesh(Carve.Core.PolygonMesh mesh, Carve.Core.PolygonMesh frameOn, float[]? weights)
    {
        _weights = weights;
        var report = MeshReport.Create(mesh);
        var framing = ReferenceEquals(mesh, frameOn) ? report : MeshReport.Create(frameOn);
        var space = DrawnSpace.Of(framing.BoundsMin, framing.BoundsMax);
        Looks.Show(mesh, space);
        _report = report;
        _space = space;
        _drawnHalf = space.Apply(framing.BoundsMax);
    }

    public IReadOnlyList<Func<Mesh?>> Make(Carve.Core.PolygonMesh mesh, DrawnSpace space, Look look, Highlight highlight, ElementWindow? faces)
    {
        DestroyUnused(_nextUv);
        _nextUv = null;
        if (look == Look.Uvs)
        {
            // The layout replaces the model: a flat scene of its own, framed by ApplyView on the window it is drawn in.
            var layout = UvLayout.Compose(mesh, faces ?? new ElementWindow(0, 0, mesh.Faces.Count), highlight, _uvImage is not null, _uvTile);
            _uvWindow = layout.Window;
            _nextMaterial = LayoutMaterial;
            _nextSubmeshMaterials = null;
            if (_uvImage is { } image)
            {
                _nextUv = MakeUvImage(image);
                _nextSubmeshMaterials = layout.Groups!.Select(g => g.Group switch
                {
                    UvGroup.ImageDimmed => _nextUv.HalfMaterial,
                    UvGroup.Faces => _nextUv.FullMaterial,
                    _ => LayoutMaterial,
                }).ToArray();
            }

            _nextDrawn = [];
            _nextEdgeColour = UvLayout.Edge;
            return
            [
                () => resources.CreateMesh(layout.Fill, layout.Colours),
                () => resources.CreateMesh(layout.Edges),
                () => layout.Hatch is { } hatch ? resources.CreateMesh(hatch) : null,
                () => layout.Seams is { } seams ? resources.CreateMesh(seams) : null,
            ];
        }

        _nextEdgeColour = LookMeshes.Edge;
        // The pump puts a mesh in under the previous look before it applies the next: with no weights to hand, draw it shaded for now.
        var scene = LookMeshes.Compose(mesh, space, look == Look.Weights && _weights is null ? Look.Shaded : look, highlight, _weights);
        // The fill's material, put on its entity by Install with the meshes made here. A mesh with coloured faces drawn
        // in the shaded look is a submesh and a material per colour (D-6); anything else is the one mesh it always was.
        // The model's own colours draw with the PBR material the engine's loader makes from the exported .glb (T-82).
        _nextMaterial = scene.FlatColour is { } flat ? Material.SolidColor(flat) : SurfaceMaterial.Of(null);
        _nextSubmeshMaterials = null;
        _nextDrawn = [];
        MeshData<PositionUvNormalVertex> data;
        if (scene.Uvs is { } uvs)
        {
            // The checker: one mesh and one material whatever the face colours, which it replaces.
            _nextMaterial = CheckerMaterial;
            data = MeshBridge.ToMeshData(mesh, space, uvs);
        }
        else if (scene.FlatColour is null && mesh.Style is { Colours.Count: > 0 } or { Materials.Count: > 0 })
        {
            // A material face is the engine's PBR material the game's loader makes of it (T-78), a colour face the PBR material the loader makes of its exported colour (T-82).
            data = MeshBridge.ToSubmeshedMeshData(mesh, space, out var colours, out var materials);
            var drawn = materials.Select(m => m is null ? null
                : _materials.FirstOrDefault(d => d.Name == m) ?? throw new InvalidOperationException($"a face uses the material '{m}', which is not defined")).ToArray();
            _nextSubmeshMaterials = colours.Zip(drawn, (c, m) => m is not null
                    ? Pbr.Of(m)
                    : SurfaceMaterial.Of(c))
                .ToArray();
            _nextDrawn = drawn.OfType<Carve.Core.Material>().ToArray();
        }
        else
        {
            data = MeshBridge.ToMeshData(mesh, space);
        }

        return
        [
            () => scene.VertexColours is { } colours ? resources.CreateMesh(data, colours) : resources.CreateMesh(data),
            () => scene.EdgeLines is { } edgeLines ? resources.CreateMesh(edgeLines) : null,
            () => scene.OrangeLines is { } orangeLines ? resources.CreateMesh(orangeLines) : null,
            () => null,
        ];
    }

    public void Install(Mesh fill, Mesh? edges, Mesh? orange, Mesh? seams)
    {
        if (_meshEntity is { } entity)
        {
            ref var instance = ref entities.GetComponent<MeshInstance>(entity);
            instance.Mesh = fill;
            instance.Material = _nextMaterial!;
            instance.SubmeshMaterials = _nextSubmeshMaterials!;
        }
        else
        {
            _meshEntity = AddInstance(fill, _nextMaterial!);
            entities.GetComponent<MeshInstance>(_meshEntity.Value).SubmeshMaterials = _nextSubmeshMaterials!;
        }

        // The entity now draws only the next materials, so any other the model no longer has can go.
        _drawn = _nextDrawn;
        var goneUv = _uv;
        _uv = _nextUv;
        DestroyUnused(goneUv);
        _pbr?.Keep(_materials.Concat(_drawn));

        _edgeLines = Swap(_edgeLines, edges, _nextEdgeColour);
        _orangeLines = Swap(_orangeLines, orange, LookMeshes.Orange);
        _seamLines = Swap(_seamLines, seams, UvLayout.Seam);
        if (_glb is not null)
        {
            ShowModel(false);
        }
    }

    public void ShowGlb(GlbScene? glb)
    {
        if (_glbEntity is { } gone)
        {
            entities.DestroyEntity(gone);
            _glbEntity = null;
        }

        _glb = null;
        if (glb is null)
        {
            ShowModel(true);
            return;
        }

        // The engine's own loader, with the file's own materials. A load from bytes is not cached by the engine, so the
        // last file is kept here: the frames of one file at several times and views load it once.
        if (_loaded is not { } last || !last.Bytes.AsSpan().SequenceEqual(glb.Bytes))
        {
            // Interim until engine need 8: the loader's default (no mipmaps) gives every texture PixelArt (Nearest, no mip
            // chain), while render samples through mips and Linear filters (ruling 1, T-78); with mipmaps the loader samples
            // Linear on all three filters, so render_glb samples a texture as render does (T-124).
            _loaded = (glb.Bytes, models.LoadModel(glb.Bytes, ModelFormat.Gltf, new ModelLoadOptions { GenerateMipmaps = true }));
        }

        var model = _loaded.Value.Model;
        var entity = scenes.CreateEntity(Scene);
        entities.AddComponent(entity, new MeshInstance
        {
            Mesh = model.Mesh,
            Material = model.Material ?? SurfaceMaterial.Of(null),
            SubmeshMaterials = model.SubmeshMaterials!,
            Mode = RenderMode.Mode3D,
            RenderLayerMask = RenderLayerMask.All,
            CastsShadow = true,
        });
        // Into the drawn space render puts the model in: centred on the rest bounds and scaled by their half-diagonal.
        var space = glb.Space;
        var scale = (float)(1 / space.Radius);
        entities.AddComponent(entity, new Transform3D
        {
            Position = new Vector3((float)(-space.X / space.Radius), (float)(-space.Y / space.Radius), (float)(-space.Z / space.Radius)),
            Orientation = Quaternion.Identity,
            Scale = new Vector3(scale),
        });
        if (glb.Palette is { } palette)
        {
            // The engine's GPU skinning: a non-empty SkinnedPose over the loaded bone-attribute mesh.
            entities.AddComponent(entity, new SkinnedPose { Palette = palette });
        }

        if (glb.TargetWeights.Count > 0)
        {
            // Each name resolved once, as the engine's guide says; the weights dense and index-parallel to the file's targets.
            var set = model.MorphTargets ?? throw new InvalidOperationException("The file has no morph targets.");
            var weights = new float[set.TargetCount];
            foreach (var (name, weight) in glb.TargetWeights) weights[set.IndexOfTarget(name)] = weight;
            entities.AddComponent(entity, new MorphWeights { Weights = weights });
        }

        _glbEntity = entity;
        _glb = glb;
        ShowModel(false);
    }

    /// <summary>Shows or hides the model's own entities, which stay as they are under a loaded glb.</summary>
    private void ShowModel(bool shown)
    {
        var mask = shown ? RenderLayerMask.All : RenderLayerMask.None;
        foreach (var slot in new[] { _meshEntity, _edgeLines, _orangeLines, _seamLines })
        {
            if (slot is { } entity)
            {
                entities.GetComponent<MeshInstance>(entity).RenderLayerMask = mask;
            }
        }
    }

    public void Destroy(Mesh mesh) => resources.Destroy(mesh);

    private Entity AddInstance(Mesh mesh, Material material, bool castsShadow = true)
    {
        var entity = scenes.CreateEntity(Scene);
        entities.AddComponent(entity, new MeshInstance
        {
            Mesh = mesh,
            Material = material,
            Mode = RenderMode.Mode3D,
            RenderLayerMask = RenderLayerMask.All,
            CastsShadow = castsShadow,
        });
        entities.AddComponent(entity, new Transform3D
        {
            Position = Vector3.Zero,
            Orientation = Quaternion.Identity,
            Scale = Vector3.One,
        });
        return entity;
    }

    /// <summary>
    /// Puts the next lines on a slot's entity, in <paramref name="colour"/>; the entity is in the scene only while the look has
    /// such lines. One material per colour, made once, so a slot keeps the very material it had while its colour stays.
    /// </summary>
    private Entity? Swap(Entity? slot, Mesh? next, Vector4 colour)
    {
        if (next is null)
        {
            if (slot is { } gone)
            {
                entities.DestroyEntity(gone);
            }

            return null;
        }

        if (!_lineMaterials.TryGetValue(colour, out var material))
        {
            _lineMaterials[colour] = material = Material.SolidColor(colour);
        }

        if (slot is { } entity)
        {
            ref var instance = ref entities.GetComponent<MeshInstance>(entity);
            instance.Mesh = next;
            instance.Material = material;
            return entity;
        }

        return AddInstance(next, material, castsShadow: false);
    }

    public void ApplyView(RenderSpec spec)
    {
        _uvImage = spec.Mode == Look.Uvs ? spec.UvImage : null;
        _uvTile = spec.Mode == Look.Uvs ? spec.UvTile : null;
        Looks.Apply(spec.Mode, spec.Highlight, _space, spec.Mode == Look.Uvs ? spec.UvFaces : null, _uvTile is null ? _uvImage : (_uvTile, _uvImage));
        if (spec.Mode == Look.Uvs)
        {
            ApplyLayoutView();
            return;
        }

        // The target is in the mesh's own coordinates; the camera works in drawn space.
        var camera = spec.Camera;
        var space = _glb?.Space ?? _space;
        var drawn = camera.Target is { } target ? camera with { Target = space.Apply(target) } : camera;
        var frame = ViewFraming.Frame(_glb?.DrawnHalf ?? _drawnHalf, drawn, spec.Projection);
        _frame = frame;
        foreach (var entity in _cameras)
        {
            entities.GetOrAddComponent<WorldTransform>(entity) = new WorldTransform { Matrix = frame.World };
            entities.GetComponent<Camera>(entity).ProjectionMatrix = frame.Projection;
        }

        entities.GetComponent<Transform3D>(_light).Orientation = frame.LightOrientation;
    }

    /// <summary>The <c>uvs</c> look's camera: straight down -Z with +Y up, orthographic over the window, which fills the frame.</summary>
    private void ApplyLayoutView()
    {
        var side = (float)_uvWindow.Side;
        var eye = new Vector3(0, 0, UvLayout.Eye);
        var view = Matrix4x4.CreateLookAt(eye, Vector3.Zero, Vector3.UnitY);
        Matrix4x4.Invert(view, out var world);
        var frame = new ViewFrame(eye, world, view, Matrix4x4.CreateOrthographic(side, side, 1, 2 * UvLayout.Eye), ViewFraming.LightOrientation(RenderView.Front));
        _frame = frame;
        foreach (var entity in _cameras)
        {
            entities.GetOrAddComponent<WorldTransform>(entity) = new WorldTransform { Matrix = frame.World };
            entities.GetComponent<Camera>(entity).ProjectionMatrix = frame.Projection;
        }
    }

    /// <summary>Queues what this frame writes on the image, for the next <c>RenderFrame</c> to draw and drain; a plain render queues nothing.</summary>
    private void DrawOverlay(RenderSpec spec)
    {
        if (spec.Mode != Look.Uvs && spec.Labels == LabelSet.None && spec.TileCaption is null && spec.Bones is null)
        {
            return;
        }

        // A tagged surface exists once the host has composed, which a headless host does on its first
        // frame. Only an overlay needs it, so a render with none never draws an extra frame.
        if (!_composed)
        {
            renderer.RenderFrame();
            _composed = true;
        }

        var surface = surfaces.Get(RenderComposition.LabelTag(spec.Size));
        Vector2 Measure(string text) => surface.Text.MeasureText(text, 1);

        var labels = spec.Mode == Look.Uvs
            ? LabelLayout.UvLabels(_uvWindow, spec.Size, spec.Labels != LabelSet.Faces ? []
                : spec.UvTile is { } tile ? UvLayout.FaceLabels(Looks.Shown!, tile)
                : UvLayout.FaceLabels(Looks.Shown!, spec.UvFaces ?? new ElementWindow(0, 0, Looks.Shown!.Faces.Count)), Measure, spec.UvTile is { } t ? UvLegend.Height(t) : 0)
            : LabelLayout.Plan(Looks.Shown!, _space, _frame!, spec.Camera.Direction, spec.Projection, spec.Labels, spec.Size, Measure, spec.LabelWindow);
        foreach (var label in labels)
        {
            Draw(surface, label);
        }

        if (spec.UvTile is { } legend) DrawLegend(surface, legend);

        // The bones come after the ids and before the caption, over the model and over the ids' backings.
        if (spec.Bones is { } bones)
        {
            var (lines, joints) = BoneOverlay.Plan(bones, _space, _frame!, spec.Size);
            foreach (var (from, to) in lines)
            {
                surface.Primitives.DrawLine(from, to, BoneOverlay.LineWidth, BoneOverlay.Colour);
            }

            foreach (var joint in joints)
            {
                surface.Primitives.DrawCircle(joint, BoneOverlay.JointRadius, BoneOverlay.Colour);
            }

            if (bones.Labels)
            {
                foreach (var label in LabelLayout.BoneLabels(bones.Names, bones.Heads, _space, _frame!, spec.Size, Measure))
                {
                    Draw(surface, label);
                }
            }
        }

        if (spec.TileCaption is { } caption)
        {
            Draw(surface, LabelLayout.Caption(caption, Measure));
        }
    }

    /// <summary>The legend of a tile of several meshes (T-351), on an opaque strip along the frame's bottom.</summary>
    private static void DrawLegend(IImmediateSurface surface, UvTile tile)
    {
        var height = UvLegend.Height(tile);
        var top = tile.Size - height;
        surface.Primitives.DrawRect(new ScreenRect(0, top, tile.Size, height), RenderComposition.Background);
        foreach (var (entry, i) in UvLegend.Entries(tile).Select((e, i) => (e, i)))
        {
            var y = top + UvLegend.Pad + entry.Row * UvLegend.Row;
            var tint = UvTile.Tint(i);
            surface.Primitives.DrawRect(new ScreenRect(entry.X, y + 3, UvLegend.Swatch, UvLegend.Swatch), new Vector4(tint.R / 255f, tint.G / 255f, tint.B / 255f, 1));
            surface.Text.DrawText(entry.Text, new Vector2(entry.X + UvLegend.NameAt, y + 1), LabelLayout.TextColour);
        }
    }

    private static void Draw(IImmediateSurface surface, OverlayLabel label)
    {
        if (label.Dot is { } dot)
        {
            surface.Primitives.DrawCircle(dot, LabelLayout.DotRadius, LabelLayout.TextColour);
        }

        foreach (var piece in label.BackingPieces ?? [label.Backing])
        {
            surface.Primitives.DrawRect(piece, LabelLayout.BackingColour);
        }
        surface.Text.DrawText(label.Text, label.TextAt, LabelLayout.TextColour);
    }

    public void Render(RenderRequest request)
    {
        try
        {
            var vertices = _glb?.Vertices ?? _report!.VertexCount;
            var faces = _glb?.Triangles ?? _report!.FaceCount;
            var version = request.ServedVersion;

            // A large size (T-398) is composed while frames of it are waiting (a sheet's tiles share it), and let go before a
            // standing size's frame or once the queue is empty (Update), so its targets are neither kept nor drawn after.
            UseLarge(RenderComposition.Sizes.Contains(request.Spec.Size) ? null : request.Spec.Size);

            DrawOverlay(request.Spec);

            // Complete by the time RenderFrame returns; the continuation runs on the thread pool.
            var read = OffscreenFrame.ReadAsync(renderer, readback, composition.Target(request.Spec.Size));
            _composed = true;
            _ = read.ContinueWith(
                task =>
                {
                    if (task.IsCompletedSuccessfully)
                    {
                        request.Complete(new RenderedFrame(task.Result, vertices, faces) { Version = version, Unbaked = request.ServedUnbaked, Model = request.ServedModel });
                    }
                    else
                    {
                        request.Fail(task.Exception?.GetBaseException() ?? new TaskCanceledException());
                    }
                },
                TaskScheduler.Default);
        }
        catch (Exception e)
        {
            request.Fail(e);
        }
    }

    /// <summary>
    /// Composes <paramref name="large"/> (null: no large size) if it is not composed now: the pipeline is rebuilt, and only
    /// then are the targets no longer composed destroyed. A failed rebuild destroys nothing; the next call tries again.
    /// Interim until engine need 16: a large size's label tag, once drawn on, stays live in the surface registry, so each
    /// build without it logs that the tag has no claimant; nothing is queued on it after, so nothing leaks.
    /// </summary>
    private void UseLarge(int? large)
    {
        var before = composition.Large;
        if (!composition.Compose(large)) return;
        try
        {
            renderer.Rebuild();
        }
        catch
        {
            // What is composed is put back, so the next call with the same size rebuilds again (RV-206).
            composition.Compose(before);
            throw;
        }

        _composed = false;
        composition.DestroyUnused();
    }
}
