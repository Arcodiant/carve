using System.Numerics;
using Carve.Core;
using Empyrean;
using Microsoft.Extensions.DependencyInjection;
using SharpGLTF.Schema2;
using Model = Carve.Core.Model;

namespace Carve.Server.Tests;

/// <summary>
/// T-330: the rover's LOD chain written and read back as a game reads it, through the engine's IModelGeometryLoader.Load from a
/// content folder with SplitParts, then FindLodGroups; and broken copies of the file, each of which the same check catches.
/// </summary>
[Trait("Tier", "regression")]
public sealed class LodExportTests : IDisposable
{
    private readonly string _content = Path.Combine(Path.GetTempPath(), "carve-lod-export-" + Guid.NewGuid().ToString("N"));

    public LodExportTests() => Directory.CreateDirectory(Path.Combine(_content, "models"));

    public void Dispose() => Directory.Delete(_content, true);

    private ParsedModel Load(byte[] glb, bool split = true)
    {
        File.WriteAllBytes(Path.Combine(_content, "models", "rover.glb"), glb);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddEmpyreanCore();
        services.AddEmpyreanGeometry();
        var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IContentRegistry>().Mount(ContentSources.Directory(_content));
        return provider.GetRequiredService<IModelGeometryLoader>().Load(new ContentPath("models/rover.glb"), new ModelParseOptions(SplitParts: split));
    }

    private static byte[] Export(Model model, bool scene = false)
    {
        var layout = GlbParts.Plan(model, "rover", out var refusal, scene);
        Assert.True(layout is not null, refusal);
        return GlbParts.Write(model, layout!);
    }

    // Each kept node's triangles by LOD, by hand from RoverGeometry's counts: the root is Chassis + Cab, the Mast holds the Lamp.
    private static readonly Dictionary<string, int[]> Triangles = new()
    {
        ["rover"] = [40, 40, 24],
        ["Mast"] = [40, 40, 12],
        ["Wheel_FL"] = [124, 28, 28],
        ["Wheel_FR"] = [124, 28, 28],
        ["Wheel_RL"] = [124, 28, 28],
        ["Wheel_RR"] = [124, 28, 28],
    };

    /// <summary>What is wrong with a file that should hold the rover's chain, as the engine reads it; empty when nothing is.</summary>
    private List<string> Problems(byte[] glb)
    {
        var model = GlbLodTests.Rover();
        var parsed = Load(glb);
        var tree = parsed.Parts!;
        var problems = (parsed.Warnings ?? []).ToList();
        var groups = tree.FindLodGroups(problems);
        if (!groups.Select(g => g.Name).Order().SequenceEqual(Triangles.Keys.Order())) problems.Add("groups: " + string.Join(", ", groups.Select(g => g.Name)));
        var known = groups.SelectMany(g => g.Levels).Select(i => tree.Parts[i].Name).Concat(Triangles.Keys).ToHashSet();
        problems.AddRange(tree.Parts.Where(p => !known.Contains(p.Name)).Select(p => $"node {p.Name} is no kept part and no level"));
        foreach (var group in groups)
        {
            if (tree.Parts[group.ParentIndex].Name != group.Name) problems.Add($"{group.Name}: under {tree.Parts[group.ParentIndex].Name}");
            for (var n = 0; n < group.Levels.Length; n++)
            {
                var level = tree.Parts[group.Levels[n]];
                if (level.Name != $"{group.Name}_LOD{n}") problems.Add($"{group.Name}: level {n} is {level.Name}");
                if (level.Translation != Vector3.Zero || !level.Rotation.IsIdentity || level.Scale != Vector3.One) problems.Add($"{level.Name}: not at the identity");
                if (tree.Meshes[level.MeshIndex].MeshData.Indices!.Length / 3 != Triangles.GetValueOrDefault(group.Name)?.ElementAtOrDefault(n)) problems.Add($"{level.Name}: triangles");
            }
        }

        // Each LOD whole: the triangles the model says it draws, in the place the model draws them.
        for (var n = 0; n < 3; n++)
        {
            var drawn = groups.Where(g => n < g.Levels.Length).Select(g => tree.RootSpaceMeshData(g.Levels[n])).ToList();
            if (drawn.Sum(m => m.Indices!.Length / 3) != model.LodTriangles(n)) problems.Add($"LOD{n}: triangles");
            var at = drawn.SelectMany(m => m.Vertices.Select(v => v.Position)).ToList();
            var expected = model.CombinedAtLod(n)!;
            var points = expected.LiveVertices.Select(v => expected.Vertices[v]).ToList();
            if (at.Any(p => points.Min(q => Vector3.Distance(p, q)) > 1e-5f) || points.Any(q => at.Min(p => Vector3.Distance(p, q)) > 1e-5f)) problems.Add($"LOD{n}: positions");
        }
        return problems;
    }

