using Patina.Graphs.Evaluation;
using Patina.Graphs.Imaging;
using Patina.Graphs.Nodes.Drawing;

namespace Patina.Graphs.Nodes;

/// <summary>
/// <c>rounded_rect</c> (T-379): a rounded rectangle, greyscale, stroked, filled or both, drawn by <see cref="DrawingCore"/>
/// under the shared drawing parameters. <c>centre</c> and <c>size</c> (the full width and height) are in image UV,
/// <c>radius</c> is held to half the shorter side, and <c>rotation</c> turns the rectangle about its own <c>centre</c>
/// (not <c>rect</c>'s centre, which <c>path</c> uses): <c>rect</c> only clips. Corners are quarter arcs of
/// <see cref="Flattening.Arc"/>; radius 0 is a sharp rectangle, the same as <c>path</c>'s <c>M L L L Z</c>.
/// </summary>
public sealed class RoundedRectNode : NodeType
{
    public const string TypeName = "rounded_rect";

    public override string Name => TypeName;

    public override IReadOnlyList<InputPort> Inputs { get; } = [];

    public override IReadOnlyList<ParamSpec> Parameters { get; } =
    [
        .. DrawingParameters.Shared,
        ParamSpec.Floats("centre", 2, 2, 0, 1, 0.5, 0.5),
        ParamSpec.Floats("size", 2, 2, 0, 1, 0.5, 0.5),
        ParamSpec.Float("radius", 0, 0.5, 0.05),
    ];

    public override PortKind OutputKind(string port, IReadOnlyDictionary<string, PortKind> inputs, NodeParameters parameters) => PortKind.Grey;

    public override IEnumerable<(string? Parameter, string Message)> CheckParameters(NodeParameters parameters) =>
        DrawingParameters.Check(parameters);

    public override void Evaluate(NodeEvaluation e) => DrawingCore.Evaluate(e, size => Mark(e.Parameters, size), turnsAboutRect: false);

    /// <summary>The outline as one closed polyline, clockwise as seen, turned about the centre.</summary>
    private static IReadOnlyList<Polyline> Mark(NodeParameters p, int size)
    {
        var c = p.Value("centre").Numbers;
        var s = p.Value("size").Numbers;
        double hw = s[0] / 2, hh = s[1] / 2;
        var r = Math.Min(p.Value("radius").Number, Math.Min(hw, hh));
        var points = new List<(double U, double V)>();
        // Each corner: its arc's centre and where its quarter turn starts (degrees, clockwise as seen from the top right).
        (double Cu, double Cv, double Start)[] corners =
            [(hw - r, -hh + r, -90), (hw - r, hh - r, 0), (-hw + r, hh - r, 90), (-hw + r, -hh + r, 180)];
        foreach (var (cu, cv, start) in corners)
            if (r > 0) Flattening.Arc(points, cu, cv, r, r, 0, start, 90, size);
            else points.Add((cu, cv));
        var (sin, cos) = ShapeNode.SinCos(p.Value("rotation").Number * Math.PI / 180);
        return [new Polyline([.. points.Select(q => (c[0] + q.U * cos - q.V * sin, c[1] + q.U * sin + q.V * cos))], true)];
    }
}
