using System.Text.Json;
using Carve.Core;
using Carve.Core.Baking;
using Carve.Graphs;
using Xunit;
using CarveModel = Carve.Core.Model;

namespace Carve.LayersAcceptance.Tests;

/// <summary>
/// T-271's checks on one round folder (<c>CARVE_LAYERS_RUN</c>): the transcript (<c>transcript.jsonl</c>, stream-json, two briefs in one resumed
/// session), the starting <c>wrench.carve</c>, brief 1's <c>wrench-layered.carve</c> and brief 2's <c>wrench-repainted.carve</c>, and the steel
/// material flattened here through <see cref="LayerFlatten"/>. Numbers go to <c>acceptance/numbers.tsv</c>.
/// </summary>
[Trait("Tier", "regression")]
public class LayersAcceptanceTests
{
    private static readonly string? Run = Environment.GetEnvironmentVariable("CARVE_LAYERS_RUN");

    /// <summary>The model every round must report (the person's condition of 2026-12-01).</summary>
    public const string Model = "claude-opus-5-5";

    public const string Start = "wrench.carve", Layered = "wrench-layered.carve", Repainted = "wrench-repainted.carve";
    private const string Steel = "steel", Grip = "rubber", Mesh = "wrench";

    private static string RunFolder => Run ?? throw new InvalidOperationException("CARVE_LAYERS_RUN is unset");

    private static CarveFileResult Read(string name)
    {
        var path = Path.Combine(RunFolder, name);
        Assert.True(File.Exists(path), $"{name} was not saved");
        var read = CarveFile.Read(File.ReadAllText(path), RunFolder);
        return read.Model is null ? throw new Xunit.Sdk.XunitException($"{name}: {string.Join("; ", read.Errors.Select(e => e.ToString()))}") : read;
    }

    private static (CarveModel Model, Material Steel) SteelOf(string name)
    {
        var model = Read(name).Model!;
        var steel = model.FindMaterial(Steel);
        Assert.True(steel is not null, $"{name} has no material '{Steel}'");
        return (model, steel!);
    }

    /// <summary>The paint: the layer whose mask names faces or a group and reads no map; failing that, the first naming faces or a group.</summary>
    private static MaterialLayer? PaintOf(Material m) =>
        m.Layers.FirstOrDefault(l => (l.Mask.Faces || l.Mask.Group is not null) && l.Mask.Map is null)
        ?? m.Layers.FirstOrDefault(l => l.Mask.Faces || l.Mask.Group is not null);

    private static IReadOnlyList<int>? FacesOf(CarveModel model, string layer) =>
        model.Meshes.Single(n => n.Name == Mesh).Mesh.Style?.FacesOfMask(Steel, layer);

    // 1
    [SkippableOrRun]
    public void Both_files_are_version_14_and_open_with_no_warning()
    {
        foreach (var name in new[] { Layered, Repainted })
        {
            var read = Read(name);
            Note($"version\t{name}\t{read.Version}\t{read.Warnings.Count} warnings");
            Assert.Equal(CarveFile.LayersVersion, read.Version);
            Assert.True(read.Warnings.Count == 0, $"{name}: {string.Join("; ", read.Warnings.Select(w => w.ToString()))}");
        }
    }

    // 2
    [SkippableOrRun]
    public void The_steel_material_has_a_faces_or_group_layer_and_an_occlusion_layer()
    {
        foreach (var name in new[] { Layered, Repainted })
        {
            var (_, steel) = SteelOf(name);
            Note($"layers\t{name}\t{string.Join(", ", steel.Layers.Select(l => $"{l.Name} ({ModeOf(l)}{(l.Mask.Faces ? ", faces" : "")}{(l.Mask.Group is { } g ? $", group {g}" : "")}{(l.Mask.Map is { } m ? $", {m.Kind.ToString().ToLowerInvariant()}" : "")}{(l.Mask.Breakup is not null ? ", breakup" : "")})"))}");
            Assert.True(steel.Layers.Any(l => l.Mask.Faces || l.Mask.Group is not null), $"{name}: no layer of '{Steel}' has a faces or group term");
            Assert.True(steel.Layers.Any(l => l.Mask.Map is { Kind: MaskMapKind.Occlusion }), $"{name}: no layer of '{Steel}' has an occlusion term");
        }
    }

    private static string ModeOf(MaterialLayer l) => MaterialLayer.ModeName(l.Mode);

