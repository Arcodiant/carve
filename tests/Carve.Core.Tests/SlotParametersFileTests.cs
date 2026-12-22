using Carve.Core;
using Xunit;

namespace Carve.Core.Tests;

/// <summary>Carve file version 17 (M-47, T-390): version 16 (LODs) with a graph slot's <c>parameters</c> after <c>size</c>, written only when a slot has some.</summary>
[Trait("Tier", "unit")]
public sealed class SlotParametersFileTests
{
    private static readonly string Folder = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "carve-slotparams-file"));
    private static string Graph => Path.Combine(Folder, "graphs", "legend.texgraph");

    private static Model With(GraphSlotParameters p)
    {
        var graph = new MaterialGraph(Graph, "base_colour", 256, p);
        var material = new Material("label") { BaseColourTexture = graph };
        return Model.Of("m", TestMeshes.Cube()).WithMaterial(material);
    }

    private static GraphSlotParameters Mixed() => GraphSlotParameters.Of(
    [
        new("label", GraphSlotValue.Of("B \"quoted\" é")),
        new("gain", GraphSlotValue.Of(0.1f + 0.2f)),
        new("grid", GraphSlotValue.Pair(4, 2)),
        new("whole", GraphSlotValue.Of(3)),
        new("tint", GraphSlotValue.Of("#7a7a70")),
    ]);

    [Fact]
    public void A_slot_with_parameters_is_version_17_and_reads_back_bit_exact()
    {
        var text = CarveFile.Write(With(Mixed()), Folder);
        Assert.Contains("\"carve\": 17", text);
        Assert.Contains("\"size\": 256, \"parameters\": {", text);
        var read = CarveFile.Read(text, Folder);
        Assert.Empty(read.Errors);
        Assert.Equal(CarveFile.SlotParametersVersion, read.Version);
        var back = (MaterialGraph)read.Model!.Materials[0].BaseColourTexture!;
        Assert.Equal(Mixed(), back.Parameters);
        Assert.Equal(text, CarveFile.Write(read.Model, Folder));
    }

    [Fact]
    public void A_file_without_parameters_is_written_as_before()
    {
        var text = CarveFile.Write(With(default), Folder);
        Assert.Contains("\"carve\": 10", text);
        Assert.DoesNotContain("parameters", text);
        Assert.Equal(CarveFile.GraphSlotsVersion, CarveFile.Read(text, Folder).Version);
    }

    [Fact]
    public void Parameters_are_part_of_what_a_save_keeps()
    {
        // The break: a writer that drops the parameters makes two models one file.
        Assert.NotEqual(CarveFile.Write(With(default), Folder), CarveFile.Write(With(Mixed()), Folder));
        var a = CarveFile.Write(With(GraphSlotParameters.Of([new("label", GraphSlotValue.Of("A"))])), Folder);
        var b = CarveFile.Write(With(GraphSlotParameters.Of([new("label", GraphSlotValue.Of("B"))])), Folder);
        Assert.NotEqual(a, b);
    }

    [Theory]
    [InlineData("\"parameters\": {}", "is empty")]
    [InlineData("\"parameters\": 3", "must be an object")]
    [InlineData("\"parameters\": {\"x\": true}", "must be a number, a string or a pair of whole numbers")]
    [InlineData("\"parameters\": {\"x\": [1, 2.5]}", "must be a number, a string or a pair of whole numbers")]
    [InlineData("\"parameters\": {\"x\": [1, 2, 3]}", "must be a number, a string or a pair of whole numbers")]
    [InlineData("\"parameters\": {\"label\": 1e400}", "must be a number, a string or a pair of whole numbers")]
    public void Malformed_parameters_are_refused_naming_where(string given, string why)
    {
        var text = CarveFile.Write(With(Mixed()), Folder);
        var start = text.IndexOf("\"parameters\": {", StringComparison.Ordinal);
        var end = text.IndexOf("}", start, StringComparison.Ordinal) + 1;
        var read = CarveFile.Read(text[..start] + given + text[end..], Folder);
        Assert.Null(read.Model);
        Assert.Contains(read.Errors, e => e.Message.Contains(why) && e.Element.Contains("parameters"));
    }

    [Fact]
    public void A_version_15_file_does_not_take_parameters()
    {
        var text = CarveFile.Write(With(Mixed()), Folder).Replace("\"carve\": 17", "\"carve\": 15");
        var read = CarveFile.Read(text, Folder);
        Assert.Null(read.Model);
        Assert.Contains(read.Errors, e => e.Element.Contains("parameters"));
    }

    /// <summary>Version 16 holds LODs but not parameters: a version 16 file carrying them is refused as an unknown key, as 15 is.</summary>
    [Fact]
    public void A_version_16_file_does_not_take_parameters()
    {
        var text = CarveFile.Write(With(Mixed()), Folder).Replace("\"carve\": 17", "\"carve\": 16");
        var read = CarveFile.Read(text, Folder);
        Assert.Null(read.Model);
        Assert.Contains(read.Errors, e => e.Element.Contains("parameters"));
    }

    private static Model Lodded(Model model) => model.WithLods([new(0) { Budget = 100 }]).WithCollisionLevel(0, out _)!;

    /// <summary>A model with LODs and parameters is version 17, version 16's LODs and collision kept beside the parameters.</summary>
    [Fact]
    public void Lods_and_parameters_round_trip_as_version_17()
    {
        var model = Lodded(With(Mixed()));
        var text = CarveFile.Write(model, Folder);
        Assert.StartsWith("{\n  \"carve\": 17,\n", text);
        Assert.Contains("\"lods\": [", text);
        Assert.Contains("\"collision\": {\"level\": 0}", text);
        Assert.Contains("\"parameters\": {", text);
        var read = CarveFile.Read(text, Folder);
        Assert.Empty(read.Errors);
        Assert.Equal(CarveFile.SlotParametersVersion, read.Version);
        Assert.Equal(0, read.Model!.CollisionLevel);
        Assert.Equal([0], read.Model.Lods.Select(l => l.Number));
        Assert.Equal(Mixed(), ((MaterialGraph)read.Model.Materials[0].BaseColourTexture!).Parameters);
        Assert.Equal(text, CarveFile.Write(read.Model, Folder));
    }

    /// <summary>LODs with a graph slot that has no parameters stay version 16, written as before.</summary>
    [Fact]
    public void Lods_without_parameters_stay_version_16()
    {
        var text = CarveFile.Write(Lodded(With(default)), Folder);
        Assert.StartsWith("{\n  \"carve\": 16,\n", text);
        Assert.DoesNotContain("parameters", text);
        var read = CarveFile.Read(text, Folder);
        Assert.Empty(read.Errors);
        Assert.Equal(CarveFile.LodsVersion, read.Version);
        Assert.Equal(text, CarveFile.Write(read.Model!, Folder));
    }

    [Fact]
    public void The_two_label_slots_of_one_graph_are_kept_apart()
    {
        var graph = (string label) => new MaterialGraph(Graph, "base_colour", 256, GraphSlotParameters.Of([new("label", GraphSlotValue.Of(label))]));
        var model = Model.Of("m", TestMeshes.Cube())
            .WithMaterial(new Material("a") { BaseColourTexture = graph("A") })
            .WithMaterial(new Material("b") { BaseColourTexture = graph("B") });
        var read = CarveFile.Read(CarveFile.Write(model, Folder), Folder).Model!;
        Assert.Equal("A", ((MaterialGraph)read.Materials[0].BaseColourTexture!).Parameters.Items[0].Value.Text);
        Assert.Equal("B", ((MaterialGraph)read.Materials[1].BaseColourTexture!).Parameters.Items[0].Value.Text);
    }
}
