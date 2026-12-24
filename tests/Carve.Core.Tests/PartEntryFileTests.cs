using System.Numerics;
using Carve.Core;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>
/// M-49, T-403: a part's atlas entry. Carve file version 18's <c>entry</c> after <c>uv_offset</c> round trips bit-exact, a file
/// without one is written as before, the refusals on read, and the override against an entry stored on a face.
/// </summary>
[Trait("Tier", "unit")]
public sealed class PartEntryFileTests
{
    private static readonly string Folder = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "carve-part-entry-file"));
    private static readonly double[] CellA = [0.25, 0.5, 0.5, 0.75];
    private static readonly double[] CellB = [0.5, 0.0, 0.75, 0.25];

    private static PolygonMesh KeyTop(out int[] top)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir.FullName, "samples", "barrel.carve"))) dir = dir.Parent!;
        var read = CarveFile.Read(File.ReadAllText(Path.Combine(dir.FullName, "samples", "key-top.carve")), Folder);
        Assert.True(read.Succeeded, string.Join("; ", read.Errors));
        var mesh = read.Model!.Meshes[0].Mesh;
        top = [.. mesh.Style!.Groups.Single(g => g.Name == "top").Faces];
        return mesh;
    }

    private static Model Keys(string? entry, Vector2? offset = null)
    {
        var mesh = KeyTop(out var top);
        mesh = mesh.WithStyle((mesh.Style ?? FaceStyle.None).WithMaterial(top, "keys"));
        var model = Model.Empty.WithMaterial(new Material("keys")).With("key", mesh);
        return model.WithPart(new Part("k1") { InstanceOf = "key", Entry = entry, UvOffset = offset ?? default, Translation = new Vector3(1, 0, 0) });
    }

    [Fact]
    public void A_part_entry_is_version_18_after_uv_offset_and_reads_back_bit_exact()
    {
        var text = CarveFile.Write(Keys("B", new Vector2(1, -2)), Folder);
        Assert.StartsWith("{\n  \"carve\": 18,\n", text);
        Assert.Contains("\"uv_offset\": [1, -2], \"entry\": \"B\"}", text.Replace("1.0", "1").Replace("-2.0", "-2"));
        var read = CarveFile.Read(text, Folder);
        Assert.Empty(read.Errors);
        Assert.Equal("B", read.Model!.FindPart("k1")!.Entry);
        Assert.Equal(text, CarveFile.Write(read.Model, Folder));
    }

    [Fact]
    public void A_file_without_a_part_entry_is_written_as_before()
    {
        var plain = CarveFile.Write(Keys(null), Folder);
        Assert.DoesNotContain("\"entry\"", plain);
        Assert.DoesNotContain("\"carve\": 18", plain);
        // The break "the entry dropped on save": the two models would write one file.
        Assert.NotEqual(plain, CarveFile.Write(Keys("A"), Folder));
        Assert.Equal(plain, CarveFile.Write(Keys("A").WithPart(Keys("A").FindPart("k1")! with { Entry = null }), Folder));
    }

    [Theory]
    [InlineData("\"entry\": \"B\"}", "\"entry\": \"\"}", "an entry name is empty")]
    [InlineData("\"entry\": \"B\"}", "\"entry\": 3}", "entry")]
    [InlineData("\"uv_offset\": [1, -2]", "\"uv_offset\": [0.5, -2]", "fractional uv_offset")]
    public void Malformed_part_entries_are_refused_naming_where(string was, string now, string why)
    {
        var text = CarveFile.Write(Keys("B", new Vector2(1, -2)), Folder).Replace("1.0", "1").Replace("-2.0", "-2");
        Assert.Contains(was, text);
        var read = CarveFile.Read(text.Replace(was, now), Folder);
        Assert.Null(read.Model);
        Assert.Contains(read.Errors, e => e.Message.Contains(why) || e.Element.Contains("entry"));
    }

    [Fact]
    public void A_version_17_file_does_not_take_a_part_entry()
    {
        var text = CarveFile.Write(Keys("B"), Folder).Replace("\"carve\": 18", "\"carve\": 17");
        var read = CarveFile.Read(text, Folder);
        Assert.Null(read.Model);
        Assert.Contains(read.Errors, e => e.Element.Contains("entry") || e.Message.Contains("entry"));
    }

    [Fact]
    public void The_override_puts_every_material_face_in_the_parts_cell_over_the_entry_stored_on_the_face()
    {
        var mesh = KeyTop(out var top);
        var styled = (mesh.Style ?? FaceStyle.None).WithMaterial(top, "keys").WithEntry(top, "A");
        mesh = mesh.WithStyle(styled);
        double[]? Cell(int f, string e) => e == "A" ? CellA : e == "B" ? CellB : null;
        var stored = FaceEntries.Remapped(mesh, (f, e) => Cell(f, e));
        var overridden = FaceEntries.Remapped(FaceEntries.WithEntryOnMaterialFaces(mesh, "B"), (f, e) => Cell(f, e));
        var box = FaceEntries.Box(mesh.Uvs!, top)!.Value;
        foreach (var f in top)
            for (var i = 0; i < mesh.Uvs!.Of(f)!.Count; i++)
            {
                var p = mesh.Uvs.Of(f)![i];
                Assert.Equal((float)(CellB[0] + (p.X - box.U0) * (CellB[2] - CellB[0]) / (box.U1 - box.U0)), overridden.Uvs!.Of(f)![i].X);
                Assert.NotEqual(stored.Uvs!.Of(f)![i].X, overridden.Uvs.Of(f)![i].X);
            }
        foreach (var f in Enumerable.Range(0, mesh.Faces.Count).Except(top).Where(mesh.Uvs!.IsMapped))
            Assert.Equal(mesh.Uvs.Of(f), overridden.Uvs!.Of(f));
    }
}
