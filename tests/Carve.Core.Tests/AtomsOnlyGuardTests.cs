using Xunit;

namespace Carve.Core.Tests;

/// <summary>
/// T-254: no edit in <c>Carve.Core</c> builds a mesh or a provenance except through <c>MeshEditor</c>. A file that calls
/// <c>PolygonMesh.Edit</c>, constructs an <c>EditProvenance</c> or calls <c>EditResult.From</c> fails this test unless it is
/// one of the files below.
/// </summary>
[Trait("Tier", "unit")]
public class AtomsOnlyGuardTests
{
    // The atoms, the mesh type itself and the provenance type's own file.
    private static readonly string[] Atoms = ["MeshEditor.cs", "PolygonMesh.cs", "EditProvenance.cs"];

    // Whole meshes, not edits: the file reader (define_mesh's geometry too) and the generators.
    private static readonly string[] WholeMeshes = ["CarveFile.cs", "Primitives.cs", "Prism.cs", "Sweep.cs", "Wall.cs"];

    internal static IEnumerable<string> Offenders(string coreDir, string? plant = null)
    {
        foreach (var path in Directory.EnumerateFiles(coreDir, "*.cs", SearchOption.AllDirectories))
        {
            if (path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") || path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")) continue;
            var name = Path.GetFileName(path);
            var code = File.ReadAllLines(path).Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)).ToList();
            if (plant is not null && name == "Bridge.cs") code.Add(plant);
            var text = string.Join('\n', code);
            if (!Atoms.Contains(name) && (text.Contains(".Edit(", StringComparison.Ordinal)
                    || text.Contains("new EditProvenance", StringComparison.Ordinal) || text.Contains("EditResult.From(", StringComparison.Ordinal)))
                yield return name;
            else if (!Atoms.Contains(name) && !WholeMeshes.Contains(name) && text.Contains("PolygonMesh.Create(", StringComparison.Ordinal))
                yield return name;
        }
    }

    private static string CoreDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir.FullName, "src", "Carve.Core", "MeshEditor.cs"))) dir = dir.Parent!;
        return Path.Combine(dir.FullName, "src", "Carve.Core");
    }

    [Fact]
    public void No_edit_builds_a_mesh_or_a_provenance_but_through_the_editor() =>
        Assert.Empty(Offenders(CoreDir()));

    [Theory]
    [InlineData("var r = mesh.Edit(deletedFaces: [0]);")]
    [InlineData("var p = new EditProvenance();")]
    [InlineData("var e = EditResult.From(mesh, r, [], [], [], []);")]
    [InlineData("var m = PolygonMesh.Create(v, f);")]
    public void The_guard_sees_a_planted_call(string call) =>
        Assert.Equal(["Bridge.cs"], Offenders(CoreDir(), call));
}
