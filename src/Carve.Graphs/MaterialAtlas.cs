using Carve.Core;
using Patina.Graphs;
using Patina.Graphs.Imaging;

namespace Carve.Graphs;

/// <summary>
/// The atlas a material's graph slots are fed by (M-49, T-402): the graph file, its output, the atlas node and its layout
/// scaled to the slot's size (<see cref="AtlasLayout.ScaledTo"/>), so <c>Layout.Find(entry)?.Uv</c> is the entry's cell.
/// </summary>
public sealed record MaterialAtlas(string Graph, string Output, string Node, AtlasLayout Layout)
{
    /// <summary>
    /// The atlas feeding <paramref name="material"/>'s slots, read from their graph files now: null with no fault when no slot
    /// reads an atlas node; a fault when a file cannot be read, a size makes the layout fractional, or two atlas-fed slots
    /// disagree (another graph, node or layout).
    /// </summary>
    public static (MaterialAtlas? Atlas, string? Fault) Of(Material material)
    {
        MaterialAtlas? found = null;
        foreach (var (field, slot) in material.Textures)
        {
            if (slot is not MaterialGraph g) continue;
            TextureGraph graph;
            try { graph = GraphSlotBake.Load(g, GraphSlotBake.Unbound); }
            catch (Exception e) when (e is GraphSlotException or IOException or UnauthorizedAccessException) { return (null, $"material '{material.Name}': {e.Message}"); }
            var feed = GraphValidator.AtlasFeeding(graph, g.Output, GraphSlotBake.Unbound);
            if (feed.Layout is null) continue; // this slot reads no atlas (or one the graph's own faults refuse at define_material)
            var scaled = feed.Layout.ScaledTo(g.Size, feed.Node!);
            if (scaled.Layout is null) return (null, $"material '{material.Name}': {field}: {string.Join("; ", scaled.Faults.Select(f => f.Message))}");
            var here = new MaterialAtlas(g.Path, g.Output, feed.Node!, scaled.Layout);
            if (found is null) found = here;
            else if (!SameCells(found, here))
                return (null, $"material '{material.Name}': its atlas-fed slots disagree: {found.Output} of {Path.GetFileName(found.Graph)} (node '{found.Node}') and {here.Output} of {Path.GetFileName(here.Graph)} (node '{here.Node}') pack different layouts; feed every slot from one atlas");
        }
        return (found, null);
    }

    private static bool SameCells(MaterialAtlas a, MaterialAtlas b) =>
        string.Equals(Path.GetFullPath(a.Graph), Path.GetFullPath(b.Graph), StringComparison.OrdinalIgnoreCase) && a.Node == b.Node
        && a.Layout.Entries.Count == b.Layout.Entries.Count
        && a.Layout.Entries.Zip(b.Layout.Entries).All(p => p.First.Name == p.Second.Name && p.First.Uv.SequenceEqual(p.Second.Uv));
}
