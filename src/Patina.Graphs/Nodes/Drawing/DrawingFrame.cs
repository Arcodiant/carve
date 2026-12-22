namespace Patina.Graphs.Nodes.Drawing;

/// <summary>The shared parameters read: the clip <c>rect</c>, <c>width</c>, whether to stroke and fill, and <c>rotation</c> in degrees.</summary>
public sealed record DrawingFrame(double U0, double V0, double U1, double V1, double Width, bool Stroke, bool Fill, double Rotation);
