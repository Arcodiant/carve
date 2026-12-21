using System.Globalization;
using System.Numerics;
using Carve.Core;
using SharpGLTF.Materials;
using SharpGLTF.Scenes;
using SharpGLTF.Transforms;
using ParsedLodGroups = Empyrean.ParsedLodGroups;

namespace Carve.Server;

/// <summary>
/// T-95: the static <c>.glb</c> of a model with a part marked <c>moves</c> (M-9, Export, the person's ruling of 2026-11-17).
/// The root node is named after the file, at the identity, and holds every static part whose nearest moving ancestor is none,
/// merged, each part's transform to the root folded into its vertices and normals (static instances copied in). Each moving
/// part is a child node named after it, under its nearest moving ancestor or else the root, siblings in pre-order (the
/// person, 2026-11-18). Its transform is its own composed with every static ancestor's up to that node, and its mesh holds
/// its own geometry plus its static descendants', folded the same way. A moving instance's node references the one glTF mesh
/// of its source's own geometry, shared by every moving instance (the source's own node's mesh when that holds nothing
/// else); one with static descendants with geometry gets a mesh of its own (the source's geometry plus theirs: the person,
/// 2026-11-18). A moving empty is a node without a mesh. A folded transform that is not a TRS (a shear) is refused (the
/// person, 2026-11-18). A model with nothing marked <c>moves</c> or <c>keep</c> never comes here: it is written by <see cref="GlbExport"/>.
/// T-292: a part marked <c>keep</c> keeps its node as a moving one does; in scene mode every part keeps one, empties included, each with
/// its own local transform and nothing merged. An offset instance (<c>uv_offset</c>) gets a glTF mesh of its own with its UVs shifted.
/// T-330: a model with an LOD 1 or higher (<see cref="Chained"/>) has each of those nodes' meshes on children <c>&lt;node&gt;_LOD0..n</c>
/// instead, at the identity, each what the node holds drawn at that LOD: the sibling names Empyrean groups as a LOD group.
/// </summary>
internal static class GlbParts
{
    /// <summary>True when some part of <paramref name="model"/> is marked <c>moves</c>, so the file is written as a tree.</summary>
    public static bool HasMoving(Model model) => model.Parts.Any(p => p.Moves || p.Keep);

    /// <summary>True when the file carries an LOD chain: the model has an LOD 1 or higher and nothing the engine's split load refuses (<see cref="Unloadable"/>).</summary>
    public static bool Chained(Model model) => HasLods(model) && !Unloadable(model);

    /// <summary>True when <paramref name="model"/> has an LOD beyond the live model's own.</summary>
    public static bool HasLods(Model model) => model.Lods.Any(l => l.Number > 0);

    /// <summary>True when the engine could not load LOD groups from the model's file: it is skinned, or a mesh some LOD draws has morph targets.</summary>
    public static bool Unloadable(Model model) => model.Skeleton is not null || model.TargetNames.Count > 0
        || model.Lods.Any(l => model.LodOccurrences(l.Number).Any(o => o.Mesh.Targets is not null));

    /// <summary>
    /// A node's LOD group: its stem, how many levels it has (LOD0 first), and the LODs past its end that it draws something at
    /// and the file leaves out, because it draws nothing at one before them and the engine refuses a gap.
    /// </summary>
    internal sealed record Group(string Name, int Levels, IReadOnlyList<int> Lost);

    /// <summary>One node to write: its name, its transform (null for the root's identity), the index of its glTF mesh or null, and its children.</summary>
    internal sealed record Node(string Name, AffineTransform? Transform, int? Mesh, List<Node> Children);

    /// <summary>The file as planned: the root node, the glTF meshes by index (each a joined Carve mesh and its name), the moving parts in pre-order, and the LOD groups when the file has a chain.</summary>
    internal sealed record Layout(Node Root, IReadOnlyList<(string Name, PolygonMesh Mesh)> Meshes, IReadOnlyList<string> Moving, bool Scene = false, string Word = "moving", IReadOnlyList<Group>? Groups = null)
    {
        /// <summary>Every node, the root first, in the order they are written (pre-order).</summary>
        public int NodeCount => Count(Root);

        private static int Count(Node node) => 1 + node.Children.Sum(Count);
    }

    /// <summary>The nearest ancestor of <paramref name="part"/> marked <c>moves</c>, or null for the root.</summary>
    private static Part? NearestMoving(Model model, Part part, Func<Part, bool> kept)
    {
        for (var p = model.ParentOf(part); p is not null; p = model.ParentOf(p))
            if (kept(p)) return p;
        return null;
    }

