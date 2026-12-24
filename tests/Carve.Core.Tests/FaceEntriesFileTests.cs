using System.Numerics;
using Carve.Core;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>
/// M-49, T-402: faces pointed at an atlas entry. The remap's numbers on samples/key-top.carve's dished, tessellated
/// <c>top</c> group (many faces, one box), Carve file version 18's <c>face_entries</c> round trip, a file without entries
/// written as before, and the refusals on read. Every committed sample rewriting byte for byte is
/// <c>MorphTargetFileTests.Every_committed_file_rereads_and_rewrites_equal</c>'s.
/// </summary>
[Trait("Tier", "unit")]
public sealed class FaceEntriesFileTests
{
    private static readonly string Folder = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "carve-face-entries-file"));
    private static readonly double[] Cell = [0.25, 0.5, 0.5, 0.75];

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir.FullName, "samples", "barrel.carve"))) dir = dir.Parent!;
        return dir.FullName;
    }

    private static PolygonMesh KeyTop(out int[] top)
    {
        var read = CarveFile.Read(File.ReadAllText(Path.Combine(RepoRoot(), "samples", "key-top.carve")), Folder);
        Assert.True(read.Succeeded, string.Join("; ", read.Errors));
        var mesh = read.Model!.Meshes[0].Mesh;
        top = [.. mesh.Style!.Groups.Single(g => g.Name == "top").Faces];
        return mesh;
    }

    private static PolygonMesh WithEntries(PolygonMesh mesh, params (int[] Faces, string Entry)[] entries)
    {
        var style = mesh.Style ?? FaceStyle.None;
        foreach (var (faces, entry) in entries) style = style.WithEntry(faces, entry);
        return mesh.WithStyle(style);
    }

    [Fact]
    public void The_key_tops_top_faces_are_boxed_together_and_mapped_onto_the_cell_and_no_other_face_moves()
    {
        var mesh = WithEntries(KeyTop(out var top), (top, "A"));
        Assert.True(top.Length > 100, $"{top.Length} top faces");
        var box = FaceEntries.Box(mesh.Uvs!, top)!.Value;
        Assert.True(box.U1 > box.U0 && box.V1 > box.V0);
        var drawn = FaceEntries.Remapped(mesh, (_, e) => e == "A" ? Cell : null);

        double su = (Cell[2] - Cell[0]) / (box.U1 - box.U0), sv = (Cell[3] - Cell[1]) / (box.V1 - box.V0);
        foreach (var f in top)
        {
            var stored = mesh.Uvs!.Of(f)!;
            var shown = drawn.Uvs!.Of(f)!;
            for (var i = 0; i < stored.Count; i++)
            {
                Assert.Equal((float)(Cell[0] + (stored[i].X - box.U0) * su), shown[i].X);
                Assert.Equal((float)(Cell[1] + (stored[i].Y - box.V0) * sv), shown[i].Y);
            }
        }
        // The whole group fills the cell: its box lands on the cell's corners (no rotation, no mirror).
        var after = FaceEntries.Box(drawn.Uvs!, top)!.Value;
        Assert.Equal(Cell[0], after.U0, 6); Assert.Equal(Cell[1], after.V0, 6);
        Assert.Equal(Cell[2], after.U1, 6); Assert.Equal(Cell[3], after.V1, 6);
        // The break "the remap applied to every face": every face outside the group keeps its stored UVs exactly.
        foreach (var f in mesh.LiveFaces.Except(top).Where(mesh.Uvs!.IsMapped))
            Assert.Equal(mesh.Uvs!.Of(f)!, drawn.Uvs!.Of(f)!);
        // The stored UVs never change.
        Assert.NotEqual(mesh.Uvs!.Of(top[0])!, drawn.Uvs!.Of(top[0])!);
        Assert.Equal(KeyTop(out _).Uvs!.Of(top[0])!, mesh.Uvs!.Of(top[0])!);
    }

    [Fact]
    public void An_entry_with_no_cell_draws_its_faces_with_their_own_uvs()
    {
        var mesh = WithEntries(KeyTop(out var top), (top, "GONE"));
        Assert.Same(mesh.Uvs, FaceEntries.Remapped(mesh, (_, _) => null).Uvs);
    }

    [Fact]
    public void Two_entries_on_one_mesh_are_boxed_apart()
    {
        var mesh = WithEntries(KeyTop(out var top), (top[..10], "A"), (top[10..], "B"));
        double[] other = [0.5, 0, 0.75, 0.25];
        var drawn = FaceEntries.Remapped(mesh, (_, e) => e == "A" ? Cell : other);
        var a = FaceEntries.Box(drawn.Uvs!, top[..10])!.Value;
        var b = FaceEntries.Box(drawn.Uvs!, top[10..])!.Value;
        Assert.Equal(Cell[0], a.U0, 6); Assert.Equal(Cell[3], a.V1, 6);
        Assert.Equal(other[0], b.U0, 6); Assert.Equal(other[3], b.V1, 6);
    }

    private static Model Model18(out PolygonMesh mesh)
    {
        mesh = WithEntries(KeyTop(out var top), (top[..10], "PGU"), (top[10..], "A"));
        return Model.Of("Key top", mesh);
    }

    [Fact]
    public void Entries_are_version_18_after_face_masks_and_read_back_bit_exact()
    {
        var model = Model18(out var mesh);
        var text = CarveFile.Write(model, Folder);
        Assert.StartsWith("{\n  \"carve\": 18,\n", text);
        Assert.Contains("\"face_entries\": {\n        \"A\": [", text);
        Assert.True(text.IndexOf("\"A\": [", StringComparison.Ordinal) < text.IndexOf("\"PGU\": [", StringComparison.Ordinal), "entries in ordinal order");
        Assert.True(text.IndexOf("\"groups\"", StringComparison.Ordinal) < text.IndexOf("\"face_entries\"", StringComparison.Ordinal));
        var read = CarveFile.Read(text, Folder);
        Assert.Empty(read.Errors);
        Assert.Equal(CarveFile.FaceEntriesVersion, read.Version);
        Assert.Equal(mesh.Style!.Entries, read.Model!.Meshes[0].Mesh.Style!.Entries);
        Assert.Equal(text, CarveFile.Write(read.Model, Folder));
    }

    [Fact]
    public void A_file_without_entries_is_written_as_before_and_the_entries_are_what_differs()
    {
        var plain = Model.Of("Key top", KeyTop(out var top));
        var text = CarveFile.Write(plain, Folder);
        Assert.DoesNotContain("face_entries", text);
        Assert.StartsWith("{\n  \"carve\": 5,\n", text);
        // Cleared entries write the plain file byte for byte.
        var withA = WithEntries(KeyTop(out _), (top, "A"));
        Assert.Equal(text, CarveFile.Write(Model.Of("Key top", withA.WithStyle(withA.Style!.WithEntry(top, null))), Folder));
        // The break "the entry dropped on save": a writer that drops it makes the two models one file.
        Assert.NotEqual(text, CarveFile.Write(Model18(out _), Folder));
    }

    [Theory]
    [InlineData("\"face_entries\": {}", "is empty")]
    [InlineData("\"face_entries\": [1]", "not an object")]
    [InlineData("\"face_entries\": {\"\": [3]}", "name is empty")]
    [InlineData("\"face_entries\": {\"A\": [3], \"B\": [3]}", "earlier")]
    [InlineData("\"face_entries\": {\"A\": []}", "nothing shows the entry")]
    public void Malformed_entries_are_refused_naming_where(string given, string why)
    {
        var text = CarveFile.Write(Model18(out _), Folder);
        var start = text.IndexOf("\"face_entries\": {", StringComparison.Ordinal);
        var end = text.IndexOf("},", start, StringComparison.Ordinal) + 1;
        var read = CarveFile.Read(text[..start] + given + text[end..], Folder);
        Assert.Null(read.Model);
        Assert.Contains(read.Errors, e => e.Message.Contains(why) && e.Element.Contains("face_entries"));
    }

    [Theory]
    [InlineData(17)]
    [InlineData(5)]
    public void A_version_17_or_earlier_file_does_not_take_entries(int version)
    {
        var text = CarveFile.Write(Model18(out _), Folder).Replace("\"carve\": 18", $"\"carve\": {version}");
        var read = CarveFile.Read(text, Folder);
        Assert.Null(read.Model);
        Assert.Contains(read.Errors, e => e.Element.Contains("face_entries") || e.Message.Contains("face_entries"));
    }
}
