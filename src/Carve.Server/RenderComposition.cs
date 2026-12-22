using System.Numerics;
using Empyrean;

namespace Carve.Server;

/// <summary>
/// The offscreen pipeline: one tagged camera per size, each drawn at 4x MSAA and resolved into a
/// single-sampled target that can be read back, then an immediate surface drawn over that target. Every
/// stage draws every frame, and a render reads back the target of its size. Linear values;
/// <c>ToDecodedImage</c> does the sRGB encoding. The standing sizes (<see cref="Sizes"/>) are always composed; a large
/// size (<see cref="LargeSizes"/>, T-398) is composed only while frames of it are waiting (<see cref="Compose"/>, then
/// <see cref="DestroyUnused"/>), so its targets (about 900 MB at 4096) are neither kept nor drawn on every other frame.
/// </summary>
internal sealed class RenderComposition(IGraphicsResourceManager resources) : IRenderPipelineConfigurator
{
    /// <summary>The standing sizes, each with its own targets, stage and camera, composed for the process's life.</summary>
    public static readonly IReadOnlyList<int> Sizes = [256, RenderSpec.DefaultSize, 1024];

    /// <summary>The large sizes (T-398), each composed only while a frame of it is drawn.</summary>
    public static readonly IReadOnlyList<int> LargeSizes = [2048, 4096];

    /// <summary>Every size <c>render</c> and <c>render_glb</c> take: the standing sizes, then the large ones.</summary>
    public static readonly IReadOnlyList<int> AllSizes = [.. Sizes, .. LargeSizes];

    /// <summary>The large size composed now, if any.</summary>
    private int? _large;

    public static readonly Vector4 Background = new(0.03f, 0.035f, 0.04f, 1f);

    private readonly Dictionary<int, OffscreenTarget> _targets = [];

    /// <summary>The tag joining the camera of a size to its stage.</summary>
    public static string CameraTag(int size) => $"render-{size}";

    /// <summary>The tag of the immediate surface over a size's resolved target, where labels and captions are drawn.</summary>
    public static string LabelTag(int size) => $"labels-{size}";

    /// <summary>The resolved target of a size, the one to read back.</summary>
    public Texture Target(int size) => Targets(size).Resolved;

    public void Compose(RenderPipelineBuilder builder, RenderPipelineContext context)
    {
        foreach (var size in Sizes)
        {
            Targets(size).Declare(builder, context, "carve", Background, CameraTag(size), LabelTag(size));
        }

        if (_large is { } large)
        {
            Targets(large).Declare(builder, context, "carve", Background, CameraTag(large), LabelTag(large));
        }
    }

    /// <summary>The large size composed now, or null.</summary>
    public int? Large => _large;

    /// <summary>
    /// Sets the large size composed, or none (null). True when that changes what is composed: the caller then rebuilds the
    /// pipeline and, once it has, calls <see cref="DestroyUnused"/>, so no built pipeline holds a target when it is destroyed.
    /// </summary>
    public bool Compose(int? large)
    {
        if (large is { } size && !LargeSizes.Contains(size)) throw new ArgumentOutOfRangeException(nameof(large), size, "not a large size");
        if (_large == large) return false;
        _large = large;
        return true;
    }

    /// <summary>
    /// Destroys the targets of every large size not composed now. Call it only after the pipeline that drew them has been
    /// discarded (<c>Rebuild</c>); the engine frees them once no frame in flight uses them.
    /// </summary>
    public void DestroyUnused()
    {
        foreach (var size in _targets.Keys.Where(s => !Sizes.Contains(s) && s != _large).ToList())
        {
            _targets.Remove(size, out var targets);
            targets!.Destroy(resources);
        }
    }

    private OffscreenTarget Targets(int size)
    {
        if (!_targets.TryGetValue(size, out var targets))
        {
            targets = new OffscreenTarget(resources, size);
            _targets.Add(size, targets);
        }

        return targets;
    }
}
