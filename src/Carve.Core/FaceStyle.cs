using System.Globalization;
using System.Numerics;

namespace Carve.Core;

/// <summary>
/// The colours and named groups of one mesh's faces (D-6, Colour is a material). Immutable. A colour is sRGB hex,
/// <c>#RRGGBB</c>, kept as given; <see cref="ToLinear"/> converts it for drawing and export. A face without a colour is
/// Carve's surface colour. Groups are named, ordered lists of face ids; a face may be in several. A face may instead use a
/// material of the model by name (M-7, T-74): a face has a colour or a material, not both, and setting one clears the other.
/// </summary>
public sealed class FaceStyle
{
    private readonly SortedDictionary<int, string> _colours;
    private readonly List<(string Name, int[] Faces)> _groups;
    private readonly SortedDictionary<int, string> _materials;
    private readonly List<(string Material, string Layer, int[] Faces)> _masks;
    private readonly SortedDictionary<int, string> _entries;

    private FaceStyle(SortedDictionary<int, string> colours, List<(string Name, int[] Faces)> groups, SortedDictionary<int, string> materials,
        List<(string Material, string Layer, int[] Faces)> masks, SortedDictionary<int, string>? entries = null)
    {
        _colours = colours;
        _groups = groups;
        _materials = materials;
        _masks = masks;
        _entries = entries ?? [];
    }

    /// <summary>The style with no colours, no groups, no materials and no face masks.</summary>
    public static FaceStyle None { get; } = new([], [], [], [], []);

    public bool IsEmpty => _colours.Count == 0 && _groups.Count == 0 && _materials.Count == 0 && _masks.Count == 0 && _entries.Count == 0;

    /// <summary>
    /// The face masks on this mesh (M-30, T-265): for a layer of a material whose mask has a <c>faces</c> term, the faces of
    /// this mesh it names, in the order they were set, each's faces ascending. Carried through edits as groups are.
    /// </summary>
    public IReadOnlyList<(string Material, string Layer, IReadOnlyList<int> Faces)> FaceMasks =>
        _masks.Select(m => (m.Material, m.Layer, (IReadOnlyList<int>)m.Faces)).ToArray();

    /// <summary>The faces of this mesh in the face mask of <paramref name="material"/>'s layer <paramref name="layer"/>, or null when it has none here.</summary>
    public IReadOnlyList<int>? FacesOfMask(string material, string layer)
    {
        var at = _masks.FindIndex(m => m.Material == material && m.Layer == layer);
        return at < 0 ? null : _masks[at].Faces;
    }

    /// <summary>This style with the face mask of <paramref name="material"/>'s layer <paramref name="layer"/> set to <paramref name="faces"/> (in place, or added last); no faces removes it.</summary>
    public FaceStyle WithFaceMask(string material, string layer, IEnumerable<int> faces)
    {
        var members = faces.Distinct().Order().ToArray();
        var masks = new List<(string Material, string Layer, int[] Faces)>(_masks);
        var at = masks.FindIndex(m => m.Material == material && m.Layer == layer);
        if (members.Length == 0) { if (at >= 0) masks.RemoveAt(at); }
        else if (at >= 0) masks[at] = (material, layer, members);
        else masks.Add((material, layer, members));
        return new FaceStyle(_colours, _groups, _materials, masks, _entries);
    }

    /// <summary>Face id to the name of its material (one of the model's), for the faces given one only, in id order (T-74).</summary>
    public IReadOnlyDictionary<int, string> Materials => _materials;

    /// <summary>The name of <paramref name="face"/>'s material, or null when it has none; the model's <see cref="Model.FindMaterial"/> gives the record.</summary>
    public string? MaterialOf(int face) => _materials.GetValueOrDefault(face);

    /// <summary>Face id to its colour as given, for the coloured faces only, in id order.</summary>
    public IReadOnlyDictionary<int, string> Colours => _colours;

    /// <summary>The groups in definition order; a group's faces are in id order.</summary>
    public IReadOnlyList<(string Name, IReadOnlyList<int> Faces)> Groups =>
        _groups.Select(g => (g.Name, (IReadOnlyList<int>)g.Faces)).ToArray();

    public string? ColourOf(int face) => _colours.GetValueOrDefault(face);

