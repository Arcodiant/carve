using Carve.Core;
using Carve.Graphs;

namespace Carve.Server;

/// <summary>
/// Faces' atlas entries resolved when drawn (M-49, T-402): each material's atlas read from its graph files now
/// (<see cref="MaterialAtlas.Of"/>), so an edited atlas re-points every face, and the remap (<see cref="FaceEntries"/>) applied.
/// A drawn copy's material, <c>&lt;material&gt;@...</c>, resolves as its material.
/// </summary>
internal sealed class AtlasEntries(Model source)
{
    private readonly Dictionary<string, MaterialAtlas?> _atlases = new(StringComparer.Ordinal);

    private MaterialAtlas? Of(string material)
    {
        var name = material.Split('@')[0];
        if (!_atlases.TryGetValue(name, out var atlas))
            _atlases[name] = atlas = source.FindMaterial(name) is { } m ? MaterialAtlas.Of(m).Atlas : null;
        return atlas;
    }

    private IReadOnlyList<double>? Cell(string material, string entry) => Of(material)?.Layout.Find(entry)?.Uv;

    private static bool Any(Model model) =>
        model.Parts.Any(p => p.Entry is not null) || model.Meshes.Any(n => n.Mesh.Style?.Entries.Count > 0) || model.Parts.Any(p => p.Levels.Any(l => l.Mesh.Style?.Entries.Count > 0));

    /// <summary><paramref name="drawn"/> (made from <paramref name="source"/>) with every entry's faces remapped.</summary>
    public static Model Shown(Model drawn, Model source)
    {
        if (!Any(drawn)) return drawn;
        var atlases = new AtlasEntries(source);
        // T-403: a part with an entry draws its geometry's stored UVs (before the model's own remap) with the entry on every
        // atlas face. Parts of one source with the source's entry share one mesh; the rest each get their own, so each exports as its own.
        var parts = drawn.Parts.Where(p => p.Entry is not null).ToArray();
        var shared = new Dictionary<string, PolygonMesh?>(StringComparer.Ordinal);
        var shown = new List<Part>();
        foreach (var part in parts)
        {
            var from = part.InstanceOf ?? part.Name;
            var sourceEntry = drawn.FindPart(from)?.Entry;
            var own = part.Name != from && part.Entry != sourceEntry;
            if (!own && shared.TryGetValue(from, out var held)) { shown.Add(part with { DrawnMesh = held }); continue; }
            var mesh = drawn.Shown(part with { DrawnMesh = null }) is { } stored
                ? FaceEntries.Remapped(FaceEntries.WithEntryOnMaterialFaces(stored, part.Entry!), (f, e) => stored.Style is { } st && st.Materials.TryGetValue(f, out var m) ? atlases.Cell(m, e) : null)
                : null;
            if (!own) shared[from] = mesh;
            shown.Add(part with { DrawnMesh = mesh });
        }
        drawn = FaceEntries.Remapped(drawn, atlases.Cell);
        foreach (var part in shown) drawn = drawn.WithPart(part);
        return drawn;
    }

    /// <summary><paramref name="mesh"/>, a mesh of <paramref name="source"/>, with its entries' faces remapped.</summary>
    public static PolygonMesh Shown(PolygonMesh mesh, Model source)
    {
        if (mesh.Style is not { Entries.Count: > 0 } style) return mesh;
        var atlases = new AtlasEntries(source);
        return FaceEntries.Remapped(mesh, (f, e) => style.Materials.TryGetValue(f, out var m) ? atlases.Cell(m, e) : null);
    }

    /// <summary>
    /// A warning per mesh (or kept level) and entry whose faces' atlas no longer holds it: those faces draw with their own UVs.
    /// Never a refusal (the person's ruling, 2026-12-23).
    /// </summary>
    public static IEnumerable<string> Warnings(Model model, string? only = null)
    {
        if (!Any(model)) return [];
        var atlases = new AtlasEntries(model);
        var drawn = model.Meshes.Where(n => only is null || n.Name == only).Select(n => (Where: $"mesh '{n.Name}'", n.Mesh))
            .Concat(only is not null ? [] : model.Parts.SelectMany(p => p.Levels.Select(l => (Where: $"part '{p.Name}' level {l.Number}", l.Mesh))));
        var warnings = new List<string>();
        foreach (var (where, mesh) in drawn)
        {
            if (mesh.Style is not { Entries.Count: > 0 } style) continue;
            foreach (var g in style.Entries.GroupBy(p => p.Value, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var gone = g.Where(p => !style.Materials.TryGetValue(p.Key, out var m) || atlases.Cell(m, g.Key) is null).Select(p => p.Key).ToArray();
                if (gone.Length > 0)
                    warnings.Add($"{where}: faces[{string.Join(", ", gone)}] show entry '{g.Key}', which their material's atlas no longer holds; they draw with their own UVs until use_entry points them at an entry it has");
            }
        }
        foreach (var part in model.Parts.Where(p => p.Entry is not null))
        {
            var from = part.InstanceOf ?? part.Name;
            if (only is not null && from != only || model.Find(from) is not { Style: { } style }) continue;
            var gone = style.Materials.Where(p => atlases.Of(p.Value) is not null).Where(p => atlases.Cell(p.Value, part.Entry!) is null).Select(p => p.Key).ToArray();
            if (gone.Length > 0)
                warnings.Add($"part '{part.Name}': faces[{string.Join(", ", gone)}] of mesh '{from}' show entry '{part.Entry}', which their material's atlas no longer holds; they draw with their own UVs until use_entry points the part at an entry it has");
        }
        return warnings;
    }
}