    [Fact]
    public void The_engine_groups_every_kept_node_with_its_levels_in_order_and_no_warning() =>
        Assert.Empty(Problems(Export(GlbLodTests.Rover())));

    [Fact]
    public void In_scene_mode_every_part_with_geometry_is_a_group_and_a_shortened_one_still_loads()
    {
        var tree = Load(Export(GlbLodTests.Rover(), scene: true)).Parts!;
        var warnings = new List<string>();
        var groups = tree.FindLodGroups(warnings);
        Assert.Empty(warnings);
        Assert.Equal(["Cab 3", "Chassis 3", "Lamp 2", "Mast 3", "Wheel_FL 3", "Wheel_FR 3", "Wheel_RL 3", "Wheel_RR 3"], groups.Select(g => $"{g.Name} {g.Levels.Length}").Order(StringComparer.Ordinal));
        Assert.Equal(576, groups.Sum(g => tree.Meshes[tree.Parts[g.Levels[0]].MeshIndex].MeshData.Indices!.Length / 3));
    }

    [Fact]
    public void A_group_of_one_level_is_still_a_group()
    {
        var warnings = new List<string>();
        var groups = Load(Export(GlbLodTests.Lidded(GlbLodTests.Dropping(1, "Lid")))).Parts!.FindLodGroups(warnings);
        Assert.Empty(warnings);
        Assert.Equal([("rover", 2), ("Lid", 1)], groups.Select(g => (g.Name, g.Levels.Length)));
    }

    [Theory]
    [InlineData("a gap in the numbers")]
    [InlineData("a level not at the identity")]
    [InlineData("a collision node in the model file")]
    public void A_broken_copy_is_caught(string how)
    {
        var gltf = ModelRoot.ParseGLB(Export(GlbLodTests.Rover()));
        var level = gltf.LogicalNodes.Single(n => n.Name == "Mast_LOD1");
        if (how.Contains("gap", StringComparison.Ordinal)) level.Name = "Mast_LOD3";
        else if (how.Contains("identity", StringComparison.Ordinal)) level.LocalTransform = Matrix4x4.CreateTranslation(0.1f, 0, 0);
        else
        {
            var (name, mesh) = GlbCollision.Parts(GlbLodTests.Rover().WithCollisionLevel(0, out _)!)[0];
            var written = gltf.CreateMesh(name);
            written.CreatePrimitive().WithVertexAccessor("POSITION", mesh.Vertices.ToArray())
                .WithIndicesAccessor(PrimitiveType.TRIANGLES, [.. Shading.Triangles(mesh).SelectMany(t => new[] { t.A, t.B, t.C }).Select(p => mesh.Vertices.ToList().IndexOf(p))]);
            gltf.DefaultScene.VisualChildren.Single().CreateNode(name).Mesh = written;
        }
        Assert.NotEmpty(Problems(gltf.WriteGLB().ToArray()));
    }

    [Fact]
    public void The_collision_file_gives_the_engine_each_part_by_name_with_the_points_get_parts_reports()
    {
        var model = GlbLodTests.Rover().WithCollisionLevel(0, out _)!;
        var bytes = GlbCollision.Write(GlbCollision.Parts(model), "rover_collision");
        var parsed = Load(bytes);
        Assert.Empty(parsed.Warnings ?? []);
        var tree = parsed.Parts!;
        Assert.Equal(["Cab", "Chassis", "Lamp", "Mast", "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR"],
            tree.Parts.Where(p => p.MeshIndex >= 0).Select(p => p.Name).Order(StringComparer.Ordinal));
        foreach (var (part, mesh) in model.CollisionParts())
        {
            var node = Enumerable.Range(0, tree.Parts.Length).Single(i => tree.Parts[i].Name == part.Name);
            var read = tree.RootSpaceMeshData(node).Vertices.Select(v => v.Position).ToHashSet();
            Assert.Equal(part.Name.StartsWith("Wheel_", StringComparison.Ordinal) ? 16 : 8, read.Count); // set_collision's Output, which get_parts repeats
            Assert.True(read.SetEquals(mesh.LiveVertices.Select(v => mesh.Vertices[v])), part.Name);
        }
        // The whole file, as a MeshCollider takes it: every part's triangles, the instances each their own.
        Assert.Equal(148 + 12, Load(bytes, split: false).MeshData.Indices!.Length / 3);
    }
}
