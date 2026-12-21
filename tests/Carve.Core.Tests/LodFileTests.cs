using Carve.Rover;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>T-327: LODs and the collision level in the Carve file (version 16): the round trip, every refusal by its field, and every other file as before.</summary>
[Trait("Tier", "unit")]
public class LodFileTests
{
    private const string Lods = """
          "lods": [
            {"lod": 0, "budget": 1500},
            {"lod": 1, "budget": 700, "cuts": [{"part": "Axle_F", "level": 1}, {"part": "Gone", "level": 1}]},
            {"lod": 2, "cuts": [{"depth": 0, "level": 0}, {"part": "Lamp", "drop": true}, {"depth": 3, "drop": true}]},
            {"lod": 3}
          ],
          "collision": {"level": 0},

        """;

    private static readonly Model Full = RoverSpec.Build()
        .WithLods([
            new(0) { Budget = 1500 },
            new(1) { Budget = 700, Cuts = [new() { Part = "Axle_F", Level = 1 }, new() { Part = "Gone", Level = 1 }] },
            new(2) { Cuts = [new() { Depth = 0, Level = 0 }, new() { Part = "Lamp", Drop = true }, new() { Depth = 3, Drop = true }] },
            new(3),
        ])
        .WithCollisionLevel(0, out _)!;

    private static readonly string Text = CarveFile.Write(Full);

    [Fact]
    public void Lods_and_the_collision_level_come_back_as_they_were()
    {
        Assert.StartsWith("{\n  \"carve\": 16,\n", Text);
        Assert.Contains("\n" + Lods.ReplaceLineEndings("\n") + "  \"generated\": [", Text);
        var read = CarveFile.Read(Text);
        Assert.True(read.Succeeded, string.Join("\n", read.Errors));
        Assert.Equal(CarveFile.LodsVersion, read.Version);
        Assert.Equal(0, read.Model!.CollisionLevel);
        Assert.Equal([0, 1, 2, 3], read.Model.Lods.Select(l => l.Number));
        for (var i = 0; i < Full.Lods.Count; i++)
        {
            Assert.Equal(Full.Lods[i].Budget, read.Model.Lods[i].Budget);
            Assert.Equal(Full.Lods[i].Cuts, read.Model.Lods[i].Cuts);
        }
        Assert.Equal(Text, CarveFile.Write(read.Model));
        // The rest of the model, by the bits its text holds.
        Assert.Equal(CarveFile.Write(RoverSpec.Build()), CarveFile.Write(Bare(read.Model)));
    }

    /// <summary>Only what the model has is written, and a version 16 file with neither key, or with the keys elsewhere, is read.</summary>
    [Fact]
    public void Each_key_is_written_only_when_the_model_has_it()
    {
        var collision = CarveFile.Write(Bare(Full).WithCollisionLevel(2, out _)!);
        Assert.Contains("\"carve\": 16", collision);
        Assert.Contains("  \"collision\": {\"level\": 2},\n", collision);
        Assert.DoesNotContain("\"lods\"", collision);
        Assert.Equal(2, CarveFile.Read(collision).Model!.CollisionLevel);

        var lods = CarveFile.Write(Full.WithCollisionLevel(null, out _)!);
        Assert.DoesNotContain("\"collision\"", lods);
        Assert.Null(CarveFile.Read(lods).Model!.CollisionLevel);

        var neither = CarveFile.Read(Text.Replace(Lods.ReplaceLineEndings("\n"), ""));
        Assert.True(neither.Succeeded);
        Assert.Empty(neither.Model!.Lods);
        Assert.Equal(CarveFile.Write(RoverSpec.Build()), CarveFile.Write(neither.Model));
    }

    /// <summary>Version 16 is the shape of 15 and 14, so a model with a layer and a relationship too keeps all three.</summary>
    [Fact]
    public void Layers_and_relationships_come_back_beside_lods()
    {
        var model = Model.Of("A", TestMeshes.Cube()).With("B", TestMeshes.Cube()).WithMaterial(new Material("m"));
        model = model.WithLayer("m", new MaterialLayer("dirt", new LayerMask(Group: "g"), new LayerChannel("#101010")), null, null, out var problem)!;
        Assert.Null(problem);
        model = model.WithRelationships([new Relationship("gap", RelationshipKind.ClearOf, "A", "B", null, null, null, 0.01, 0.001)])
            .WithLod(new Lod(1) { Cuts = [new() { Part = "B", Drop = true }] });
        var text = CarveFile.Write(model, Path.GetTempPath());
        var read = CarveFile.Read(text, Path.GetTempPath());
        Assert.True(read.Succeeded, string.Join("\n", read.Errors));
        Assert.Equal(CarveFile.LodsVersion, read.Version);
        Assert.Single(read.Model!.Materials[0].Layers);
        Assert.Single(read.Model.Relationships);
        Assert.Single(read.Model.Lods);
        Assert.Equal(text, CarveFile.Write(read.Model, Path.GetTempPath()));
    }

    [Fact]
    public void Opening_one_mesh_takes_no_lods_and_no_collision_level()
    {
        var read = CarveFile.Read(Text, null, "Chassis");
        Assert.True(read.Succeeded, string.Join("\n", read.Errors));
        Assert.Empty(read.Model!.Lods);
        Assert.Null(read.Model.CollisionLevel);
    }

