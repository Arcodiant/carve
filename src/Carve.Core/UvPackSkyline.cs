namespace Carve.Core;

/// <summary>A skyline bottom-left packer (T-349): each rectangle goes where its near edge is lowest, then leftmost. Sizes are whole numbers held in doubles.</summary>
internal sealed class UvPackSkyline(double width, double height)
{
    /// <summary>The skyline's steps, left to right, covering the width with no gap.</summary>
    private readonly List<(double X, double Y, double W)> _steps = [(0, 0, width)];

    /// <summary>Places a rectangle and returns its min corner, or null, changing nothing, when it fits nowhere.</summary>
    public (double X, double Y)? Place(double w, double h)
    {
        var best = -1;
        var bestY = double.MaxValue;
        for (var i = 0; i < _steps.Count && _steps[i].X + w <= width; i++)
        {
            var y = 0.0;
            for (var j = i; j < _steps.Count && _steps[j].X < _steps[i].X + w && y < bestY; j++) y = Math.Max(y, _steps[j].Y);
            if (y < bestY && y + h <= height) (best, bestY) = (i, y);
        }
        if (best < 0) return null;

        var x = _steps[best].X;
        var end = x + w;
        var past = best;
        while (past < _steps.Count && _steps[past].X + _steps[past].W <= end) past++;
        if (past < _steps.Count && _steps[past].X < end)
            _steps[past] = (end, _steps[past].Y, _steps[past].X + _steps[past].W - end);
        _steps.RemoveRange(best, past - best);
        _steps.Insert(best, (x, bestY + h, w));
        Join(best + 1);
        Join(best);
        return (x, bestY);
    }

    /// <summary>Joins step <paramref name="i"/> to the one before it when they are level.</summary>
    private void Join(int i)
    {
        if (i < 1 || i >= _steps.Count || _steps[i].Y != _steps[i - 1].Y) return;
        _steps[i - 1] = _steps[i - 1] with { W = _steps[i - 1].W + _steps[i].W };
        _steps.RemoveAt(i);
    }
}