    // 3
    [SkippableOrRun]
    public void Between_the_files_only_the_paint_layers_colour_changed()
    {
        var (a, first) = SteelOf(Layered);
        var (b, second) = SteelOf(Repainted);
        Assert.True(first with { Layers = LayerStack.Empty } == second with { Layers = LayerStack.Empty }, "the steel material's own values (the base) differ between the two files");
        Assert.Equal(first.Layers.Select(l => l.Name), second.Layers.Select(l => l.Name));
        var changed = first.Layers.Zip(second.Layers).Where(p => p.First != p.Second).ToArray();
        var faces = first.Layers.Where(l => !(FacesOf(a, l.Name) ?? []).SequenceEqual(FacesOf(b, l.Name) ?? [])).Select(l => l.Name).ToArray();
        Note($"changed-layers\t{string.Join(", ", changed.Select(p => p.First.Name))}\t{string.Join(", ", changed.Select(p => $"{p.First.BaseColour?.Colour} -> {p.Second.BaseColour?.Colour}"))}");
        Assert.True(faces.Length == 0, $"the face ids of {string.Join(", ", faces)} changed");
        Assert.True(changed.Length == 1, $"{changed.Length} layers changed ({string.Join(", ", changed.Select(p => p.First.Name))}); only the paint may");
        var (was, now) = changed[0];
        Assert.True(was == PaintOf(first), $"'{was.Name}' changed, which is not the paint ('{PaintOf(first)?.Name}')");
        Assert.True(was with { BaseColour = now.BaseColour } == now, $"'{was.Name}' changed in more than its colour");
        Assert.NotEqual(was.BaseColour, now.BaseColour);
    }

    // 4
    [SkippableOrRun]
    public void Texels_outside_the_paint_mask_are_byte_equal_between_the_files()
    {
        var (a, first) = SteelOf(Layered);
        var (b, second) = SteelOf(Repainted);
        var paint = PaintOf(first);
        Assert.True(paint is not null, $"no paint layer in {Layered}");
        var size = Math.Max(LayerFlatten.SizeOf(first), LayerFlatten.SizeOf(second));
        var cancel = TestContext.Current.CancellationToken;
        var mask = LayerMaskBake.Image(a, Mesh, Steel, paint!, size, cancel: cancel).Values.ToArray();
        var after = second.Layers.IndexOf(paint!.Name) is var i and >= 0 ? LayerMaskBake.Image(b, Mesh, Steel, second.Layers[i], size, cancel: cancel).Values.ToArray() : mask;
        var (x, y) = (LayerFlatten.Rgba(a, Mesh, first, size, cancel: cancel), LayerFlatten.Rgba(b, Mesh, second, size, cancel: cancel));
        Assert.Equal(x.Keys.Order(), y.Keys.Order());
        var outside = Enumerable.Range(0, mask.Length).Where(t => mask[t] <= 0 && after[t] <= 0).ToArray();
        var differ = x.Keys.ToDictionary(s => s, s => outside.Count(t => !x[s].AsSpan(t * 4, 4).SequenceEqual(y[s].AsSpan(t * 4, 4))));
        var inside = x.Keys.Sum(s => Enumerable.Range(0, mask.Length).Count(t => mask[t] > 0 && !x[s].AsSpan(t * 4, 4).SequenceEqual(y[s].AsSpan(t * 4, 4))));
        Note($"outside-paint\tsize {size}, {outside.Length} of {mask.Length} texels outside '{paint.Name}'s mask; differing per slot: {string.Join(", ", differ.Select(d => $"{d.Key} {d.Value}"))}; texel-slots changed inside: {inside}\t{differ.Values.Sum()}");
        Assert.True(outside.Length > 0, "the paint mask covers every texel");
        Assert.True(differ.Values.Sum() == 0, $"texels outside the paint mask changed: {string.Join(", ", differ.Where(d => d.Value > 0).Select(d => $"{d.Key} {d.Value}"))}");
    }

    // 5
    [SkippableOrRun]
    public void The_grips_texels_match_the_starting_files()
    {
        var start = Read(Start).Model!;
        var grip = start.Meshes.Single(n => n.Name == Mesh).Mesh.Style?.FacesOf(Grip) ?? throw new Xunit.Sdk.XunitException($"{Start} has no group '{Grip}'");
        var was = Surface(start, grip);
        foreach (var name in new[] { Layered, Repainted })
        {
            var now = Surface(Read(name).Model!, grip);
            Note($"grip\t{name}\t{grip.Count} faces; wears {string.Join(", ", now.Looks.Distinct())}; flattened texels compared {now.Texels.Sum(t => t.Value.Length / 4)}");
            Assert.Equal(was.Looks, now.Looks);
            Assert.Equal(was.Texels.Keys.Order(), now.Texels.Keys.Order());
            foreach (var (slot, bytes) in was.Texels)
                Assert.True(bytes.AsSpan().SequenceEqual(now.Texels[slot]), $"{name}: the grip's {slot} texels differ from {Start}'s");
        }
    }

