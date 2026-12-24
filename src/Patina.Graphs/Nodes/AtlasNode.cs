using Patina.Graphs.Evaluation;
using Patina.Graphs.Imaging;

namespace Patina.Graphs.Nodes;

/// <summary>
/// <c>atlas</c> (T-400, format version 2): one nested graph evaluated once per named entry, each with its own parameters, and
/// every output of that graph packed into one texture laid out by <see cref="AtlasLayout"/>. Its outputs are the nested
/// graph's, by role or name, referenced as a <c>graph</c> node's are (<c>keys.base_colour</c>). <see cref="GraphValidator"/>
/// reads the nested graph once per entry and stands one node of this type in for each output, id <c>&lt;node&gt;/&lt;output&gt;</c>,
/// whose <see cref="NodeParameters.Atlas"/> says which; the graph's own atlas node is never evaluated.
/// <para>Each cell is the entry's evaluation at the cell's size (at 32, the least a graph evaluates at, and box-filtered
/// down when the cell is smaller); each padding texel takes the value of its cell's nearest texel (dilation), and outside
/// the padded blocks every output is 0. Cells are evaluated in parallel, each by its own evaluator, so the bytes do not
/// depend on the order.</para>
/// </summary>
public sealed class AtlasNode : NodeType
{
    public const string TypeName = "atlas";

    public override string Name => TypeName;

    public override IReadOnlyList<InputPort> Inputs { get; } = [];

    public override IReadOnlyList<ParamSpec> Parameters { get; } =
    [
        ParamSpec.FilePath("graph"),
        ParamSpec.Entries("entries"),
        ParamSpec.OptionalInt("size", 64, 8192), // not given: the using graph's size
        ParamSpec.Int("cell", 8, 2048, 128),
        ParamSpec.Int("padding", 0, 64, 8),
    ];

    public override PortKind OutputKind(string port, IReadOnlyDictionary<string, PortKind> inputs, NodeParameters parameters) =>
        parameters.Atlas?.Kind ?? throw new InvalidOperationException("an atlas node is resolved into its outputs at validation, not evaluated");

    public override void Evaluate(NodeEvaluation evaluation)
    {
        var atlas = evaluation.Parameters.Atlas ?? throw new InvalidOperationException("an atlas node is resolved into its outputs at validation, not evaluated");
        var (layout, cells) = atlas.Plan.Cells(atlas.Output, evaluation.Size);
        var tile = evaluation.Output();
        var ch = tile.Channels;
        int cell = layout.Cell, pad = layout.Padding, stride = cell + 2 * pad, across = layout.Across;
        var rect = evaluation.Rect;
        for (var y = rect.Y; y < rect.Y + rect.Height; y++)
        {
            var row = tile.Row(y);
            row.Clear();
            int by = y / stride, cy = Math.Clamp(y % stride - pad, 0, cell - 1);
            for (var x = rect.X; x < rect.X + rect.Width; x++)
            {
                int bx = x / stride, k = by * across + bx;
                if (bx >= across || by >= across || k >= cells.Length) continue;
                var cx = Math.Clamp(x % stride - pad, 0, cell - 1);
                cells[k].AsSpan((cy * cell + cx) * ch, ch).CopyTo(row.Slice((x - rect.X) * ch, ch));
            }
        }
    }
}

/// <summary>One output of an atlas (T-400): the atlas, which nested output, and what it carries.</summary>
internal sealed record AtlasOutput(AtlasPlan Plan, string Output, PortKind Kind);

/// <summary>
/// An atlas as validation resolved it (T-400): its layout at its own size, and each entry's nested graph analysed with that
/// entry's parameters. <see cref="Cells"/> evaluates and holds the cells of one output at one size, the last asked for.
/// </summary>
internal sealed class AtlasPlan(string node, AtlasLayout layout, IReadOnlyList<(string Name, TextureGraph Graph, GraphAnalysis Analysis)> entries)
{
    private readonly object _gate = new();
    private GraphEvaluator[]? _evaluators;
    private readonly Dictionary<string, (AtlasLayout Layout, float[][] Cells)> _held = new(StringComparer.Ordinal);
    private int _heldSize;

    public string Node { get; } = node;

    /// <summary>The layout at the node's own <c>size</c>.</summary>
    public AtlasLayout Layout { get; } = layout;

    /// <summary>
    /// The layout at <paramref name="size"/> and each entry's cell of <paramref name="output"/> there, cell by cell texels of the
    /// output's channels, row-major. A size that makes a cell or its padding fractional throws <see cref="GraphFaultException"/>
    /// with <see cref="AtlasLayout.ScaledTo"/>'s fault.
    /// </summary>
    public (AtlasLayout Layout, float[][] Cells) Cells(string output, int size)
    {
        lock (_gate)
        {
            // shortcut: only the last size's cells are held, so a caller alternating sizes evaluates again; fine for a bake or an export.
            if (_heldSize != size) { _held.Clear(); _heldSize = size; }
            if (_held.TryGetValue(output, out var held)) return held;
            var scaled = Layout.ScaledTo(size, Node);
            if (scaled.Layout is not { } at) throw new GraphFaultException(scaled.Faults);
            _evaluators ??= [.. entries.Select(e => new GraphEvaluator(e.Graph, e.Analysis))];
            var cells = new float[entries.Count][];
            Parallel.For(0, entries.Count, k => cells[k] = Cell(_evaluators[k], output, at.Cell));
            return _held[output] = (at, cells);
        }
    }

    /// <summary>One entry's cell: evaluated at <paramref name="cell"/>, or at 32 and box-filtered 2 x 2 down to it.</summary>
    private static float[] Cell(GraphEvaluator evaluator, string output, int cell)
    {
        var side = Math.Max(cell, TextureGraph.MinSize);
        var ch = PortKinds.Channels(evaluator.KindOf(output));
        var image = new float[side * side * ch];
        evaluator.Evaluate(output, side, tile =>
        {
            for (var y = tile.Rect.Y; y < tile.Rect.Y + tile.Rect.Height; y++)
                tile.Row(y).CopyTo(image.AsSpan((y * side + tile.Rect.X) * ch, tile.Rect.Width * ch));
        });
        while (side > cell)
        {
            var half = side / 2;
            var next = new float[half * half * ch];
            for (var y = 0; y < half; y++)
                for (var x = 0; x < half; x++)
                    for (var c = 0; c < ch; c++)
                    {
                        int a = ((2 * y) * side + 2 * x) * ch + c, b = a + side * ch;
                        next[(y * half + x) * ch + c] = (image[a] + image[a + ch] + image[b] + image[b + ch]) * 0.25f;
                    }
            image = next;
            side = half;
        }
        return image;
    }
}
