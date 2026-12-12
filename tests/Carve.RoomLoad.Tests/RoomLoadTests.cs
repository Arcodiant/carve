using System.Numerics;
using System.Text.Json;
using Carve.LoadChecks;
using Empyrean;
using Xunit;
using CarveFile = Carve.Core.CarveFile;
using CarveModel = Carve.Core.Model;
using MeshReport = Carve.Core.MeshReport;

namespace Carve.RoomLoad.Tests;

/// <summary>
/// What a game sees of the stone room exported in scene mode: the last step of suite <c>scenario-room</c>. The run folder comes from
/// <c>CARVE_ROOM_RUN</c>, which <c>scripts/run-room-scenario.ps1</c> sets; with it unset every test is skipped (the script fails a run that skipped one).
/// </summary>
[Trait("Tier", "regression")]
public class RoomLoadTests
{
    private static readonly string? Run = Environment.GetEnvironmentVariable("CARVE_ROOM_RUN");

    private static string RunFolder => Run ?? throw new InvalidOperationException("CARVE_ROOM_RUN is unset");

    private static CarveModel Read(string path) =>
        CarveFile.Read(File.ReadAllText(path), Path.GetDirectoryName(path)).Model ?? throw new InvalidOperationException(path);

    // The saved file is the model the export is checked against: the scenario saved it from the run, and the stage below compares it with the sample.
    private static CarveModel Room => Read(Path.Combine(RunFolder, "stone-room.carve"));

    private static ParsedModel Split() => RunContent.Loader(RunFolder).Load(new ContentPath("models/stone-room.glb"), new ModelParseOptions(SplitParts: true));

    private static bool Near(Vector3 a, Vector3 b) => Vector3.Distance(a, b) < 1e-4f;

    [SkippableOrRun]
    public void Every_part_is_a_node_by_name_in_pre_order_with_its_parent_and_local_transform_and_there_is_no_warning()
    {
        var parsed = Split();
        Assert.Empty(parsed.Warnings ?? []);
        var parts = parsed.Parts!.Parts;
        var room = Room.Parts;
        Assert.Equal(["stone-room", .. room.Select(p => p.Name)], parts.Select(p => p.Name));
        var index = parts.Select((p, i) => (p.Name, i)).ToDictionary(x => x.Name, x => x.i);
        Assert.Equal(-1, parts[0].ParentIndex);
        foreach (var part in room)
        {
            var node = parts[index[part.Name]];
            Assert.Equal(part.Parent is null ? 0 : index[part.Parent], node.ParentIndex);
            Assert.True(Near(part.Translation, node.Translation), $"{part.Name}: {node.Translation} against {part.Translation}");
            Assert.True(Near(part.Scale, node.Scale), $"{part.Name}: scale {node.Scale} against {part.Scale}");
            Assert.True(MathF.Abs(Quaternion.Dot(Quaternion.Normalize(part.Rotation), node.Rotation)) > 1 - 1e-6f, $"{part.Name}: {node.Rotation} against {part.Rotation}");
        }
    }

    [SkippableOrRun]
    public void The_door_its_handle_the_glass_and_the_five_beams_are_nodes()
    {
        var names = Split().Parts!.Parts.Select(p => p.Name).ToHashSet();
        foreach (var name in new[] { "door_west", "door_west/handle", "window_north/glass", "beam_1", "beam_2", "beam_3", "beam_4", "beam_5" })
            Assert.Contains(name, names);
    }

    [SkippableOrRun]
    public void The_beams_share_one_mesh_and_the_tiles_with_distinct_offsets_each_have_their_own()
    {
        var parts = Split().Parts!.Parts.ToDictionary(p => p.Name);
        Assert.Single(Enumerable.Range(1, 5).Select(i => parts["beam_" + i].MeshIndex).Distinct());
        var tiles = Room.Parts.Where(p => p.Name.StartsWith("tile_", StringComparison.Ordinal)).ToList();
        Assert.Equal(96, tiles.Count);
        Assert.Equal(tiles.Select(t => t.UvOffset).Distinct().Count(), tiles.Select(t => parts[t.Name].MeshIndex).Distinct().Count());
        Assert.True(tiles.Select(t => t.UvOffset).Distinct().Count() > 1, "the tiles' offsets do not differ");
    }

    [SkippableOrRun]
    public void The_merged_bounds_are_the_models()
    {
        var report = MeshReport.Create(Room.Combined!);
        var min = new Vector3(float.PositiveInfinity);
        var max = new Vector3(float.NegativeInfinity);
        foreach (var v in Split().MeshData.Vertices)
        {
            min = Vector3.Min(min, v.Position);
            max = Vector3.Max(max, v.Position);
        }

        Assert.True(Near(report.BoundsMin, min), $"{min} against {report.BoundsMin}");
        Assert.True(Near(report.BoundsMax, max), $"{max} against {report.BoundsMax}");
    }

    [SkippableOrRun]
    public void The_saved_file_is_the_sample_by_content()
    {
        var samplePath = RunContent.SamplePath("stone-room.carve");
        var dir = Path.GetDirectoryName(samplePath)!;
        Assert.Equal(CarveFile.Write(Read(samplePath), dir), CarveFile.Write(Room, RunFolder));
    }

    [SkippableOrRun]
    public void Each_scene_draws_the_room_through_one_ModelParts_entity_and_never_a_MeshInstance()
    {
        var scenes = Directory.GetFiles(Path.Combine(RunFolder, "game", "Content", "scenes"), "*.json").Select(f => Path.GetFileNameWithoutExtension(f)!).Order().ToArray();
        Assert.Equal(["inside-door", "inside-window", "outside"], scenes);
        foreach (var name in scenes)
        {
            var entities = JsonDocument.Parse(File.ReadAllText(Path.Combine(RunFolder, "game", "Content", "scenes", name + ".json"))).RootElement.GetProperty("entities").EnumerateArray().ToList();
            var parts = entities.Where(e => e.GetProperty("components").TryGetProperty("ModelParts", out _)).ToList();
            Assert.Single(parts);
            Assert.Equal("models/stone-room.glb", parts[0].GetProperty("components").GetProperty("ModelParts").GetProperty("Model").GetString());
            Assert.Contains(parts[0].GetProperty("initialisers").EnumerateArray(), i => i.GetString() == "ModelParts");
            Assert.DoesNotContain(entities, e => e.GetProperty("components").TryGetProperty("MeshInstance", out var m) && m.ToString().Contains("stone-room.glb", StringComparison.Ordinal));
            Assert.Single(entities, e => e.GetProperty("components").TryGetProperty("Camera", out _));
            Assert.Single(entities, e => e.GetProperty("components").TryGetProperty("AmbientLight", out _));
            Assert.Single(entities, e => e.GetProperty("components").TryGetProperty("DirectionalLight", out _));
        }
    }

    [SkippableOrRun]
    public void The_frame_rule_held_for_render_glb_against_render_and_failed_for_the_control()
    {
        var rows = File.ReadAllLines(Path.Combine(RunFolder, "differences.tsv")).Skip(1).Select(l => l.Split('\t')).ToList();
        Assert.Equal(2, rows.Count(r => r[1] == "good" && r[5] == "False"));
        Assert.Single(rows, r => r[1] == "control" && r[5] == "True");
    }
}

/// <summary>A fact that is skipped when the run folder is not given.</summary>
public sealed class SkippableOrRunAttribute : FactAttribute
{
    public SkippableOrRunAttribute()
    {
        if (Environment.GetEnvironmentVariable("CARVE_ROOM_RUN") is null)
        {
            Skip = "CARVE_ROOM_RUN is unset";
        }
    }
}