    /// <summary>A face's colour, material and groups as one string: faces whose keys differ are never joined (T-275's flips, T-277's collapses).</summary>
    internal static string KeyOf(FaceStyle? style, int face) =>
        $"{style?.ColourOf(face)}|{style?.MaterialOf(face)}|{style?.GroupKeys.GetValueOrDefault(face)}";

    // Face to its group names joined in definition order, built once per (immutable) style so KeyOf is linear over a selection.
    private Dictionary<int, string>? _groupKeys;
    private Dictionary<int, string> GroupKeys => _groupKeys ??= BuildGroupKeys();

    private Dictionary<int, string> BuildGroupKeys()
    {
        var keys = new Dictionary<int, string>();
        foreach (var (name, faces) in _groups.Concat(_masks.Select(m => ($"\0{m.Material}\0{m.Layer}", m.Faces))))
            foreach (var f in faces.Distinct())
                keys[f] = keys.TryGetValue(f, out var before) ? before + "," + name : name;
        return keys;
    }

    /// <summary>The faces of a group, or null when there is no group of that name.</summary>
    public IReadOnlyList<int>? FacesOf(string group)
    {
        var at = _groups.FindIndex(g => g.Name == group);
        return at < 0 ? null : _groups[at].Faces;
    }

    /// <summary>The group names, quoted and comma-separated.</summary>
    public string GroupNames => NameList.Quoted(_groups.Select(g => g.Name));

    /// <summary>Why <paramref name="name"/> cannot name a group, or null when it can (any text but the empty one).</summary>
    public static string? GroupNameProblem(string name) => name.Length == 0 ? "a group name must not be empty" : null;

    /// <summary>Why <paramref name="face"/> is not a face of a mesh of <paramref name="faceCount"/> faces, or null when it is.</summary>
    public static string? FaceProblem(int faceCount, int face) =>
        face < 0 || face >= faceCount ? $"there is no face {face}: ids run 0..{faceCount - 1}" : null;

    /// <summary>Why <paramref name="face"/> names no live face of <paramref name="mesh"/>, or null when it does: a deleted one is <c>deleted</c> (T-64).</summary>
    public static string? FaceProblem(PolygonMesh mesh, int face) => mesh.FaceProblem(face);

    /// <summary>Why <paramref name="text"/> is not a colour, or null when it is <c>#RRGGBB</c>.</summary>
    public static string? ColourProblem(string? text)
    {
        if (text is null || text.Length != 7 || text[0] != '#' || !text.Skip(1).All(char.IsAsciiHexDigit))
            return $"'{text}' is not a colour: write sRGB hex as #RRGGBB, for example #C8503C";
        return null;
    }

