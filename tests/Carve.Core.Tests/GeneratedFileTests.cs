using System.Numerics;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>
/// T-244's record of generated meshes: <see cref="Model.Generated"/>, the content hash <see cref="CarveFile.MeshHash"/>,
/// and Carve file version 11 (version 10 with a top-level <c>generated</c> after <c>parts</c>), written only when the
/// record is not empty and read back bit-exact; every other model is written as before.
/// </summary>
[Trait("Tier", "unit")]
public class GeneratedFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "carve-generated-" + Guid.NewGuid().ToString("N"));

    public GeneratedFileTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
        GC.SuppressFinalize(this);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir.FullName, "samples", "barrel.carve"))) dir = dir.Parent!;
        return dir.FullName;
    }

    private const string Sha = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    /// <summary>Two runs: stairs in the file's own folder's <c>scripts</c>, a rail one folder up; the landing is hand-made.</summary>
    private Model TwoRuns()
    {
        var model = Model.Of("step0", TestMeshes.Cube()).With("step1", PartTreeSample.Big()).With("landing", TestMeshes.Cube()).With("rail", TestMeshes.Cube());
        var stairs = new GeneratedRun(Path.Combine(_folder, "scripts", "stairs.carvescript"), Sha,
            [new("steps", 2.0), new("rise", 0.18), new("label", "oak \"A\""), new("open", true)],
            [new("step0", CarveFile.MeshHash(model, "step0")), new("step1", CarveFile.MeshHash(model, "step1"))]);
        var rail = new GeneratedRun(Path.Combine(Path.GetDirectoryName(_folder)!, "rail.carvescript"), Sha.Replace('0', 'f'), [],
            [new("rail", CarveFile.MeshHash(model, "rail")), new("gone", CarveFile.MeshHash(model, "rail"))]);
        return model.WithGenerated([stairs, rail]);
    }

    [Fact]
    public void A_model_with_two_runs_is_written_as_version_11_and_round_trips_byte_for_byte()
    {
        var model = TwoRuns();
        var text = CarveFile.Write(model, _folder);
        Assert.StartsWith("{\n  \"carve\": 11,\n", text);
        var hash = CarveFile.MeshHash(model, "step0");
        Assert.Contains($$"""
              ],
              "generated": [
                {
                  "script": "scripts/stairs.carvescript",
                  "sha256": "{{Sha}}",
                  "params": {"steps": 2, "rise": 0.18, "label": "oak \"A\"", "open": true},
                  "meshes": [
                    {"name": "step0", "hash": "{{hash}}"},
                    {"name": "step1", "hash": "{{CarveFile.MeshHash(model, "step1")}}"}
                  ]
                },
                {
                  "script": "../rail.carvescript",
            """.ReplaceLineEndings("\n"), text);
        Assert.Contains("      \"params\": {},\n", text);
        Assert.Contains("  ],\n  \"skeleton\": null,\n", text);

        var read = CarveFile.Read(text, _folder);
        Assert.True(read.Succeeded, string.Join("\n", read.Errors));
        Assert.Equal(11, read.Version);
        Assert.Equal(model.Generated, read.Model!.Generated);
        Assert.Equal(2.0, read.Model.Generated[0].Params[0].Value);
        // The run naming a mesh the file does not hold ("gone") is kept.
        Assert.Equal(["rail", "gone"], read.Model.Generated[1].Meshes.Select(m => m.Name));
        Assert.Equal(text, CarveFile.Write(read.Model, _folder));
    }

    [Fact]
    public void The_record_is_kept_by_every_change_to_the_model()
    {
        var model = TwoRuns();
        var changed = model.With("step0", PartTreeSample.Big()).WithMaterial(new Material("iron")).WithLevel("step1", 0)
            .WithClips([]).WithPart(model.FindPart("landing")! with { Translation = new(1, 0, 0) });
        Assert.Same(model.Generated[0], changed.Generated[0]);
        Assert.Equal(2, changed.Generated.Count);
        Assert.Empty(Model.Of("box", TestMeshes.Cube()).Generated);
    }

    [Fact]
    public void A_parameter_or_run_that_is_not_the_records_shape_is_refused()
    {
        Assert.Throws<ArgumentException>(() => new GeneratedParam("n", 1));
        Assert.Throws<ArgumentException>(() => new GeneratedParam("n", double.NaN));
        Assert.Throws<ArgumentException>(() => new GeneratedParam("", 1.0));
        Assert.Throws<ArgumentException>(() => new GeneratedRun("scripts/a.carvescript", Sha, [], []));
        Assert.Throws<ArgumentException>(() => new GeneratedRun(Path.Combine(_folder, "a"), Sha.ToUpperInvariant(), [], []));
        Assert.Throws<ArgumentException>(() => new GeneratedRun(Path.Combine(_folder, "a"), Sha, [new("x", 1.0), new("x", 2.0)], []));
        Assert.Throws<ArgumentException>(() => new GeneratedRun(Path.Combine(_folder, "a"), Sha, [], [new("m", Sha), new("m", Sha)]));
        Assert.Throws<ArgumentException>(() => new GeneratedRun(Path.Combine(_folder, "a"), Sha, [], [new("m", "abc")]));
        Assert.Throws<ArgumentException>(() => CarveFile.Write(TwoRuns()));
    }

    [Fact]
    public void A_script_on_another_root_is_written_absolute_and_read_back()
    {
        var root = Path.GetPathRoot(_folder)!;
        var other = OperatingSystem.IsWindows() ? (root.StartsWith("Q", StringComparison.OrdinalIgnoreCase) ? "R:\\" : "Q:\\") : null;
        if (other is null) return;
        var script = other + Path.Combine("scripts", "far.carvescript");
        var model = Model.Of("m", TestMeshes.Cube());
        model = model.WithGenerated([new GeneratedRun(script, Sha, [], [new("m", CarveFile.MeshHash(model, "m"))])]);
        var text = CarveFile.Write(model, _folder);
        Assert.Contains($"\"script\": {System.Text.Json.JsonSerializer.Serialize(script)},", text);
        var read = CarveFile.Read(text, _folder);
        Assert.True(read.Succeeded, string.Join("\n", read.Errors));
        Assert.Equal(script, read.Model!.Generated[0].Script);
        Assert.Equal(text, CarveFile.Write(read.Model, _folder));
    }

    // ---- The content hash ------------------------------------------------------------------------------------------

    [Fact]
    public void The_hash_changes_on_each_kind_of_change_and_stays_put_on_a_no_op()
    {
        var cube = TestMeshes.Cube();
        var model = Model.Of("box", cube).With("other", TestMeshes.Cube());
        var before = CarveFile.MeshHash(model, "box");
        Assert.Matches("^[0-9a-f]{64}$", before);

        // No-ops: the same mesh again, another mesh changed, a material defined, a record added, a clip list set.
        Assert.Equal(before, CarveFile.MeshHash(model.With("box", TestMeshes.Cube()), "box"));
        Assert.Equal(before, CarveFile.MeshHash(model.With("other", PartTreeSample.Big()), "box"));
        Assert.Equal(before, CarveFile.MeshHash(model.WithMaterial(new Material("iron")), "box"));
        Assert.Equal(before, CarveFile.MeshHash(model.WithGenerated([new GeneratedRun(Path.Combine(_folder, "s"), Sha, [], [])]), "box"));
        Assert.Equal(before, CarveFile.MeshHash(Model.Of("box", cube), "box"));

        var moved = cube.Vertices.ToArray();
        moved[0] += new Vector3(0, 0, 1e-6f);
        var holed = TestMeshes.Dais();
        var at = holed.Faces.ToList().FindIndex(f => f.HasHoles);
        var unholed = PolygonMesh.Create(holed.Vertices, holed.Faces.Select((f, i) => i == at ? new Face(f.Loop) : f)).Mesh!
            .WithShade(holed.Shade).WithStyle(holed.Style);
        var withIron = model.WithMaterial(new Material("iron"));
        var (skeleton, _) = Skeleton.Create([new BoneSpec("root", null, Vector3.Zero, Quaternion.Identity), new BoneSpec("tip", "root", Vector3.UnitY, Quaternion.Identity)]);
        var rigged = model.WithSkeleton(skeleton!);
        var weighted = rigged.With("box", cube.WithWeights(VertexWeights.Of([KeyValuePair.Create(0, new[] { new Influence(0, 1.0) })])));
        var reweighted = rigged.With("box", cube.WithWeights(VertexWeights.Of([KeyValuePair.Create(0, new[] { new Influence(1, 1.0) })])));

        var changes = new (string Kind, Model Model)[]
        {
            ("position", model.With("box", cube.WithVertices(moved))),
            ("face", model.With("box", TestMeshes.Make(TestMeshes.CubeVertices, TestMeshes.CubeFaces.Select(f => f.Reverse().ToArray())))),
            ("tombstone", model.With("box", PolygonMesh.Create([.. cube.Vertices, Vector3.Zero], cube.Faces, [8]).Mesh!)),
            ("shading", model.With("box", cube.WithShade(MeshShade.Flat.WithMode(ShadingMode.Smooth)))),
            ("hard edge", model.With("box", cube.WithShade(MeshShade.Flat.WithEdges([(0, 1)], true)))),
            ("uv", model.With("box", cube.WithUvs(MeshUvs.None.WithFace(0, [new(0, 0), new(1, 0), new(1, 1), new(0, 1)])))),
            ("seam", model.With("box", cube.WithUvs(MeshUvs.None.WithSeams([(0, 1)], true)))),
            ("colour", model.With("box", cube.WithStyle(FaceStyle.None.WithColour([0], "#ff0000")))),
            ("group", model.With("box", cube.WithStyle(FaceStyle.None.WithGroup("top", [0])))),
            ("material", withIron.With("box", cube.WithStyle(FaceStyle.None.WithMaterial([0], "iron")))),
            ("target", model.With("box", cube.WithTargets(PartTreeSample.Bulge()))),
            ("level", model.WithLevel("box", 0)),
            ("weight", weighted),
        };
        foreach (var (kind, changed) in changes)
            Assert.True(before != CarveFile.MeshHash(changed, "box"), $"the hash did not change on a {kind} change");
        Assert.NotEqual(CarveFile.MeshHash(weighted, "box"), CarveFile.MeshHash(reweighted, "box"));
        Assert.NotEqual(CarveFile.MeshHash(Model.Of("d", holed), "d"), CarveFile.MeshHash(Model.Of("d", unholed), "d"));
        Assert.Throws<ArgumentException>(() => CarveFile.MeshHash(model, "nope"));
    }

    [Fact]
    public void The_hash_is_the_same_whatever_version_the_file_is_written_in()
    {
        // The plain cube alone is a version 2 file, beside a graph slot a version 10 one; its own text, and hash, are the same.
        var plain = Model.Of("box", TestMeshes.Cube());
        var graphed = plain.WithMaterial(new Material("g", BaseColourTexture: new MaterialGraph(Path.Combine(_folder, "g.texgraph"), "base_colour", 64)));
        Assert.Equal(CarveFile.MeshHash(plain, "box"), CarveFile.MeshHash(graphed, "box"));
    }

    // ---- Older files and every model without a record, as before -----------------------------------------------------

    // rover-related.carve (T-339) is a version 14 file with relationships, held by content by RelationsTests;
    // rover-lods.carve (T-331) is a version 16 file with LODs and a collision level, held by LodFileTests.
    public static TheoryData<string> Samples() =>
        [.. Directory.GetFiles(Path.Combine(RepoRoot(), "samples"), "*.carve").Select(f => Path.GetFileName(f)!).Where(n => n is not ("stairs.carve" or "stone-room.carve" or "terminal-parts.carve" or "rover-related.carve" or "crate-layered.carve" or "rover-lods.carve" or "labels.carve")).Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(Samples))]
    public void Every_committed_sample_reads_with_an_empty_record_and_writes_back_byte_for_byte(string sample)
    {
        var path = Path.Combine(RepoRoot(), "samples", sample);
        var folder = Path.GetDirectoryName(path)!;
        var text = File.ReadAllText(path).ReplaceLineEndings("\n");
        var read = CarveFile.Read(text, folder);
        Assert.True(read.Succeeded, string.Join("\n", read.Errors));
        Assert.InRange(read.Version, 2, 10);
        Assert.Empty(read.Model!.Generated);
        // Four samples are hand-minified inputs, not the writer's text: what the writer gives them must round-trip instead.
        var written = CarveFile.Write(read.Model, folder);
        if (HandWritten.Contains(sample)) Assert.Equal(written, CarveFile.Write(CarveFile.Read(written, folder).Model!, folder));
        else Assert.Equal(text, written);
        Assert.Equal(written, CarveFile.Write(read.Model.WithGenerated([]), folder));
    }

    /// <summary>T-248: stairs.carve is a version 11 file that holds its script's record, so it is the one sample read with a record and written back as it is.</summary>
    [Fact]
    public void The_stairs_sample_reads_with_its_record_and_writes_back_byte_for_byte()
    {
        var folder = Path.Combine(RepoRoot(), "samples");
        var text = File.ReadAllText(Path.Combine(folder, "stairs.carve")).ReplaceLineEndings("\n");
        var read = CarveFile.Read(text, folder);
        Assert.True(read.Succeeded, string.Join("\n", read.Errors));
        Assert.Equal(11, read.Version);
        Assert.NotEmpty(read.Model!.Generated);
        Assert.Equal(text, CarveFile.Write(read.Model, folder));
    }

    /// <summary>T-293: stone-room.carve is a version 13 file with its script's placements, read with a record and written back as it is.</summary>
    [Fact]
    public void The_stone_room_sample_reads_with_its_record_and_writes_back_byte_for_byte()
    {
        var folder = Path.Combine(RepoRoot(), "samples");
        var text = File.ReadAllText(Path.Combine(folder, "stone-room.carve")).ReplaceLineEndings("\n");
        var read = CarveFile.Read(text, folder);
        Assert.True(read.Succeeded, string.Join("\n", read.Errors));
        Assert.Equal(13, read.Version);
        Assert.NotEmpty(read.Model!.Generated.Single().Placements);
        Assert.Equal(text, CarveFile.Write(read.Model, folder));
    }

    /// <summary>T-353: terminal-parts.carve is a version 13 file packed by pack_uvs, read and written back as it is.</summary>
    [Fact]
    public void The_terminal_sample_reads_and_writes_back_byte_for_byte()
    {
        var folder = Path.Combine(RepoRoot(), "samples");
        var text = File.ReadAllText(Path.Combine(folder, "terminal-parts.carve")).ReplaceLineEndings("\n");
        var read = CarveFile.Read(text, folder);
        Assert.True(read.Succeeded, string.Join("\n", read.Errors));
        Assert.Equal(13, read.Version);
        Assert.Equal(text, CarveFile.Write(read.Model!, folder));
    }

    internal static readonly HashSet<string> HandWritten = ["arms-cage.carve", "cutter-src.carve", "scanner-src.carve", "toolkit-src.carve"];

    [Fact]
    public void The_version_10_fixture_reads_with_an_empty_record_and_writes_back_byte_for_byte()
    {
        var path = Path.Combine(RepoRoot(), "tests", "Carve.Core.Tests", "Fixtures", "graph-slots-v10.carve");
        var folder = Path.GetDirectoryName(path)!;
        var text = File.ReadAllText(path).ReplaceLineEndings("\n");
        var read = CarveFile.Read(text, folder);
        Assert.Equal(10, read.Version);
        Assert.Empty(read.Model!.Generated);
        Assert.Equal(text, CarveFile.Write(read.Model, folder));
    }

    [Fact]
    public void A_generated_key_in_a_version_10_file_is_an_unknown_key()
    {
        var text = CarveFile.Write(TwoRuns(), _folder).Replace("\"carve\": 11,", "\"carve\": 10,", StringComparison.Ordinal);
        var read = CarveFile.Read(text, _folder);
        Assert.False(read.Succeeded);
        Assert.Contains(read.Errors, e => e.Element == "generated" && e.Message.StartsWith("unknown key", StringComparison.Ordinal));
    }

    // ---- Malformed sections ----------------------------------------------------------------------------------------

    [Theory]
    [InlineData("", "generated", "missing: a version 11 Carve file needs generated")]
    [InlineData("\"generated\": {},", "generated", "not an array")]
    [InlineData("\"generated\": [3],", "generated[0]", "is not a generated run")]
    [InlineData("\"generated\": [{\"script\": \"a\", \"sha256\": \"S\", \"params\": {}}],", "generated[0].meshes", "missing: a generated run needs meshes")]
    [InlineData("\"generated\": [{\"script\": \"a\", \"sha256\": \"S\", \"params\": {}, \"meshes\": [], \"x\": 1}],", "generated[0].x", "unknown key")]
    [InlineData("\"generated\": [{\"script\": 1, \"sha256\": \"S\", \"params\": {}, \"meshes\": []}],", "generated[0].script", "not a string")]
    [InlineData("\"generated\": [{\"script\": \"\", \"sha256\": \"S\", \"params\": {}, \"meshes\": []}],", "generated[0].script", "the path is empty")]
    [InlineData("\"generated\": [{\"script\": \"a\", \"sha256\": \"ABC\", \"params\": {}, \"meshes\": []}],", "generated[0].sha256", "is not a SHA-256")]
    [InlineData("\"generated\": [{\"script\": \"a\", \"sha256\": \"S\", \"params\": [], \"meshes\": []}],", "generated[0].params", "not an object")]
    [InlineData("\"generated\": [{\"script\": \"a\", \"sha256\": \"S\", \"params\": {\"n\": null}, \"meshes\": []}],", "generated[0].params.n", "not a number, a string or a bool")]
    [InlineData("\"generated\": [{\"script\": \"a\", \"sha256\": \"S\", \"params\": {\"n\": 1e999}, \"meshes\": []}],", "generated[0].params.n", "is not finite")]
    [InlineData("\"generated\": [{\"script\": \"a\", \"sha256\": \"S\", \"params\": {\"n\": 1, \"n\": 2}, \"meshes\": []}],", "generated[0].params.n", "more than once")]
    [InlineData("\"generated\": [{\"script\": \"a\", \"sha256\": \"S\", \"params\": {}, \"meshes\": {}}],", "generated[0].meshes", "not an array")]
    [InlineData("\"generated\": [{\"script\": \"a\", \"sha256\": \"S\", \"params\": {}, \"meshes\": [{\"name\": \"m\"}]}],", "generated[0].meshes[0].hash", "missing: a generated mesh needs hash")]
    [InlineData("\"generated\": [{\"script\": \"a\", \"sha256\": \"S\", \"params\": {}, \"meshes\": [{\"name\": \"a:b\", \"hash\": \"S\"}]}],", "generated[0].meshes[0].name", "':'")]
    [InlineData("\"generated\": [{\"script\": \"a\", \"sha256\": \"S\", \"params\": {}, \"meshes\": [{\"name\": \"m\", \"hash\": \"x\"}]}],", "generated[0].meshes[0].hash", "is not a SHA-256")]
    [InlineData("\"generated\": [{\"script\": \"a\", \"sha256\": \"S\", \"params\": {}, \"meshes\": [{\"name\": \"m\", \"hash\": \"S\"}, {\"name\": \"m\", \"hash\": \"S\"}]}],", "generated[0].meshes[1].name", "named earlier")]
    public void A_malformed_generated_section_is_refused_naming_the_field(string section, string element, string message)
    {
        var text = CarveFile.Write(TwoRuns(), _folder);
        var start = text.IndexOf("  \"generated\": [", StringComparison.Ordinal);
        var end = text.IndexOf("  \"skeleton\":", StringComparison.Ordinal);
        text = text[..start] + section.Replace("\"S\"", $"\"{Sha}\"", StringComparison.Ordinal) + "\n" + text[end..];
        var read = CarveFile.Read(text, _folder);
        Assert.False(read.Succeeded);
        Assert.Contains(read.Errors, e => e.Element == element && e.Message.Contains(message, StringComparison.Ordinal));
    }

    [Fact]
    public void A_record_with_no_folder_to_resolve_against_is_refused()
    {
        var read = CarveFile.Read(CarveFile.Write(TwoRuns(), _folder));
        Assert.False(read.Succeeded);
        Assert.Contains(read.Errors, e => e.Element == "generated[0].script" && e.Message.Contains("needs the file's folder", StringComparison.Ordinal));
    }
}