    /// <summary>
    /// The grip as drawn: per face, its material (by value) or colour, and for a material that is flattened (layers or a graph), the flattened texels
    /// under the grip's faces, slot by slot.
    /// </summary>
    private static (List<string> Looks, Dictionary<string, byte[]> Texels) Surface(CarveModel model, IReadOnlyList<int> grip)
    {
        var style = model.Meshes.Single(n => n.Name == Mesh).Mesh.Style ?? FaceStyle.None;
        var looks = grip.Select(f => style.MaterialOf(f) is { } m ? $"material {m}: {model.FindMaterial(m)}" : $"colour {style.ColourOf(f)}").ToList();
        var texels = new Dictionary<string, byte[]>();
        foreach (var m in grip.Select(style.MaterialOf).OfType<string>().Distinct().Select(n => model.FindMaterial(n)!).Where(m => m.Layers.Count > 0 || m.HasGraph))
        {
            var size = LayerFlatten.SizeOf(m);
            var under = Bake.FacesMask(new MeshBakeSource(model, Mesh).Layout(size), grip.Where(f => style.MaterialOf(f) == m.Name)).Values.ToArray();
            foreach (var (slot, rgba) in LayerFlatten.Rgba(model, Mesh, m, size, cancel: TestContext.Current.CancellationToken))
                texels[$"{m.Name}.{slot}"] = [.. Enumerable.Range(0, under.Length).Where(t => under[t] > 0).SelectMany(t => rgba.Skip(t * 4).Take(4))];
        }
        return (looks, texels);
    }

    // 6
    [SkippableOrRun]
    public void Two_briefs_ran_in_one_session_on_the_pinned_model_calling_only_carve_and_patina()
    {
        var inits = new List<(string? Model, string? Session)>();
        var calls = new List<(int Line, string Name, int Brief)>();
        var i = 0;
        foreach (var line in File.ReadLines(Path.Combine(RunFolder, "transcript.jsonl")).Where(l => l.Trim().Length > 0))
        {
            i++;
            var root = JsonDocument.Parse(line).RootElement;
            var type = root.TryGetProperty("type", out var t) ? t.GetString() : null;
            if (type == "system" && root.TryGetProperty("subtype", out var st) && st.GetString() == "init")
                inits.Add((root.TryGetProperty("model", out var m) ? m.GetString() : null, root.TryGetProperty("session_id", out var s) ? s.GetString() : null));
            if (type != "assistant" || !root.TryGetProperty("message", out var msg) || !msg.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array) continue;
            foreach (var block in content.EnumerateArray().Where(b => b.TryGetProperty("type", out var bt) && bt.GetString() == "tool_use"))
                calls.Add((i, block.GetProperty("name").GetString()!, inits.Count));
        }

        // Strict, as the spec says "was called": any call outside carve and patina, a file tool included, fails the round. T-168's ruling that a
        // refused attempt passes does not carry over: with --tools "" nothing can be refused (Waystone's filter, 2026-12-17).
        var outside = calls.Where(c => !c.Name.StartsWith("mcp__carve__", StringComparison.Ordinal) && !c.Name.StartsWith("mcp__patina__", StringComparison.Ordinal)).ToArray();
        Note($"session\t{inits.Count} inits, models {string.Join(", ", inits.Select(x => x.Model))}, sessions {inits.Select(x => x.Session).Distinct().Count()}; calls brief 1 {calls.Count(c => c.Brief == 1)}, brief 2 {calls.Count(c => c.Brief == 2)}; outside the two servers {outside.Length}\t{string.Join(", ", outside.Select(c => $"{c.Name} at line {c.Line}"))}");
        Assert.True(inits.Count == 2, $"{inits.Count} session starts in the transcript; the two briefs make two");
        Assert.All(inits, x => Assert.Equal(Model, x.Model));
        Assert.True(inits[0].Session is not null && inits[0].Session == inits[1].Session, "brief 2 did not resume brief 1's session");
        Assert.True(calls.Any(c => c.Brief == 1) && calls.Any(c => c.Brief == 2), "a brief made no tool call");
        Assert.True(outside.Length == 0, $"called outside carve and patina: {string.Join(", ", outside.Select(c => $"{c.Name} at line {c.Line}"))}");
    }

    private static void Note(string line)
    {
        Directory.CreateDirectory(Path.Combine(RunFolder, "acceptance"));
        File.AppendAllText(Path.Combine(RunFolder, "acceptance", "numbers.tsv"), line + "\n");
    }
}

/// <summary>A fact that runs only when <c>CARVE_LAYERS_RUN</c> names a round folder.</summary>
public sealed class SkippableOrRunAttribute : FactAttribute
{
    public SkippableOrRunAttribute()
    {
        if (Environment.GetEnvironmentVariable("CARVE_LAYERS_RUN") is null) Skip = "CARVE_LAYERS_RUN is unset";
    }
}
