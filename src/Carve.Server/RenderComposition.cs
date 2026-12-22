using System.Numerics;
using Empyrean;

namespace Carve.Server;

/// <summary>
/// The offscreen pipeline: one tagged camera per size, each drawn at 4x MSAA and resolved into a
/// single-sampled target that can be read back, then an immediate surface drawn over that target. Every
/// stage draws every frame, and a render reads back the target of its size. Linear values;
/// <c>ToDecodedImage</c> does the sRGB encoding. The standing sizes (<see cref="Sizes"/>) are always composed; a large
/// size (<see cref="LargeSizes"/>, T-398) is composed only while a frame of it is drawn (<see cref="Hold"/>, then
/// <see cref="Release"/>), so its targets (about 900 MB at 4096) are neither kept nor drawn on every other frame.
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

    /// <summary>
    /// Makes <paramref name="size"/> one the pipeline composes. True when that changes what is composed (a large size not
    /// held yet), so the caller rebuilds the pipeline before the next frame; a large size held before is let go first.
    /// </summary>
    public bool Hold(int size)
    {
        if (Sizes.Contains(size) || _large == size) return false;
        Release();
        _large = size;
        return true;
    }

    /// <summary>
    /// Lets the large size go, if one is held, destroying its targets. True when one was: the caller rebuilds the pipeline
    /// before the next frame (the engine frees the targets once no frame in flight uses them).
    /// </summary>
    public bool Release()
    {
        if (_large is not { } large) return false;
        _large = null;
        if (_targets.Remove(large, out var targets)) targets.Destroy(resources);
        return true;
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
