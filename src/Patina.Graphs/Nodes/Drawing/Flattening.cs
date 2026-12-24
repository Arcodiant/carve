namespace Patina.Graphs.Nodes.Drawing;

/// <summary>
/// Curves made into polylines, deterministically: the points depend only on the curve's parameters and the output size.
/// An elliptical arc is cut into <c>n = ceil(|sweep| * sqrt(R / (8 * Tolerance)))</c> equal steps of its parameter angle, R the
/// larger radius in texels at that size, so every chord lies at most 1/256 of a texel off the true curve (an ellipse's
/// sagitta over a step dt is at most <c>R * (1 - cos(dt / 2)) &lt;= R * dt^2 / 8</c>). Sines and cosines are
/// <see cref="ShapeNode.SinCos"/>'s, so every machine makes the same points. T-377's <c>A</c>, T-378's arc and T-379's
/// corners all call <see cref="Arc"/>.
/// </summary>
public static class Flattening
{
    /// <summary>How far a chord may lie from the true curve, in texels at the output size. 1/256, not 1/4 (T-378): an inscribed circle at a quarter texel read 67 levels short at its edge against the same circle at 2048, past RV-68's 4 levels.</summary>
    public const double Tolerance = 1.0 / 256;

    /// <summary>
    /// The most steps one curve is cut into, a backstop never reached by what the nodes take: a full turn of radius 1 at
    /// 8192 needs about 3,217, and within <c>path</c>'s <see cref="PathData.MostReach"/> (which bounds an <c>A</c>'s radii
    /// after F.6.6 scales them too, RV-213) the most any curve needs at 8192 is about 14,600 (an <c>S</c> whose reflected
    /// control point lies at 48), so the 1/256 bound holds.
    /// </summary>
    public const int MostSteps = 1 << 16;

    /// <summary>
    /// Appends the points of an elliptical arc to <paramref name="into"/>, its start point included only when
    /// <paramref name="withStart"/>: centre (<paramref name="cu"/>, <paramref name="cv"/>), radii along its own axes,
    /// its u axis turned <paramref name="tilt"/> degrees (clockwise as seen), from parameter angle <paramref name="start"/>
    /// through <paramref name="sweep"/> degrees (positive clockwise as seen), all in UV, at <paramref name="size"/> texels.
    /// </summary>
    public static void Arc(List<(double U, double V)> into, double cu, double cv, double ru, double rv, double tilt,
        double start, double sweep, int size, bool withStart = true)
    {
        const double Radians = Math.PI / 180;
        var r = Math.Max(Math.Abs(ru), Math.Abs(rv)) * size;
        var n = (int)Math.Min(MostSteps, Math.Max(1, Math.Ceiling(Math.Abs(sweep * Radians) * Math.Sqrt(r / (8 * Tolerance)))));
        var (st, ct) = ShapeNode.SinCos(tilt * Radians);
        for (var k = withStart ? 0 : 1; k <= n; k++)
        {
            var (s, c) = ShapeNode.SinCos((start + sweep * k / n) * Radians);
            double x = ru * c, y = rv * s;
            into.Add((cu + x * ct - y * st, cv + x * st + y * ct));
        }
    }
}
