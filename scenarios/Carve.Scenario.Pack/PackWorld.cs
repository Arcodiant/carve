using System.Numerics;
using System.Text.Json;
using Carve.Debug;
using static Carve.Scenario.Shed.Checks;

namespace Carve.Scenario.Pack;

/// <summary>One mesh as <c>get_mesh</c> gives it: positions, face loops and the UVs of the mapped faces, with the raw UV text kept to compare exactly.</summary>
internal sealed record PackMesh(string Name, Vector3[] V, int[][] F, Dictionary<int, Vector2[]> Uv, string UvText)
{
    /// <summary>A planar face's area: half the length of its Newell normal.</summary>
    public double Area3(int f) => Normal(f).Length() / 2;

    public Vector3 Normal(int f)
    {
        var n = Vector3.Zero;
        var loop = F[f];
        for (var i = 0; i < loop.Length; i++)
        {
            Vector3 a = V[loop[i]], b = V[loop[(i + 1) % loop.Length]];
            n += new Vector3((a.Y - b.Y) * (a.Z + b.Z), (a.Z - b.Z) * (a.X + b.X), (a.X - b.X) * (a.Y + b.Y));
        }

        return n;
    }

    /// <summary>The signed shoelace area of a face's UVs: its sign is the winding.</summary>
    public double AreaUv(int f)
    {
        var uv = Uv[f];
        double s = 0;
        for (var i = 0; i < uv.Length; i++) s += uv[i].X * uv[(i + 1) % uv.Length].Y - uv[(i + 1) % uv.Length].X * uv[i].Y;
        return s / 2;
    }

    public (Vector2 Min, Vector2 Max) Bounds(int f) => (Uv[f].Aggregate(Vector2.Min), Uv[f].Aggregate(Vector2.Max));
}

internal static class PackWorld
{
    public static readonly string? Break = Environment.GetEnvironmentVariable("CARVE_PACK_BREAK") is { Length: > 0 } b ? b : null;

    public const int TileSize = 1024;
    public static readonly string[] Packed = ["housing", "deck", "door_a"];

    /// <summary>The deck's end faces, found by their normals (T-353's As built names the ids): x = -0.25 and x = +0.25.</summary>
    public static (int Negative, int Positive) DeckEnds(PackMesh deck) =>
        (Enumerable.Range(0, deck.F.Length).Single(f => deck.Normal(f).X < -0.01f), Enumerable.Range(0, deck.F.Length).Single(f => deck.Normal(f).X > 0.01f));

    public static async Task<PackMesh> ReadAsync(ScenarioDriver driver, string name)
    {
        var mesh = await CallJsonAsync(driver, "get_mesh", new { mesh = name });
        var v = mesh.GetProperty("vertices").EnumerateArray().Select(p => new Vector3(p.GetProperty("at")[0].GetSingle(), p.GetProperty("at")[1].GetSingle(), p.GetProperty("at")[2].GetSingle())).ToArray();
        var f = mesh.GetProperty("faces").EnumerateArray().Select(p => p.GetProperty("vertices").EnumerateArray().Select(x => x.GetInt32()).ToArray()).ToArray();
        var uv = new Dictionary<int, Vector2[]>();
        var text = "-";
        if (mesh.TryGetProperty("uvs", out var list))
        {
            text = list.GetRawText();
            foreach (var e in list.EnumerateArray()) uv[e.GetProperty("face").GetInt32()] = e.GetProperty("uv").EnumerateArray().Select(p => new Vector2(p[0].GetSingle(), p[1].GetSingle())).ToArray();
        }

        return new PackMesh(name, v, f, uv, text);
    }

    public static async Task<Dictionary<string, PackMesh>> ReadAllAsync(ScenarioDriver driver)
    {
        var all = new Dictionary<string, PackMesh>();
        foreach (var name in Packed) all[name] = await ReadAsync(driver, name);
        return all;
    }

    /// <summary>Every mesh's UV text equal to the snapshot's, or a note.</summary>
    public static async Task SameUvs(ScenarioDriver driver, string what, Dictionary<string, PackMesh> expected)
    {
        foreach (var (name, mesh) in expected) Equal($"{what}: {name}'s UVs", mesh.UvText, (await ReadAsync(driver, name)).UvText);
    }

    /// <summary>A file of samples/, found above the build folder.</summary>
    public static string Sample(string name)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Carve.slnx"))) directory = directory.Parent;
        return Path.Combine(directory?.FullName ?? throw new InvalidOperationException("Carve.slnx was not found above " + AppContext.BaseDirectory), "samples", name);
    }

    /// <summary>The packed call's arguments: the three meshes and the one share, at the defaults. The breaks <c>share-ignored</c> and <c>density-keep</c> change what the scenario asks, never the product.</summary>
    public static object PackArguments(PackMesh deck)
    {
        var (a, b) = DeckEnds(deck);
        var share = new[] { new[] { new { mesh = "deck", face = a }, new { mesh = "deck", face = b } } };
        return Break switch
        {
            "share-ignored" => new { meshes = Packed },
            "density-keep" => new { meshes = Packed, share, density = "keep" },
            _ => new { meshes = Packed, share },
        };
    }

    /// <summary>State shared by the stages: the model before the pack, after it, and the run's numbers.</summary>
    public static Dictionary<string, PackMesh> Before = [], After = [];

    public static JsonElement Result;

    /// <summary>Frames 1 and 3, which later frames are held against, and the cells measured on frame 1.</summary>
    public static ScenarioFrame? BeforeChecker, AfterChecker, BeforeMaterial;

    public static (CellSizes.Cells Housing, CellSizes.Cells Deck) BeforeCells;
}
