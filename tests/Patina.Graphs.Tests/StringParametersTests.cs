using Patina.Graphs.Evaluation;
using Patina.Graphs.Imaging;
using Patina.Graphs.Nodes;
using Xunit;

namespace Patina.Graphs.Tests;

/// <summary>
/// T-387: a string parameter (<see cref="ParamKind.String"/>) held in a node, written and read bit-exact, driven by a
/// graph parameter and set by an override, with every refusal in validation's words and a table of broken copies.
/// </summary>
[Trait("Tier", "unit")]
public sealed class StringParametersTests : IDisposable
{
    private static readonly NodeRegistry Registry = TestNodes.Labelled;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "patina-t387-" + Guid.NewGuid().ToString("N"));

    public StringParametersTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private static string Json(string s) => TexGraphFile.Quote(s);

    private static TextureGraph Read(string text, string? folder = null)
    {
        var read = TexGraphFile.Read(text, Registry, folder: folder);
        Assert.True(read.Graph is not null, string.Join("; ", read.Faults.Select(f => f.ToString())));
        return read.Graph!;
    }

    /// <summary>A graph with two label nodes and a string parameter <c>name</c> driving the given drives.</summary>
    private static string Two(string value, string drives = "\"a.string\", \"b.string\"", string extra = "") =>
        $$"""
        { "version": 2, "size": 64, "seed": 0,
          "parameters": { "name": { "value": {{value}}, "drives": [{{drives}}]{{extra}} } },
          "nodes": { "a": { "type": "label" }, "b": { "type": "label", "params": { "string": "ZZ" } }, "out": { "type": "output", "inputs": { "in": "a" } } } }
        """;

    private static string Faults(TextureGraph g) => string.Join("\n", GraphValidator.Validate(g, Registry).Select(f => f.Message));

    private static Dictionary<string, ParamValue> Set(object value) =>
        new() { ["name"] = value is string s ? ParamValue.Of(s) : ParamValue.Of(Convert.ToDouble(value)) };

    private static byte[] Image(TextureGraph g) => OutputImage.Rgba8(new GraphEvaluator(g, Registry), OutputRole.BaseColour, g.Size);

    [Theory]
    [InlineData("A")]
    [InlineData("SATURN")]
    [InlineData("TWO\nLINES")]
    [InlineData("Ж€")]
    [InlineData("say \"hi\"")]
    public void A_string_parameter_round_trips_bit_exact(string text)
    {
        var file = $$"""{ "version": 1, "size": 64, "seed": 0, "nodes": { "l": { "type": "label", "params": { "string": {{Json(text)}} } }, "o": { "type": "output", "inputs": { "in": "l" } } } }""";
        var first = Read(file);
        Assert.Equal(text, first.Nodes["l"].Params["string"].Text);
        var written = TexGraphFile.Write(first);
        Assert.Contains($"\"string\": {Json(text)}", written);
        var second = Read(written);
        Assert.Equal(text, second.Nodes["l"].Params["string"].Text);
        Assert.Equal(written, TexGraphFile.Write(second));
    }

    [Fact]
    public void The_spec_describes_and_checks_in_validations_words()
    {
        var spec = ParamSpec.String("string", 64, "A");
        Assert.Equal("a text of 1 to 64 UTF-16 code units", spec.Describe());
        Assert.Null(spec.Check(ParamValue.Of("x")));
        Assert.Null(spec.Check(ParamValue.Of(new string('x', 64))));
        Assert.Equal("is \"\", but must be a text of 1 to 64 UTF-16 code units", spec.Check(ParamValue.Of("")));
        Assert.StartsWith("is \"xxx", spec.Check(ParamValue.Of(new string('x', 65))));
        Assert.Equal("is 3, but must be a text of 1 to 64 UTF-16 code units", spec.Check(ParamValue.Of(3)));
        Assert.Equal("a text", GraphParameters.KindText(ParamKind.String));
        Assert.Throws<ArgumentException>(() => ParamSpec.String("s", 0, "A"));
        Assert.Throws<ArgumentException>(() => ParamSpec.String("s", 4, ""));
        Assert.Throws<ArgumentException>(() => ParamSpec.String("s", 2, "abc"));
    }

    [Fact]
    public void The_file_refuses_an_empty_string_a_long_one_and_a_number()
    {
        foreach (var json in new[] { "\"\"", Json(new string('x', 65)), "3" })
        {
            var read = TexGraphFile.Read($$"""{ "version": 1, "size": 64, "seed": 0, "nodes": { "l": { "type": "label", "params": { "string": {{json}} } } } }""", Registry);
            Assert.Contains(read.Faults, f => f.Message.Contains("a text of 1 to 64 UTF-16 code units", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void One_string_parameter_drives_two_nodes_and_its_range_is_the_shortest()
    {
        var g = Read(Two("\"HELLO\""));
        Assert.Equal("", Faults(g));
        var exposed = GraphParameters.Of(g, Registry)["name"];
        Assert.Equal(ParamKind.String, exposed.Kind);
        Assert.Equal("a text", exposed.KindText);
        Assert.Equal("a text of 1 to 64 UTF-16 code units", exposed.Range.Describe());
        var set = GraphParameters.WithOverrides(g, Set("BYE"), Registry);
        Assert.True(set.Ok, set.Error);
        Assert.Equal("BYE", set.Graph!.Parameters["name"].Value.Text);
        // the written file leaves the driven params out and reads back the same
        Assert.Equal(TexGraphFile.Write(g), TexGraphFile.Write(Read(TexGraphFile.Write(g))));
    }

    [Fact]
    public void A_mixed_kind_drive_is_refused()
    {
        var g = Read($$"""
            { "version": 2, "size": 64, "seed": 0,
              "parameters": { "name": { "value": "A", "drives": ["a.string", "h.gain"] } },
              "nodes": { "a": { "type": "label" }, "h": { "type": "hash" }, "out": { "type": "output", "inputs": { "in": "a" } } } }
            """);
        Assert.Contains("the parameters it drives are all of one kind", Faults(g));
    }

    [Fact]
    public void A_string_parameter_cannot_drive_a_float_and_a_number_cannot_drive_a_string()
    {
        var g = Read("""
            { "version": 2, "size": 64, "seed": 0,
              "parameters": { "name": { "value": "A", "drives": ["h.gain"] } },
              "nodes": { "h": { "type": "hash" }, "out": { "type": "output", "inputs": { "in": "h" } } } }
            """);
        Assert.Contains("must be a number from 0 to 2", Faults(g));
        var n = Read(Two("3"));
        Assert.Contains("must be a text of 1 to 64 UTF-16 code units", Faults(n));
    }

    [Fact]
    public void Min_and_max_on_a_string_parameter_are_a_fault_naming_why()
    {
        Assert.Contains("parameters['name']: min and max narrow a number's range, but it drives a text", Faults(Read(Two("\"A\"", extra: ", \"min\": 1"))));
        Assert.Contains("min and max narrow a number's range", Faults(Read(Two("\"A\"", extra: ", \"max\": 5"))));
    }

    [Fact]
    public void An_override_is_set_read_back_and_evaluated()
    {
        var g = Read(Two("\"A\""));
        var b = GraphParameters.WithOverrides(g, Set("TWENTY CHARACTERS 000"), Registry);
        Assert.True(b.Ok, b.Error);
        Assert.Equal("TWENTY CHARACTERS 000", b.Graph!.Parameters["name"].Value.Text);
        Assert.Equal("A", g.Parameters["name"].Value.Text);
        Assert.NotEqual(Image(g), Image(b.Graph));
        // equal to the string set in the node directly
        var direct = Read("""{ "version": 1, "size": 64, "seed": 0, "nodes": { "a": { "type": "label", "params": { "string": "TWENTY CHARACTERS 000" } }, "out": { "type": "output", "inputs": { "in": "a" } } } }""");
        Assert.Equal(Image(direct), Image(b.Graph));
    }

    [Fact]
    public void An_override_of_the_wrong_kind_is_an_error_in_todays_form()
    {
        var g = Read(Two("\"A\""));
        Assert.Equal("parameters['name']: is 3, but must be a text of 1 to 64 UTF-16 code units", GraphParameters.WithOverrides(g, Set(3), Registry).Error);
        Assert.Equal("parameters['name']: is \"\", but must be a text of 1 to 64 UTF-16 code units", GraphParameters.WithOverrides(g, Set(""), Registry).Error);
        Assert.StartsWith("parameters['name']: is \"xxx", GraphParameters.WithOverrides(g, Set(new string('x', 65)), Registry).Error);
        var number = Read("""
            { "version": 2, "size": 64, "seed": 0,
              "parameters": { "gain": { "value": 1, "drives": ["h.gain"] } },
              "nodes": { "h": { "type": "hash" }, "out": { "type": "output", "inputs": { "in": "h" } } } }
            """);
        Assert.Equal("parameters['gain']: is \"B\", but must be a number from 0 to 2",
            GraphParameters.WithOverrides(number, new Dictionary<string, ParamValue> { ["gain"] = ParamValue.Of("B") }, Registry).Error);
    }

    [Fact]
    public void A_nested_graphs_string_is_driven_from_outside()
    {
        File.WriteAllText(Path.Combine(_dir, "inner.texgraph"), Two("\"A\"", "\"a.string\""));
        const string outer = """
            { "version": 2, "size": 64, "seed": 0,
              "parameters": { "title": { "value": "LONGER TITLE", "drives": ["g.name"] } },
              "nodes": { "g": { "type": "graph", "params": { "path": "inner.texgraph" } }, "out": { "type": "output", "inputs": { "in": "g" } } } }
            """;
        var path = Path.Combine(_dir, "outer.texgraph");
        File.WriteAllText(path, outer);
        var read = TexGraphFile.ReadFile(path, Registry);
        Assert.True(read.Loaded, read.Error?.ToString());
        var g = read.Graph!;
        Assert.Equal("", Faults(g));
        var exposed = GraphParameters.Of(g, Registry)["title"];
        Assert.Equal("a text of 1 to 64 UTF-16 code units", exposed.Range.Describe());
        var shorter = GraphParameters.WithOverrides(g, new Dictionary<string, ParamValue> { ["title"] = ParamValue.Of("Z") }, Registry);
        Assert.True(shorter.Ok, shorter.Error);
        Assert.NotEqual(Image(g), Image(shorter.Graph!));
        Assert.Equal("parameters['title']: is 3, but must be a text of 1 to 64 UTF-16 code units",
            GraphParameters.WithOverrides(g, new Dictionary<string, ParamValue> { ["title"] = ParamValue.Of(3) }, Registry).Error);
    }

    /// <summary>Broken copies of the machinery, each by hand, and the check that tells it from the real one.</summary>
    [Fact]
    public void Each_broken_copy_is_caught()
    {
        // a string driving a float: the range check on the float refuses it
        Assert.Contains("must be a number", Faults(Read("""{ "version": 2, "size": 64, "seed": 0, "parameters": { "p": { "value": "A", "drives": ["h.gain"] } }, "nodes": { "h": { "type": "hash" } } }""")));
        // min ignored: a string parameter with min is a fault, not silently read
        Assert.NotEqual("", Faults(Read(Two("\"A\"", extra: ", \"min\": 2"))));
        // an empty string accepted: the parameter refuses it
        Assert.NotNull(ParamSpec.String("s", 8, "A").Check(ParamValue.Of("")));
        Assert.NotEqual("", Faults(Read(Two("\"\""))));
        // a \n lost in the round trip: the written file keeps it escaped and reads it back
        var text = TexGraphFile.Write(Read(Two("\"A\\nB\"")));
        Assert.Contains("A\\nB", text);
        Assert.Equal("A\nB", Read(text).Parameters["name"].Value.Text);
    }
}