    /// <summary>A colour <c>#RRGGBB</c> as sRGB bytes. Throws on malformed text; check with <see cref="ColourProblem"/> first.</summary>
    public static (byte R, byte G, byte B) ToBytes(string hex)
    {
        if (ColourProblem(hex) is { } problem) throw new ArgumentException(problem, nameof(hex));
        byte At(int i) => byte.Parse(hex.AsSpan(1 + 2 * i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return (At(0), At(1), At(2));
    }

    /// <summary>One sRGB channel in [0, 1] as linear light (the IEC 61966-2-1 curve).</summary>
    private static float SrgbToLinear(float c) =>
        c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);

    /// <summary>A colour <c>#RRGGBB</c> as linear RGB with alpha 1.</summary>
    public static Vector4 ToLinear(string hex)
    {
        var (r, g, b) = ToBytes(hex);
        return new Vector4(SrgbToLinear(r / 255f), SrgbToLinear(g / 255f), SrgbToLinear(b / 255f), 1f);
    }

    /// <summary>This style with <paramref name="faces"/> given <paramref name="hex"/>; any material they had is cleared (T-74).</summary>
    public FaceStyle WithColour(IEnumerable<int> faces, string hex)
    {
        var colours = new SortedDictionary<int, string>(_colours);
        var materials = _materials.Count == 0 ? _materials : new SortedDictionary<int, string>(_materials);
        foreach (var f in faces)
        {
            colours[f] = hex;
            if (materials.Count > 0) materials.Remove(f);
        }
        return new FaceStyle(colours, _groups, materials, _masks, _entries);
    }

    /// <summary>This style with <paramref name="faces"/> using the material <paramref name="name"/>; any colour they had is cleared (T-74).</summary>
    public FaceStyle WithMaterial(IEnumerable<int> faces, string name)
    {
        ArgumentNullException.ThrowIfNull(faces);
        if (Material.NameProblem(name, existing: true) is { } problem) throw new ArgumentException(problem, nameof(name));
        var colours = new SortedDictionary<int, string>(_colours);
        var materials = new SortedDictionary<int, string>(_materials);
        foreach (var f in faces)
        {
            materials[f] = name;
            colours.Remove(f);
        }
        return new FaceStyle(colours, _groups, materials, _masks, _entries);
    }

    /// <summary>This style with the group <paramref name="name"/> set to <paramref name="faces"/> (replacing a group of that name in place, or added last).</summary>
    public FaceStyle WithGroup(string name, IEnumerable<int> faces)
    {
        var members = faces.Distinct().Order().ToArray();
        var groups = new List<(string Name, int[] Faces)>(_groups);
        var at = groups.FindIndex(g => g.Name == name);
        if (at >= 0) groups[at] = (name, members); else groups.Add((name, members));
        return new FaceStyle(_colours, groups, _materials, _masks, _entries);
    }

    /// <summary>This style with exactly these colours (the colour layer's write, T-71).</summary>
    internal FaceStyle WithColours(IReadOnlyDictionary<int, string> colours) =>
        new(new SortedDictionary<int, string>(colours.ToDictionary()), _groups, _materials, _masks, _entries);

    /// <summary>This style with exactly these materials (the material layer's write, T-71).</summary>
    internal FaceStyle WithMaterials(IReadOnlyDictionary<int, string> materials) =>
        new(_colours, _groups, new SortedDictionary<int, string>(materials.ToDictionary()), _masks, _entries);

    /// <summary>This style with exactly these groups, in this order, each's faces ascending (the groups layer's write, T-71).</summary>
    internal FaceStyle WithGroups(List<(string Name, int[] Faces)> groups) => new(_colours, groups, _materials, _masks, _entries);

    /// <summary>This style with exactly these face masks, in this order, each's faces ascending (the face masks layer's write, T-265).</summary>
    internal FaceStyle WithFaceMasks(List<(string Material, string Layer, int[] Faces)> masks) => new(_colours, _groups, _materials, masks, _entries);

    /// <summary>
    /// Face id to the atlas entry it shows (M-49, T-402), by name, for the faces given one only, in id order. Carried through
    /// edits as <see cref="Materials"/> is; the name is resolved against the face's material's atlas when drawn.
    /// </summary>
    public IReadOnlyDictionary<int, string> Entries => _entries;

    /// <summary>This style with <paramref name="faces"/> showing atlas entry <paramref name="name"/>, or none when it is null (T-402).</summary>
    public FaceStyle WithEntry(IEnumerable<int> faces, string? name)
    {
        var entries = new SortedDictionary<int, string>(_entries);
        foreach (var f in faces)
            if (name is null) entries.Remove(f); else entries[f] = name;
        return new FaceStyle(_colours, _groups, _materials, _masks, entries);
    }

    /// <summary>This style with exactly these entries (the entry layer's write, T-402).</summary>
    internal FaceStyle WithEntries(IReadOnlyDictionary<int, string> entries) =>
        new(_colours, _groups, _materials, _masks, new SortedDictionary<int, string>(entries.ToDictionary()));

    /// <summary>The colours and the materials alone, with every face id moved up by <paramref name="faceOffset"/> (groups and face masks are not carried).</summary>
    internal (IEnumerable<KeyValuePair<int, string>> Colours, IEnumerable<KeyValuePair<int, string>> Materials) LooksOffset(int faceOffset) =>
        (_colours.Select(c => KeyValuePair.Create(c.Key + faceOffset, c.Value)),
         _materials.Select(m => KeyValuePair.Create(m.Key + faceOffset, m.Value)));

    /// <summary>A style of these colours and materials and no groups.</summary>
    internal static FaceStyle OfLooks(IEnumerable<KeyValuePair<int, string>> colours, IEnumerable<KeyValuePair<int, string>> materials)
    {
        var all = new SortedDictionary<int, string>();
        foreach (var (face, hex) in colours) all[face] = hex;
        var used = new SortedDictionary<int, string>();
        foreach (var (face, name) in materials) used[face] = name;
        return new FaceStyle(all, [], used, []);
    }
}
