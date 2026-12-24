using System.Numerics;

namespace Carve.Core;

/// <summary>
/// The remap of faces that show an atlas entry (M-49, T-402). A mesh's faces carrying one entry
/// (<see cref="FaceStyle.Entries"/>) have their stored UVs' bounding box mapped affinely onto the entry's cell, no rotation
/// and no mirror (both frames are glTF's, u right and v down), when the mesh is drawn or exported. The stored UVs never
/// change; every other face keeps its own. A cell is <c>[u0, v0, u1, v1]</c>, as <c>AtlasLayout</c>'s are.
/// </summary>
public static class FaceEntries
{
    /// <summary>
    /// <paramref name="model"/> with every mesh and kept level remapped (<see cref="Remapped(PolygonMesh, Func{int, string, IReadOnlyList{double}?})"/>),
    /// each face's cell given by <paramref name="cell"/> from its material's name and its entry; a model with no entries is itself.
    /// </summary>
    public static Model Remapped(Model model, Func<string, string, IReadOnlyList<double>?> cell)
    {
        Func<int, string, IReadOnlyList<double>?> On(PolygonMesh mesh) =>
            (face, entry) => mesh.Style?.Materials.TryGetValue(face, out var m) == true ? cell(m, entry) : null;
        foreach (var (name, mesh) in model.Meshes.Where(n => n.Mesh.Style?.Entries.Count > 0).ToArray())
            model = model.With(name, Remapped(mesh, On(mesh)));
        foreach (var part in model.Parts.Where(p => p.Levels.Any(l => l.Mesh.Style?.Entries.Count > 0)).ToArray())
            model = model.WithPart(part with { Levels = [.. part.Levels.Select(l => l with { Mesh = Remapped(l.Mesh, On(l.Mesh)) })] });
        return model;
    }

    /// <summary>
    /// <paramref name="mesh"/> with each entry's faces' UVs mapped from their box onto the entry's cell. <paramref name="cell"/>
    /// gives a face's cell for its entry, or null to leave the face with its own UVs (an entry gone from its atlas). Faces of one
    /// entry are boxed together per cell; a box with no width or height is left as stored.
    /// </summary>
    public static PolygonMesh Remapped(PolygonMesh mesh, Func<int, string, IReadOnlyList<double>?> cell)
    {
        if (mesh.Style is not { Entries.Count: > 0 } style || mesh.Uvs is not { } uvs) return mesh;
        var changed = new List<KeyValuePair<int, IReadOnlyList<Vector2>?>>();
        var groups = style.Entries.Where(e => uvs.IsMapped(e.Key))
            .Select(e => (Face: e.Key, Cell: cell(e.Key, e.Value), Entry: e.Value))
            .Where(x => x.Cell is { Count: 4 })
            .GroupBy(x => (x.Entry, string.Join(",", x.Cell!)));
        foreach (var g in groups)
        {
            var faces = g.Select(x => x.Face).ToArray();
            if (Box(uvs, faces) is not { } box || box.U1 <= box.U0 || box.V1 <= box.V0) continue;
            var c = g.First().Cell!;
            double su = (c[2] - c[0]) / (box.U1 - box.U0), sv = (c[3] - c[1]) / (box.V1 - box.V0);
            foreach (var f in faces)
                changed.Add(KeyValuePair.Create(f, (IReadOnlyList<Vector2>?)uvs.Of(f)!
                    .Select(p => new Vector2((float)(c[0] + (p.X - box.U0) * su), (float)(c[1] + (p.Y - box.V0) * sv))).ToArray()));
        }
        return changed.Count == 0 ? mesh : mesh.WithUvs(uvs.WithFaces(changed));
    }

    /// <summary>
    /// <paramref name="mesh"/> with <paramref name="entry"/> on every face that has a material (T-403): what a part's own entry
    /// shows. The remap skips the faces whose material has no atlas, so only atlas faces move.
    /// </summary>
    public static PolygonMesh WithEntryOnMaterialFaces(PolygonMesh mesh, string entry)
    {
        var style = mesh.Style ?? FaceStyle.None;
        return mesh.WithStyle(style.WithEntry(style.Materials.Keys.Order().ToArray(), entry));
    }

    /// <summary>The bounding box of <paramref name="faces"/>' stored UVs, or null when none of them is mapped.</summary>
    public static (double U0, double V0, double U1, double V1)? Box(MeshUvs uvs, IEnumerable<int> faces)
    {
        double u0 = double.MaxValue, v0 = double.MaxValue, u1 = double.MinValue, v1 = double.MinValue;
        var any = false;
        foreach (var p in faces.Select(uvs.Of).OfType<IReadOnlyList<Vector2>>().SelectMany(c => c))
        {
            any = true;
            u0 = Math.Min(u0, p.X); v0 = Math.Min(v0, p.Y); u1 = Math.Max(u1, p.X); v1 = Math.Max(v1, p.Y);
        }
        return any ? (u0, v0, u1, v1) : null;
    }
}
