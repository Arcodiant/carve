using System.Text.Json;
using Carve.Core;
using Carve.Core.Measuring;
using ModelContextProtocol.Protocol;

namespace Carve.Server;

/// <summary>
/// The declared relationships' state as tools report it (M-11, T-339): the <c>relations</c> block every model change carries,
/// and <c>check</c>'s warnings, from <see cref="Relations.Evaluate"/>.
/// </summary>
internal static class RelationsReport
{
    /// <summary>
    /// <paramref name="result"/> with a <c>relations</c> block after its last field, comparing <paramref name="after"/> with
    /// <paramref name="before"/>; unchanged when <paramref name="after"/> has no relationship, so every other result is as it was.
    /// </summary>
    public static CallToolResult Add(CallToolResult result, Model before, Model after)
    {
        if (after.Relationships.Count == 0) return result;
        if (result.Content is not [TextContentBlock { Text: var text } line] || !text.StartsWith('{') || !text.EndsWith('}')) return result;
        var block = JsonSerializer.Serialize(Block(before, after));
        line.Text = text[..^1] + (text == "{}" ? "" : ",") + "\"relations\":" + block + "}";
        return result;
    }

    /// <summary>
    /// <c>{held, broken:[{name, kind, new, measured, tolerance, message}], fixed:[names]}</c>. <c>new</c> marks one broken now
    /// that held before; <c>fixed</c> lists those that hold now and did not before. One not declared before, or declared anew
    /// (replaced by <c>relate</c>, or arriving with a whole-model <c>open</c>, which passes no "before"), is neither.
    /// </summary>
    public static Dictionary<string, object> Block(Model before, Model after)
    {
        // Matched by name and definition, so one replaced by relate is newly declared (RV-161).
        var was = Relations.Evaluate(before).Zip(before.Relationships).ToDictionary(x => x.First.Name, x => (x.First.Holds, Declared: x.Second));
        var now = Relations.Evaluate(after);
        return new Dictionary<string, object>
        {
            ["held"] = now.Count(s => s.Holds),
            ["broken"] = now.Zip(after.Relationships).Where(x => !x.First.Holds).Select(x => new Dictionary<string, object?>
            {
                ["name"] = x.First.Name,
                ["kind"] = Relationship.KindName(x.Second.Kind),
                ["new"] = was.TryGetValue(x.First.Name, out var held) && held.Holds && held.Declared == x.Second,
                ["measured"] = x.First.Measured,
                ["tolerance"] = x.Second.Tolerance,
                ["message"] = x.First.Message,
            }).ToArray(),
            ["fixed"] = now.Zip(after.Relationships).Where(x => x.First.Holds && was.TryGetValue(x.First.Name, out var held) && !held.Holds && held.Declared == x.Second)
                .Select(x => x.First.Name).ToArray(),
        };
    }

    /// <summary><c>check</c>'s warning for each broken relationship: <c>relation cab-seat: Cab is 0.05 m above Chassis along -y</c>.</summary>
    public static IEnumerable<string> Warnings(Model model) =>
        Relations.Evaluate(model).Where(s => !s.Holds).Select(s => $"relation {s.Name}: {s.Message}");
}