    /// <summary>The matrix from <paramref name="part"/>'s space to the space of <paramref name="owner"/> (null: the model's), composed as <see cref="Model.WorldTransform"/> composes it.</summary>
    private static Matrix4x4 Relative(Model model, Part part, Part? owner)
    {
        var m = part.LocalTransform;
        for (var p = model.ParentOf(part); p is not null && p != owner; p = model.ParentOf(p))
            m *= p.LocalTransform;
        return m;
    }

    /// <summary>
    /// The node transform of the moving part <paramref name="part"/>: its own composed with every static ancestor's up to
    /// <paramref name="owner"/>, as a TRS, or null with <paramref name="problem"/> when the composition shears.
    /// </summary>
    private static AffineTransform? NodeTransform(Model model, Part part, Part? owner, out string? problem)
    {
        problem = null;
        var scale = part.Scale;
        var rotation = Quaternion.Normalize(part.Rotation);
        var translation = part.Translation;
        for (var p = model.ParentOf(part); p is not null && p != owner; p = model.ParentOf(p))
        {
            var r = Quaternion.Normalize(p.Rotation);
            if (p.Scale.X == p.Scale.Y && p.Scale.Y == p.Scale.Z)
            {
                scale *= p.Scale.X;
                rotation = Quaternion.Normalize(Quaternion.Concatenate(rotation, r));
            }
            else if (rotation.IsIdentity)
            {
                scale *= p.Scale;
                rotation = r;
            }
            else
            {
                // A rotated part under a non-uniform scale: a TRS only when the rotation keeps the scale's axes (a quarter or half turn about one of them).
                var linear = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(rotation) * Matrix4x4.CreateScale(p.Scale);
                if (!Trs.Decomposes(linear, out var s, out var q, out _))
                {
                    problem = $"part '{part.Name}' moves, and the non-uniform scale of its static ancestor '{p.Name}' under its rotation makes a shear, "
                        + "which a glTF node's translation, rotation and scale cannot hold; give that ancestor a uniform scale, mark it moves too, or turn the part so the scale's axes stay its own";
                    return null;
                }
                scale = s;
                rotation = Quaternion.Normalize(Quaternion.Concatenate(q, r));
            }
            translation = Vector3.Transform(translation, p.LocalTransform);
        }
        return new AffineTransform(scale, rotation, translation);
    }

