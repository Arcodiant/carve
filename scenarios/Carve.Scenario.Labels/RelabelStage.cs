using System.Numerics;
using Carve.Debug;
using Carve.Scenario.Materials;
using static Carve.Scenario.Crate.CrateBuild;

namespace Carve.Scenario.Labels;

/// <summary>
/// Stage 3: <c>define_material</c> <c>key-legend</c> with <c>{"label":"B"}</c> and <c>screen-label</c> with <c>{"label":"TITAN"}</c>. The first render after it bakes
/// those two materials' slots and nothing else; the frames then show B and TITAN where the texels put them, and differ from stage 2's where the glyphs
/// differ and nowhere else (a pixel outside the two label faces is byte for byte the same).
/// </summary>
internal sealed class RelabelStage : ILabelsStage
{
    /// <summary>The least luma by which a site whose class changes between the two labels must change.</summary>
    public const double ChangeMargin = 40;

    /// <summary>The most luma by which a site whose class does not change may.</summary>
    public const double SameMargin = 3;

    public async Task RunAsync(LabelsRun run)
    {
        var driver = run.Driver;
        object G(string graph, string output, int size, string label) => new { graph = run.InRun(Path.Combine("graphs", graph)), output, size, parameters = new { label } };
        await CallJsonAsync(driver, "define_material", new { name = BuildStage.KeyLegend, base_colour_texture = G("legend.texgraph", "base_colour", 256, "B"), metallic_roughness_texture = G("legend.texgraph", "roughness", 256, "B") });
        await CallJsonAsync(driver, "define_material", new { name = BuildStage.ScreenLabel, base_colour_texture = G("screen.texgraph", "base_colour", 512, "TITAN"), emissive_texture = G("screen.texgraph", "glow", 512, "TITAN") });

        var world = run.World!;
        var expected = LabelsRun.Break == "old-label" ? LabelState.A : LabelState.B;
        foreach (var cam in Cameras.All)
        {
            var frame = run.Relabelled[cam.Name] = await driver.CaptureAsync("labels-" + cam.Name + "-b-titan", cam.Args);
            Baked.Check(run, $"{cam.Name} at B/TITAN", frame, cam.Name == "front" ? [BuildStage.KeyLegend, BuildStage.ScreenLabel] : []);
            Look.Frame(run, "B/TITAN " + cam.Name, frame, cam, expected, world);
            Differ(run, cam, world);
        }
    }

    private static void Differ(LabelsRun run, Cam cam, World world)
    {
        var (before, after) = (run.Seen[cam.Name], run.Relabelled[cam.Name]);
        var shot = world.ShotOf(cam);
        var label = new bool[Cam.Size * Cam.Size];
        for (var y = 0; y < Cam.Size; y++)
        for (var x = 0; x < Cam.Size; x++)
        {
            if (shot.At(x, y) is { } hit && (hit.Face.Face == world.KeyTop || hit.Face.Face == world.ScreenFront)) label[(y * Cam.Size) + x] = true;
        }

        // Pixels outside the label faces (and 2 px about them, where an edge blends) are the same bytes.
        int outsideDiffer = 0, outside = 0;
        for (var y = 0; y < Cam.Size; y++)
        for (var x = 0; x < Cam.Size; x++)
        {
            var near = false;
            for (var dy = -2; dy <= 2 && !near; dy++)
            for (var dx = -2; dx <= 2 && !near; dx++)
            {
                int nx = x + dx, ny = y + dy;
                near = nx >= 0 && ny >= 0 && nx < Cam.Size && ny < Cam.Size && label[(ny * Cam.Size) + nx];
            }

            if (near) continue;
            outside++;
            var i = ((y * Cam.Size) + x) * 4;
            if (!before.Pixels.AsSpan(i, 4).SequenceEqual(after.Pixels.AsSpan(i, 4))) outsideDiffer++;
        }

        // Inside, a site whose class under A differs from its class under B changes, and one whose class does not, does not.
        var legend = (A: Look.Texels(run, LabelState.A.Legend, "base_colour.png"), B: Look.Texels(run, LabelState.B.Legend, "base_colour.png"));
        var glow = (A: Look.Texels(run, LabelState.A.Screen, "glow.png"), B: Look.Texels(run, LabelState.B.Screen, "glow.png"));
        int changed = 0, changedOk = 0, same = 0, sameOk = 0;
        foreach (var hit in shot.Sites(520, 28))
        {
            var (x, y) = shot.InFrame(hit.X, hit.Y);
            var delta = Math.Abs(Look.Luma(after.Pixel(x, y)) - Look.Luma(before.Pixel(x, y)));
            bool? differs;
            if (hit.Face.Face == world.KeyTop)
            {
                var (a, b) = (Look.Class(legend.A, Look.InTexels(hit, legend.A), Look.HalfIn(hit, legend.A), Look.InkOf), Look.Class(legend.B, Look.InTexels(hit, legend.B), Look.HalfIn(hit, legend.B), Look.InkOf));
                differs = a is null || b is null ? null : a != b;
            }
            else if (hit.Face.Face == world.ScreenFront)
            {
                var (a, b) = (Look.Class(glow.A, Look.InTexels(hit, glow.A), Look.HalfIn(hit, glow.A), Look.GlowOf), Look.Class(glow.B, Look.InTexels(hit, glow.B), Look.HalfIn(hit, glow.B), Look.GlowOf));
                differs = a is null || b is null ? null : a != b;
            }
            else continue;
            switch (differs)
            {
                case true: changed++; if (delta >= ChangeMargin) changedOk++; break;
                case false: same++; if (delta <= SameMargin) sameOk++; break;
            }
        }

        run.Log.Add($"relabel {cam.Name}: outside the label faces {outsideDiffer} of {outside} pixels differ; sites whose class changes {changedOk}/{changed} changed by at least {ChangeMargin}; sites whose class does not {sameOk}/{same} within {SameMargin}");
        if (outsideDiffer != 0) run.Note($"relabel {cam.Name}: {outsideDiffer} pixels outside the label faces differ from the frame before");
        if (changedOk != changed) run.Note($"relabel {cam.Name}: {changed - changedOk} of {changed} sites where the glyph changes did not change by {ChangeMargin} luma");
        if (sameOk != same) run.Note($"relabel {cam.Name}: {same - sameOk} of {same} sites where the glyph does not change changed by more than {SameMargin} luma");
        var need = cam.KeySites > 0 ? cam.KeySites : cam.ScreenSites;
        if (changed < need) run.Note($"relabel {cam.Name}: only {changed} sites where the glyph changes, at least {need} needed");
    }
}
