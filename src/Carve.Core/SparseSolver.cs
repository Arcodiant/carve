namespace Carve.Core;

/// <summary>
/// A symmetric sparse matrix in compressed rows (every stored entry, both triangles), built from summed entries. T-356's
/// bulge solves its membrane on it; the Core had no general solver before (<see cref="UnwrapLscm"/> keeps its own).
/// </summary>
internal sealed class SparseSymmetric
{
    private readonly int[] _start;
    private readonly int[] _column;
    private readonly double[] _value;

    private SparseSymmetric(int size, int[] start, int[] column, double[] value)
    {
        Size = size;
        _start = start;
        _column = column;
        _value = value;
    }

    public int Size { get; }

    /// <summary>The diagonal, in row order.</summary>
    public double[] Diagonal()
    {
        var d = new double[Size];
        for (var i = 0; i < Size; i++)
            for (var k = _start[i]; k < _start[i + 1]; k++)
                if (_column[k] == i) d[i] += _value[k];
        return d;
    }

    /// <summary>
    /// The matrix whose entry (i, j) is the sum of every given (i, j, v); off-diagonal entries are given once, for one of
    /// (i, j) and (j, i), and stored in both. Rows are sorted by column, so a product sums in a fixed order.
    /// </summary>
    public static SparseSymmetric FromEntries(int size, IReadOnlyList<(int Row, int Column, double Value)> entries)
    {
        var count = entries.Sum(e => e.Row == e.Column ? 1 : 2);
        var keys = new long[count];
        var values = new double[count];
        var n = 0;
        foreach (var (r, c, v) in entries)
        {
            keys[n] = (long)r * size + c;
            values[n++] = v;
            if (r == c) continue;
            keys[n] = (long)c * size + r;
            values[n++] = v;
        }
        // A stable order for equal keys, so the sums are made in the order given.
        var order = Enumerable.Range(0, count).ToArray();
        Array.Sort(order, (a, b) => keys[a] != keys[b] ? keys[a].CompareTo(keys[b]) : a.CompareTo(b));
        var start = new int[size + 1];
        var column = new List<int>();
        var value = new List<double>();
        var last = -1L;
        foreach (var k in order)
        {
            if (keys[k] != last)
            {
                last = keys[k];
                column.Add((int)(last % size));
                value.Add(0);
                start[(int)(last / size) + 1]++;
            }
            value[^1] += values[k];
        }
        for (var i = 0; i < size; i++) start[i + 1] += start[i];
        return new SparseSymmetric(size, start, [.. column], [.. value]);
    }

    /// <summary><paramref name="y"/> = this times <paramref name="x"/>.</summary>
    public void Multiply(double[] x, double[] y)
    {
        for (var i = 0; i < Size; i++)
        {
            var sum = 0.0;
            for (var k = _start[i]; k < _start[i + 1]; k++) sum += _value[k] * x[_column[k]];
            y[i] = sum;
        }
    }
}

/// <summary>
/// The conjugate-gradient method with a Jacobi (diagonal) preconditioner, for a symmetric positive-definite
/// <see cref="SparseSymmetric"/>. Deterministic: the same matrix and right side give the same bits.
/// </summary>
internal static class ConjugateGradient
{
    /// <summary>
    /// Solves A x = b from x = 0 until the residual's norm is at most <paramref name="tolerance"/> times b's. Null when it
    /// does not get there in <paramref name="maxIterations"/> steps, or meets a direction of no curvature (A not positive
    /// definite, or not finite). <paramref name="iterations"/> is the number of steps taken.
    /// </summary>
    public static double[]? Solve(SparseSymmetric a, double[] b, double tolerance, int maxIterations, out int iterations)
    {
        var n = a.Size;
        iterations = 0;
        var x = new double[n];
        var bNorm = Math.Sqrt(Dot(b, b));
        if (!double.IsFinite(bNorm)) return null;
        if (bNorm == 0) return x;
        var diagonal = a.Diagonal();
        if (diagonal.Any(d => !(d > 0) || !double.IsFinite(d))) return null;

        var r = (double[])b.Clone();
        var z = new double[n];
        for (var i = 0; i < n; i++) z[i] = r[i] / diagonal[i];
        var p = (double[])z.Clone();
        var ap = new double[n];
        var rz = Dot(r, z);
        var goal = tolerance * bNorm;
        while (iterations < maxIterations)
        {
            a.Multiply(p, ap);
            var curvature = Dot(p, ap);
            if (!(curvature > 0) || !double.IsFinite(curvature)) return null;
            var alpha = rz / curvature;
            for (var i = 0; i < n; i++)
            {
                x[i] += alpha * p[i];
                r[i] -= alpha * ap[i];
            }
            iterations++;
            var rNorm = Math.Sqrt(Dot(r, r));
            if (!double.IsFinite(rNorm)) return null;
            if (rNorm <= goal) return x;
            for (var i = 0; i < n; i++) z[i] = r[i] / diagonal[i];
            var next = Dot(r, z);
            var beta = next / rz;
            rz = next;
            for (var i = 0; i < n; i++) p[i] = z[i] + beta * p[i];
        }
        return null;
    }

    private static double Dot(double[] a, double[] b)
    {
        var sum = 0.0;
        for (var i = 0; i < a.Length; i++) sum += a[i] * b[i];
        return sum;
    }
}