    /// <summary>The file's layout, or null with the refusal (in export's words, without "export: ") when a moving part's transform shears or a part's node would share the root's name.</summary>
    public static Layout? Plan(Model model, string name, out string? refusal, bool scene = false)
    {
        refusal = null;
        Func<Part, bool> kept = scene ? _ => true : p => p.Moves || p.Keep;
        var parts = model.Parts;
        // The root node is named after the file; a node for a part of the same name would give two nodes one name, and the game addresses parts by name.
        if (parts.FirstOrDefault(p => kept(p) && p.Name == name) is { } clash)
        {
            refusal = $"the file name '{name}' is also the name of part '{clash.Name}', and the root node and that part's node would share it; rename the file (for example '{name}-model.glb') or the part";
            return null;
        }
        var chained = Chained(model);
        // A level node's name on a part's node too would give two nodes one name, or break the group's numbering.
        if (chained && parts.FirstOrDefault(p => kept(p) && ParsedLodGroups.TryParseLevelName(p.Name, out var stem, out _)
            && (stem == name || parts.Any(q => kept(q) && q.Name == stem))) is { } level)
        {
            refusal = $"part '{level.Name}' gets its own node and is named like a level of an LOD group the file writes; rename the part so it does not end in {ParsedLodGroups.LevelSuffix} and a number";
            return null;
        }
        // Each node's glTF meshes by LOD (LOD 0 alone without a chain): the root under the key "", a kept part under its name.
        var chains = parts.Where(kept).Select(p => p.Name).Prepend("").ToDictionary(n => n, _ => (Meshes: new List<int>(), Lost: new List<int>()), StringComparer.Ordinal);
        var meshes = new List<(string Name, PolygonMesh Mesh)>();
        for (var lod = 0; lod <= (chained ? model.Lods[^1].Number : 0); lod++)
        {
            var suffix = chained ? ParsedLodGroups.LevelSuffix + lod.ToString(CultureInfo.InvariantCulture) : "";
            // What each part draws, in its own space. A mesh with no faces left is no level: glTF has no empty mesh.
            var drawn = model.LodOccurrences(lod).Where(o => !chained || o.Mesh.LiveFaces.Any()).ToDictionary(o => o.Part.Name, o => o.Mesh, StringComparer.Ordinal);
            var held = chains.Keys.ToDictionary(n => n, _ => new List<(PolygonMesh Mesh, Matrix4x4 Transform)>(), StringComparer.Ordinal);
            var descendants = new HashSet<string>(StringComparer.Ordinal);
            foreach (var part in parts)
            {
                if (!drawn.TryGetValue(part.Name, out var own)) continue;
                var geometry = Shifted(own, part.UvOffset); // its source's, with its own uv_offset added to the mapped corners
                if (kept(part))
                {
                    held[part.Name].Add((geometry, Matrix4x4.Identity));
                    continue;
                }
                var owner = NearestMoving(model, part, kept);
                held[owner?.Name ?? ""].Add((geometry, Relative(model, part, owner)));
                if (owner is not null) descendants.Add(owner.Name);
            }

            int Add(string meshName, List<(PolygonMesh Mesh, Matrix4x4 Transform)> occurrences)
            {
                meshes.Add((meshName + suffix, Model.Join(occurrences)!));
                return meshes.Count - 1;
            }

            // True when the node takes a mesh at this LOD: it draws something, and has at every LOD before.
            bool Takes(string node)
            {
                if (held[node].Count == 0) return false;
                if (chains[node].Meshes.Count == lod) return true;
                chains[node].Lost.Add(lod);
                return false;
            }

            if (Takes("")) chains[""].Meshes.Add(Add(name, held[""]));
            // A part's own geometry alone is one glTF mesh, shared by its kept instances and its own node (when that holds nothing else),
            // and by the instances with an equal uv_offset: one with another offset gets its own mesh, its UVs shifted. At an LOD, a cut
            // that covers one instance and not another makes them draw different meshes, so the mesh is part of the key.
            // Interim until engine need 9: the loader documents no KHR_texture_transform and no per-node UV offset, so the offset is baked.
            var shared = new Dictionary<(string, Vector2, PolygonMesh), int>();
            foreach (var part in parts.Where(kept).Where(p => Takes(p.Name)))
            {
                if (descendants.Contains(part.Name) || !drawn.TryGetValue(part.Name, out var own))
                {
                    chains[part.Name].Meshes.Add(Add(part.Name, held[part.Name]));
                    continue;
                }
                var alone = part.InstanceOf ?? part.Name;
                var key = (alone, part.UvOffset, own);
                if (!shared.TryGetValue(key, out var index))
                    shared[key] = index = Add(part.UvOffset == default && !shared.Keys.Any(k => k.Item1 == alone && k.Item2 == default) ? alone : part.Name, held[part.Name]);
                chains[part.Name].Meshes.Add(index);
            }
        }

        Node NodeOf(string node, string key, AffineTransform? transform) => chained
            ? new Node(node, transform, null, [.. chains[key].Meshes.Select((m, i) => new Node(node + ParsedLodGroups.LevelSuffix + i.ToString(CultureInfo.InvariantCulture), null, m, []))])
            : new Node(node, transform, chains[key].Meshes is [var only] ? only : null, []);

        var root = NodeOf(name, "", null);
        var nodes = new Dictionary<string, Node>(StringComparer.Ordinal);
        foreach (var part in parts.Where(kept))
        {
            var owner = NearestMoving(model, part, kept);
            if (NodeTransform(model, part, owner, out var problem) is not { } transform)
            {
                refusal = problem;
                return null;
            }
            var node = NodeOf(part.Name, part.Name, transform);
            nodes[part.Name] = node;
            (owner is null ? root : nodes[owner.Name]).Children.Add(node);
        }

        var groups = chained ? chains.Where(c => c.Value.Meshes.Count > 0).Select(c => new Group(c.Key.Length == 0 ? name : c.Key, c.Value.Meshes.Count, c.Value.Lost)).ToList() : null;
        return new Layout(root, meshes, [.. parts.Where(kept).Select(p => p.Name)], scene, parts.Where(kept).All(p => p.Moves) ? "moving" : "kept", groups);
    }

