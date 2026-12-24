using System.Text.Json;
using Patina.Graphs;
using Xunit;

namespace Patina.Server.Tests;

/// <summary>T-401: edit_graph and the parameters argument read an array of {name, parameters} objects as an atlas's entries, and refuse a mixed or malformed one.</summary>
[Trait("Tier", "unit")]
public class AtlasEntriesOverrideTests
{
    private static ParamValue? Read(string json) => ParameterOverrides.Read(JsonDocument.Parse(json).RootElement);

    [Fact]
    public void An_array_of_named_entries_is_an_entries_value()
    {
        var value = Read("""[{"name":"A","parameters":{"label":"A"}},{"name":"B"}]""");
        Assert.Equal(ParamValueKind.Entries, value!.Kind);
        Assert.Equal(["A", "B"], value.Entries.Select(e => e.Name));
        Assert.Equal("A", value.Entries[0].Parameters["label"].Text);
    }

    [Theory]
    [InlineData("""[{"name":"A"},1]""")]
    [InlineData("""[{"nom":"A"}]""")]
    [InlineData("""[{"name":"A","extra":1}]""")]
    [InlineData("""[{"name":"A","parameters":{"label":{"x":1}}}]""")]
    public void A_malformed_entries_array_is_refused(string json) => Assert.Null(Read(json));
}
