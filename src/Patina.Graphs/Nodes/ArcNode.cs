using Patina.Graphs.Evaluation;
using Patina.Graphs.Imaging;
using Patina.Graphs.Nodes.Drawing;

namespace Patina.Graphs.Nodes;

/// <summary>
/// <c>arc</c> (T-378): an elliptical arc, or a whole filled ellipse, greyscale, from plain numbers in image UV (u right,
/// v down, 0..1): <c>centre</c>, <c>radii</c> (each 0..1, along the ellipse's own axes), <c>tilt</c> (degrees, the ellipse's
/// own turn), <c>start</c> and <c>sweep</c> (degrees). Angles run from +u toward +v, so with v down they run clockwise as
/// seen: start 0 is 3 o'clock, start 90 is 6 o'clock, and a positive sweep goes on clockwise (tilt and the shared
/// <c>rotation</c> turn the same way). A sweep of 360 or -360 is the whole ellipse, closed. The shared parameters
/// (<see cref="DrawingParameters"/>) clip, stroke, fill and turn it; <c>fill</c> on an open arc fills its chord's segment.
/// Drawn by <see cref="DrawingCore"/> from <see cref="Flattening.Arc"/>.
/// </summary>
public sealed class ArcNode : NodeType
{
    public const string TypeName = "arc";

    public override string Name => TypeName;

    public override IReadOnlyList<InputPort> Inputs { get; } = [];

    public override IReadOnlyList<ParamSpec> Parameters { get; } =
    [
        .. DrawingParameters.Shared,
        ParamSpec.Floats("centre", 2, 2, 0, 1, 0.5, 0.5),
        ParamSpec.Floats("radii", 2, 2, 0, 1, 0.25, 0.25),
        ParamSpec.Float("tilt", -360, 360, 0),
        ParamSpec.Float("start", -360, 360, 0),
        ParamSpec.Float("sweep", -360, 360, 360),
    ];

    public override PortKind OutputKind(string port, IReadOnlyDictionary<string, PortKind> inputs, NodeParameters parameters) => PortKind.Grey;

    public override IEnumerable<(string? Parameter, string Message)> CheckParameters(NodeParameters parameters)
    {
        foreach (var fault in DrawingParameters.Check(parameters)) yield return fault;
        var radii = parameters.Value("radii").Numbers;
        if (radii[0] <= 0 || radii[1] <= 0)
            yield return ("radii", $"is [{string.Join(", ", radii)}], but both radii must be above 0");
        if (parameters.Value("sweep").Number == 0 && parameters.Text("fill") != "stroke")
            yield return ("sweep", "is 0, which has no area to fill; give a sweep other than 0, or fill stroke");
    }

    public override void Evaluate(NodeEvaluation e) => DrawingCore.Evaluate(e, size =>
    {
        var p = e.Parameters;
        var c = p.Value("centre").Numbers; var r = p.Value("radii").Numbers;
        double start = p.Value("start").Number, sweep = p.Value("sweep").Number;
        var points = new List<(double U, double V)>();
        Flattening.Arc(points, c[0], c[1], r[0], r[1], p.Value("tilt").Number, start, sweep, size);
        var whole = Math.Abs(sweep) >= 360;
        if (whole) points.RemoveAt(points.Count - 1); // the last point is the first again
        return [new Polyline(points, whole)];
    });
}
