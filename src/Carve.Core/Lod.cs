namespace Carve.Core;

/// <summary>
/// One cut of an <see cref="Lod"/> through the part tree (M-12, T-327): what it covers, exactly one of <see cref="Part"/>
/// (that part and every part under it) or <see cref="Depth"/> (every part that deep or deeper; a top-level part is depth 0),
/// and what it does there, exactly one of <see cref="Level"/> (draw the newest kept level ≤ it) or <see cref="Drop"/> (draw nothing).
/// </summary>
public sealed record LodCut
{
    /// <summary>The part covered, with its subtree, or null.</summary>
    public string? Part { get; init; }

    /// <summary>The depth covered, with everything deeper, or null.</summary>
    public int? Depth { get; init; }

    /// <summary>The kept level the covered parts draw at, or null.</summary>
    public int? Level { get; init; }

    /// <summary>Whether the covered parts are left out of the LOD.</summary>
    public bool Drop { get; init; }
}

/// <summary>
/// One LOD of a <see cref="Model"/> (D-2, M-12, T-327): a triangle budget and the cuts that coarsen the live model into it.
/// LOD 0 is the live model, so it has no cuts and carries only a budget. <see cref="Model.LodOccurrences"/> is the rule that draws one.
/// </summary>
public sealed record Lod(int Number)
{
    /// <summary>The most triangles the LOD should draw, instances counted, or null for none. Going over is a warning, never a refusal.</summary>
    public int? Budget { get; init; }

    /// <summary>The cuts, in the order given. Where they overlap the coarsest wins, whatever the order.</summary>
    public IReadOnlyList<LodCut> Cuts { get; init; } = [];

    /// <summary>
    /// What is wrong with the LOD on its own, each by its field (<c>lod</c>, <c>budget</c>, <c>cuts[0].level</c>; <c>cuts[0]</c>
    /// for a cut missing one of its two halves). How it sits in a model is <see cref="Model.LodProblems"/>.
    /// </summary>
    public static IReadOnlyList<(string Field, string Problem)> Problems(Lod lod)
    {
        ArgumentNullException.ThrowIfNull(lod);
        ArgumentNullException.ThrowIfNull(lod.Cuts, nameof(lod.Cuts));
        var problems = new List<(string, string)>();
        if (lod.Number < 0) problems.Add(("lod", $"{lod.Number} is negative; an LOD number is 0 or more"));
        if (lod.Budget <= 0) problems.Add(("budget", $"{lod.Budget} is not a budget; it must be 1 triangle or more"));
        if (lod.Number == 0 && lod.Cuts.Count > 0) problems.Add(("cuts", "LOD 0 is the live model and takes a budget only; put the cuts on LOD 1 or later"));
        for (var i = 0; i < lod.Cuts.Count; i++)
        {
            var at = $"cuts[{i}]";
            if (lod.Cuts[i] is not { } cut)
            {
                problems.Add((at, "is null; give a cut"));
                continue;
            }
            if (cut.Part is null && cut.Depth is null) problems.Add((at, "a cut needs part or depth, to say what it covers"));
            else if (cut.Part is not null && cut.Depth is not null) problems.Add(($"{at}.depth", "a cut takes part or depth, not both"));
            else if (cut.Part is { Length: 0 }) problems.Add(($"{at}.part", "a part name must not be empty"));
            else if (cut.Depth < 0) problems.Add(($"{at}.depth", $"depth {cut.Depth} is negative; a top-level part is depth 0"));
            if (cut.Level is null && !cut.Drop) problems.Add((at, "a cut needs level or drop, to say what it does"));
            else if (cut.Level is not null && cut.Drop) problems.Add(($"{at}.drop", "a cut takes level or drop, not both"));
            else if (cut.Level < 0) problems.Add(($"{at}.level", $"level {cut.Level} is negative; a level number is 0 or more"));
        }
        return problems;
    }

    /// <summary>
    /// What is wrong with a whole list of LODs, as a Carve file holds one, each by where it is (<c>lods[1].cuts[0].level</c>): each
    /// one's own <see cref="Problems"/>, and numbers that do not ascend by one from 1 (an LOD 0 may come first). A part a cut
    /// names is not looked up: an LOD keeps the name of a part removed after it was defined.
    /// </summary>
    public static IReadOnlyList<(string Field, string Problem)> ListProblems(IReadOnlyList<Lod> lods)
    {
        ArgumentNullException.ThrowIfNull(lods);
        var problems = new List<(string, string)>();
        for (var i = 0; i < lods.Count; i++)
        {
            if (lods[i] is not { } lod)
            {
                problems.Add(($"lods[{i}]", "is null; give an LOD"));
                continue;
            }
            problems.AddRange(Problems(lod).Select(p => ($"lods[{i}].{p.Field}", p.Problem)));
            var next = i == 0 ? 1 : lods[i - 1] is { } before ? before.Number + 1 : lod.Number;
            if (lod.Number >= 0 && lod.Number != next && (i > 0 || lod.Number != 0))
                problems.Add(($"lods[{i}].lod", $"LOD {lod.Number} is where LOD {next} should be; LOD numbers run from 1 with no gap, in ascending order"));
        }
        return problems;
    }
}