    /// <summary><paramref name="mesh"/> with <paramref name="offset"/> added to every mapped corner; the mesh itself for no offset.</summary>
    private static PolygonMesh Shifted(PolygonMesh mesh, Vector2 offset) =>
        offset == default || mesh.Uvs is not { } uvs ? mesh
        : mesh.WithUvs(uvs.WithFaces(uvs.MappedFaces.Select(f => KeyValuePair.Create(f, uvs.Shifted(f, offset)))));

    /// <summary>Writes <paramref name="layout"/>: the materials shared across its meshes by name, each mesh written once however many nodes use it.</summary>
    public static byte[] Write(Model model, Layout layout)
    {
        var uvs = layout.Meshes.Any(m => GlbExport.HasUvs(m.Mesh)) || GlbExport.Textured(GlbExport.UsedBy(layout.Meshes.Select(m => m.Mesh), model.Materials));
        var images = new GlbExport.Images();
        var materials = new Dictionary<string, MaterialBuilder>(StringComparer.Ordinal);
        var built = layout.Meshes.Select(m => GlbExport.Build(m.Mesh, Shading.Triangles(m.Mesh), m.Name, model.Materials, uvs, images, materials)).ToList();

        var scene = new SceneBuilder();
        var rootBuilder = new NodeBuilder(layout.Root.Name);
        Place(scene, rootBuilder, layout.Root, built);
        var gltf = scene.ToGltf2();

        // Each built mesh's targets go on its glTF mesh, found through the first node that uses it.
        var written = new HashSet<int>();
        void Targets(SharpGLTF.Schema2.Node node, Node planned)
        {
            if (planned.Mesh is { } index && written.Add(index) && built[index].Targets is { } targets)
                targets.Write(gltf, node.Mesh, built[index].Tags!);
            var children = node.VisualChildren.ToList();
            for (var i = 0; i < planned.Children.Count; i++) Targets(children[i], planned.Children[i]);
        }
        Targets(gltf.DefaultScene.VisualChildren.Single(), layout.Root);
        return gltf.WriteGLB().ToArray();
    }

    private static void Place(SceneBuilder scene, NodeBuilder builder, Node node, List<GlbExport.Built> built)
    {
        if (node.Transform is { } transform) builder.LocalTransform = transform;
        if (node.Mesh is { } index) scene.AddRigidMesh(built[index].Mesh, builder);
        else if (builder.Parent is null) scene.AddNode(builder);
        foreach (var child in node.Children) Place(scene, builder.CreateNode(child.Name), child, built);
    }

    /// <summary>The result line's part: how many nodes were written and the moving parts, e.g. <c>, 6 nodes: 'rover' and the moving parts 'Mast', 'Wheel_FL'</c>.</summary>
    public static string Describe(Layout layout)
    {
        static string N(int x) => x.ToString(CultureInfo.InvariantCulture);
        var levels = layout.Groups is { } groups ? $", {N(groups.Sum(g => g.Levels))} of them LOD levels" : "";
        return $", {N(layout.NodeCount)} nodes{levels}: '{layout.Root.Name}'"
            + (layout.Scene ? " and a node for each part" : layout.Moving.Count == 0 ? "" : $" and the {layout.Word} part(s) {NameList.Quoted(layout.Moving)}");
    }

    /// <summary>
    /// The result line's part for the LOD chain, empty without one: each LOD's triangles and budget, the groups, and each group that
    /// ends before the model's last LOD.
    /// </summary>
    public static string DescribeChain(Model model, Layout layout)
    {
        if (layout.Groups is not { } groups) return "";
        static string N(int x) => x.ToString(CultureInfo.InvariantCulture);
        var count = model.Lods[^1].Number + 1;
        var lods = Enumerable.Range(0, count).Select(n => $"LOD{N(n)} {N(model.LodTriangles(n))} triangles ({(model.FindLod(n)?.Budget is { } b ? $"budget {N(b)}" : "no budget")})");
        return $"; {N(count)} LODs: {string.Join(", ", lods)}; {N(groups.Count)} LOD group(s) {NameList.Quoted(groups.Select(g => g.Name))}"
            + string.Concat(groups.Where(g => g.Levels < count).Select(g =>
                $"; group '{g.Name}' ends at LOD{N(g.Levels - 1)}, since it draws nothing at LOD{N(g.Levels)}, and shows LOD{N(g.Levels - 1)} from then on unless the game sets CullBelow"
                + (g.Lost.Count == 0 ? "" : $"; what it draws at {string.Join(", ", g.Lost.Select(l => "LOD" + N(l)))} is not written, because the engine refuses a group with a gap")));
    }
}
