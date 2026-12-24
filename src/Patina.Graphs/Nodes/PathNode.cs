using Patina.Graphs.Evaluation;
using Patina.Graphs.Imaging;
using Patina.Graphs.Nodes.Drawing;

namespace Patina.Graphs.Nodes;

/// <summary>
/// <c>path</c> (T-376): one mark where it is placed, greyscale, from SVG path data <c>d</c> in image UV (u right, v down,
/// 0..1), stroked, filled or both, turned and clipped by the shared drawing parameters (<see cref="DrawingParameters"/>),
/// drawn by <see cref="DrawingCore"/>. Commands are <see cref="PathData"/>'s.
/// </summary>
public sealed class PathNode : NodeType
{
    public const string TypeName = "path";

    public override string Name => TypeName;

    public override IReadOnlyList<InputPort> Inputs { get; } = [];

    public override IReadOnlyList<ParamSpec> Parameters { get; } = [.. DrawingParameters.Shared, ParamSpec.Text("d")];

    public override PortKind OutputKind(string port, IReadOnlyDictionary<string, PortKind> inputs, NodeParameters parameters) => PortKind.Grey;

    public override IEnumerable<(string? Parameter, string Message)> CheckParameters(NodeParameters parameters)
    {
        foreach (var fault in DrawingParameters.Check(parameters)) yield return fault;
        if (!parameters.Has("d"))
            yield return ("d", "is missing; give SVG path data, for example \"M 0.1 0.5 L 0.9 0.5\"");
        // Flattened at the largest size, so a graph that checks clean is under PathData.MostPoints at every size.
        else if (PathData.Parse(parameters.Text("d"), TextureGraph.MaxSize, out var fault) is null)
            yield return ("d", fault!);
    }

    public override void Evaluate(NodeEvaluation e) =>
        DrawingCore.Evaluate(e, size => PathData.Parse(e.Parameters.Text("d"), size, out _)!);
}
