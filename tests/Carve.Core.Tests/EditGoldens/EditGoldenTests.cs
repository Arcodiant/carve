using System.Text;
using Carve.Core;
using Xunit;

namespace Carve.Core.Tests.EditGoldens;

/// <summary>
/// T-252, the byte guard: every edit's output on the corpus (<see cref="EditGoldenCases"/>) is the Carve file bytes of the
/// edited mesh and its EditResult as text, committed beside this file. <c>CARVE_WRITE_EDIT_GOLDENS=1</c> writes them from
/// the code as it is; otherwise a test compares byte for byte. Rewriting a golden is loosening a check: T-253 and T-254
/// never do, and a golden that must change goes back to the person.
/// </summary>
[Trait("Tier", "unit")]
public class EditGoldenTests
{
    private static readonly string Folder = FindFolder();

    private static string FindFolder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(dir.FullName, "tests", "Carve.Core.Tests", "EditGoldens"))) dir = dir.Parent!;
        return Path.Combine(dir.FullName, "tests", "Carve.Core.Tests", "EditGoldens");
    }

    public static TheoryData<string> Names() => [.. EditGoldenCases.Cases.Keys.Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(Names))]
    public void Edit_output_matches_its_golden(string name)
    {
        var (fixture, run) = EditGoldenCases.Cases[name];
        var outcome = run(fixture.Mesh);
        Assert.True(!name.StartsWith("refuse_", StringComparison.Ordinal) == outcome.Edit.Succeeded, ResultText(outcome));
        Check(Path.Combine(Folder, name + ".result.txt"), Encoding.UTF8.GetBytes(ResultText(outcome)));
        if (outcome.Edit.Succeeded)
        {
            var model = Model.Create([new NamedMesh("mesh", outcome.Edit.Mesh!)], fixture.Skeleton, [], fixture.Materials ?? []);
            Assert.True(model.Model is not null, string.Join("; ", model.Errors));
            Check(Path.Combine(Folder, name + ".carve"), Encoding.UTF8.GetBytes(CarveFile.Write(model.Model!)));
        }
    }

    [Fact]
    public void Every_edit_succeeds_on_two_fixtures_and_no_golden_is_stray()
    {
        var ops = EditGoldenCases.Cases.Keys.Where(n => !n.StartsWith("refuse_", StringComparison.Ordinal)).GroupBy(n => n[..n.IndexOf("__", StringComparison.Ordinal)]);
        Assert.All(ops, g => Assert.True(g.Count() >= 2, g.Key));
        var expected = EditGoldenCases.Cases.Keys.SelectMany(n => new[] { n + ".result.txt", n + ".carve" }).ToHashSet();
        var onDisk = Directory.GetFiles(Folder).Select(f => Path.GetFileName(f)!).Where(n => n.EndsWith(".txt") || n.EndsWith(".carve"));
        Assert.All(onDisk, n => Assert.Contains(n, expected));
    }

    private static string ResultText(EditGoldenCases.Outcome o)
    {
        var e = o.Edit;
        var s = new StringBuilder();
        string Ids(IEnumerable<int> ids) => string.Join(" ", ids);
        s.Append("succeeded: ").Append(e.Succeeded ? "true" : "false").Append('\n');
        s.Append("moved: ").Append(Ids(e.MovedVertices)).Append('\n');
        s.Append("new_vertices: ").Append(Ids(e.NewVertices)).Append('\n');
        s.Append("new_faces: ").Append(Ids(e.NewFaces)).Append('\n');
        s.Append("deleted_vertices: ").Append(Ids(e.Deleted.Vertices)).Append('\n');
        s.Append("deleted_faces: ").Append(Ids(e.Deleted.Faces)).Append('\n');
        foreach (var x in e.Extruded) s.Append($"extruded: face {x.Face} cap {x.Cap} walls [{Ids(x.Walls)}] vertices [{Ids(x.NewVertices)}]\n");
        foreach (var x in e.Split) s.Append($"split: face {x.Face} pieces [{Ids(x.Pieces)}]\n");
        foreach (var x in e.Errors) s.Append($"error: {x.Element}: {x.Message}\n");
        if (o.Extra.Length > 0) s.Append(o.Extra).Append('\n');
        return s.ToString();
    }

    private static void Check(string path, byte[] actual)
    {
        if (Environment.GetEnvironmentVariable("CARVE_WRITE_EDIT_GOLDENS") == "1")
        {
            File.WriteAllBytes(path, actual);
            return;
        }
        Assert.True(File.Exists(path), $"no golden {Path.GetFileName(path)}: write it with CARVE_WRITE_EDIT_GOLDENS=1");
        var golden = File.ReadAllBytes(path);
        if (golden.AsSpan().SequenceEqual(actual)) return;
        var at = 0;
        while (at < golden.Length && at < actual.Length && golden[at] == actual[at]) at++;
        var line = 1 + golden.Take(at).Count(b => b == (byte)'\n');
        string Line(byte[] b) => Encoding.UTF8.GetString(b).Split('\n').ElementAtOrDefault(line - 1) ?? "<end>";
        Assert.Fail($"{Path.GetFileName(path)} differs at byte {at} (line {line}).\n  golden: {Line(golden)}\n  actual: {Line(actual)}");
    }
}