    [Theory]
    [InlineData("{\"lod\": 3}", "{\"lod\": -1}", "lods[3].lod")]
    [InlineData("\"lod\": 0,", "", "lods[0].lod")]
    [InlineData("\"lod\": 0,", "\"lod\": \"0\",", "lods[0].lod")]
    [InlineData("{\"lod\": 3}", "{\"lod\": 4}", "lods[3].lod")]
    [InlineData("\"budget\": 1500", "\"budget\": 0", "lods[0].budget")]
    [InlineData("\"budget\": 1500", "\"budget\": 1.5", "lods[0].budget")]
    [InlineData("\"budget\": 1500", "\"budgets\": 1500", "lods[0].budgets")]
    [InlineData("\"budget\": 1500", "\"cuts\": [{\"depth\": 0, \"level\": 0}]", "lods[0].cuts")]
    [InlineData("{\"lod\": 3}", "{\"lod\": 3, \"cuts\": {}}", "lods[3].cuts")]
    [InlineData("{\"lod\": 3}", "3", "lods[3]")]
    [InlineData("\"part\": \"Axle_F\"", "\"part\": 7", "lods[1].cuts[0].part")]
    [InlineData("\"part\": \"Axle_F\"", "\"part\": \"\"", "lods[1].cuts[0].part")]
    [InlineData("\"part\": \"Axle_F\", ", "", "lods[1].cuts[0]")]
    [InlineData("\"part\": \"Axle_F\"", "\"part\": \"Axle_F\", \"depth\": 1", "lods[1].cuts[0].depth")]
    [InlineData("\"part\": \"Axle_F\"", "\"name\": \"Axle_F\"", "lods[1].cuts[0].name")]
    [InlineData("\"depth\": 0", "\"depth\": -1", "lods[2].cuts[0].depth")]
    [InlineData("\"depth\": 0, \"level\": 0", "\"depth\": 0, \"level\": -1", "lods[2].cuts[0].level")]
    [InlineData("\"depth\": 0, \"level\": 0", "\"depth\": 0, \"level\": null", "lods[2].cuts[0].level")]
    [InlineData("\"depth\": 0, \"level\": 0", "\"depth\": 0", "lods[2].cuts[0]")]
    [InlineData("\"part\": \"Lamp\", \"drop\": true", "\"part\": \"Lamp\", \"drop\": true, \"level\": 0", "lods[2].cuts[1].drop")]
    [InlineData("\"part\": \"Lamp\", \"drop\": true", "\"part\": \"Lamp\", \"drop\": false", "lods[2].cuts[1].drop")]
    [InlineData("\"collision\": {\"level\": 0}", "\"collision\": {\"level\": -1}", "collision.level")]
    [InlineData("\"collision\": {\"level\": 0}", "\"collision\": {}", "collision.level")]
    [InlineData("\"collision\": {\"level\": 0}", "\"collision\": {\"level\": 0, \"part\": \"Cab\"}", "collision.part")]
    [InlineData("\"collision\": {\"level\": 0}", "\"collision\": 0", "collision")]
    public void A_bad_lod_or_collision_is_refused_by_its_field(string from, string to, string at)
    {
        Assert.Contains(from, Text);
        var read = CarveFile.Read(Text.Replace(from, to, StringComparison.Ordinal));
        Assert.False(read.Succeeded);
        Assert.Equal([at], read.Errors.Select(e => e.Element).Distinct());
    }

    [Fact]
    public void A_hand_written_file_with_a_bad_cut_is_refused_naming_the_field()
    {
        var read = CarveFile.Read("""
            {
              "carve": 16,
              "collision": {"level": 0},
              "lods": [{"lod": 1, "cuts": [{"part": "Tri", "level": 0}, {"part": "Tri", "depth": 0, "level": 0}]}],
              "meshes": [{"name": "Tri", "vertices": [[0, 0, 0], [1, 0, 0], [0, 1, 0]], "faces": [[0, 1, 2]]}],
              "parts": [{"name": "Tri", "parent": null, "translation": [0, 0, 0], "rotation": [0, 0, 0, 1], "scale": [1, 1, 1]}],
              "relationships": [],
              "generated": []
            }
            """);
        var error = Assert.Single(read.Errors);
        Assert.Equal("lods[0].cuts[1].depth", error.Element);
        Assert.Equal("a cut takes part or depth, not both", error.Message);
    }

    [Fact]
    public void An_earlier_version_takes_neither_key()
    {
        var read = CarveFile.Read(Text.Replace("\"carve\": 16", "\"carve\": 15"));
        Assert.Equal(["lods", "collision"], read.Errors.Select(e => e.Element));
    }

    /// <summary>Every committed sample, in every folder: read, it writes back byte for byte (the hand-minified inputs: what the writer gives them does).</summary>
    [Fact]
    public void Every_committed_sample_writes_back_byte_for_byte()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "Carve.slnx"))) root = Path.GetDirectoryName(root)!;
        var paths = Directory.GetFiles(Path.Combine(root, "samples"), "*.carve", SearchOption.AllDirectories);
        Assert.Contains(paths, p => Path.GetFileName(p) == "slabs.carve");
        foreach (var path in paths)
        {
            var folder = Path.GetDirectoryName(path)!;
            var text = File.ReadAllText(path).ReplaceLineEndings("\n");
            var read = CarveFile.Read(text, folder);
            Assert.True(read.Succeeded, path + "\n" + string.Join("\n", read.Errors));
            // rover-lods.carve (T-331) is the one sample that holds LODs and a collision level.
            var lods = Path.GetFileName(path) == "rover-lods.carve";
            Assert.Equal(lods ? 3 : 0, read.Model!.Lods.Count);
            Assert.Equal((int?)(lods ? 0 : null), read.Model.CollisionLevel);
            var written = CarveFile.Write(read.Model, folder);
            if (GeneratedFileTests.HandWritten.Contains(Path.GetFileName(path))) text = CarveFile.Write(CarveFile.Read(written, folder).Model!, folder);
            Assert.True(text == written, path);
        }
    }

    /// <summary>The model without its LODs and its collision level.</summary>
    private static Model Bare(Model model) => model.WithLods([]).WithCollisionLevel(null, out _)!;
}
