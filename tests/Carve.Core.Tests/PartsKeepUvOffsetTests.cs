using System.Numerics;
using Xunit;
using static Carve.Core.Tests.TestMeshes;

namespace Carve.Core.Tests;

/// <summary>T-289: a part's keep and uv_offset, the run record's placements, and Carve file version 13.</summary>
[Trait("Tier", "unit")]
public class PartsKeepUvOffsetTests
{
    private const string Sha = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private static Model Mapped()
    {
        var mesh = Cube();
        var uvs = MeshUvs.None.WithFace(0, [new(0, 0), new(1, 0), new(1, 1), new(0, 1)]);
        return Model.Of("tile", mesh.WithUvs(uvs));
    }

    [Fact]
    public void Keep_and_a_uv_offset_make_a_part_not_plain_and_a_bad_offset_is_named()
    {
        Assert.False((Part.Of("a") with { Keep = true }).IsPlain);
        Assert.False((Part.Of("a") with { UvOffset = new Vector2(1, 0) }).IsPlain);
        Assert.Equal("uv_offset", Part.Problems(Part.Of("a") with { UvOffset = new Vector2(float.NaN, 0) }).Single().Field);
    }

    [Fact]
    public void A_uv_offset_is_refused_on_an_empty_and_allowed_on_an_owner_and_an_instance()
    {
        var model = Mapped();
        Assert.Equal("uv_offset", model.PartProblems(new Part("empty") { UvOffset = Vector2.One }).Single().Field);
        Assert.Empty(model.PartProblems(Part.Of("tile") with { UvOffset = Vector2.One }));
        Assert.Empty(model.PartProblems(new Part("b") { InstanceOf = "tile", UvOffset = Vector2.One }));
    }

    [Fact]
    public void The_placed_mesh_shifts_the_part_uvs_and_the_stored_mesh_does_not()
    {
        var model = Mapped().WithPart(new Part("b") { InstanceOf = "tile", Translation = Vector3.UnitX, UvOffset = new Vector2(0.5f, 0.25f) });
        var combined = model.Combined!;
        var corners = combined.Uvs!.Of(0)!;
        Assert.Equal(new Vector2(0, 0), corners[0]);
        var second = combined.Uvs.Of(model.OffsetOf("b")!.Value.Faces)!;
        Assert.Equal(new Vector2(0.5f, 0.25f), second[0]);
        Assert.Equal(new Vector2(1.5f, 1.25f), second[2]);
        Assert.Equal(new Vector2(0, 0), model.Find("tile")!.Uvs!.Of(0)![0]);
    }

    [Fact]
    public void A_lone_part_with_an_offset_is_still_shifted()
    {
        var model = Mapped().WithPart(Part.Of("tile") with { UvOffset = Vector2.UnitX });
        Assert.Equal(new Vector2(1, 0), model.Combined!.Uvs!.Of(0)![0]);
    }

    [Fact]
    public void Keep_uv_offset_and_placements_round_trip_as_version_13_and_nothing_else_does()
    {
        var plain = CarveFile.Write(Mapped());
        Assert.DoesNotContain("keep", plain);
        Assert.DoesNotContain("uv_offset", plain);

        var model = Mapped().WithPart(new Part("b") { InstanceOf = "tile", Translation = Vector3.UnitX, Keep = true, UvOffset = new Vector2(1, 0) });
        var text = CarveFile.Write(model);
        Assert.Contains("\"carve\": 13,", text);
        Assert.Contains("\"keep\": true, \"uv_offset\": [1, 0]}", text);
        var read = CarveFile.Read(text);
        Assert.True(read.Succeeded, string.Join("; ", read.Errors));
        Assert.Equal(13, read.Version);
        Assert.Equal(new Vector2(1, 0), read.Model!.FindPart("b")!.UvOffset);
        Assert.True(read.Model.FindPart("b")!.Keep);
        Assert.Equal(text, CarveFile.Write(read.Model));
        Assert.False(CarveFile.Read(text.Replace("\"carve\": 13", "\"carve\": 12")).Succeeded);
    }

    [Fact]
    public void A_run_with_placements_is_version_13_round_trips_and_a_run_without_is_as_before()
    {
        var folder = Path.Combine(Path.GetTempPath(), "carve-t289");
        var model = Mapped().With("m", Cube());
        var script = Path.Combine(folder, "room.carvescript");
        var placements = new GeneratedPlacement[]
        {
            new("win_a", "window", "{\"w\":1}", Sha),
            new("win_b", "window", "{\"w\":1}", Sha, "win_a"),
        };
        var run = new GeneratedRun(script, Sha, [], [new("m", CarveFile.MeshHash(model, "m"))], placements);
        var text = CarveFile.Write(model.WithGenerated([run]), folder);
        Assert.Contains("\"carve\": 13,", text);
        Assert.Contains("\"placements\": [", text);
        var read = CarveFile.Read(text, folder);
        Assert.True(read.Succeeded, string.Join("; ", read.Errors));
        Assert.Equal(placements, read.Model!.Generated[0].Placements);
        Assert.Equal(text, CarveFile.Write(read.Model, folder));

        var without = CarveFile.Write(model.WithGenerated([new GeneratedRun(script, Sha, [], [new("m", CarveFile.MeshHash(model, "m"))])]), folder);
        Assert.Contains("\"carve\": 11,", without);
        Assert.DoesNotContain("placements", without);
        Assert.False(CarveFile.Read(text.Replace("\"carve\": 13", "\"carve\": 11"), folder).Succeeded);
    }

    [Fact]
    public void A_bad_placement_is_refused_by_where_it_is()
    {
        Assert.Throws<ArgumentException>(() => new GeneratedRun(Path.GetFullPath("a"), Sha, [], [], [new("p", "f", "{", Sha)]));
        Assert.Throws<ArgumentException>(() => new GeneratedRun(Path.GetFullPath("a"), Sha, [], [], [new("p", "f", "{}", "abc")]));
        Assert.Throws<ArgumentException>(() => new GeneratedRun(Path.GetFullPath("a"), Sha, [], [], [new("p", "f", "{}", Sha), new("p", "g", "{}", Sha)]));
    }
}
