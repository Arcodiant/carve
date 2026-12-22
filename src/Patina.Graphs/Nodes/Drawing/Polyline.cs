namespace Patina.Graphs.Nodes.Drawing;

/// <summary>
/// One run of a mark: points in image UV (u right, v down as texel rows run, 0..1 across the image, and free to lie
/// outside it), joined in order. A closed one is joined back from its last point to its first. A mark is a list of these.
/// </summary>
public sealed record Polyline(IReadOnlyList<(double U, double V)> Points, bool Closed);
