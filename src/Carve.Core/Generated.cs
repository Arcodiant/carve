namespace Carve.Core;

/// <summary>
/// One parameter of a <see cref="GeneratedRun"/>: its name and its value as the run used it, the call's value merged over
/// the script's default (M-35, T-244). The value is a finite <see cref="double"/>, a <see cref="string"/> or a <see cref="bool"/>.
/// </summary>
public sealed record GeneratedParam
{
    /// <exception cref="ArgumentException">The name is empty, or the value is not a finite number, a string or a bool.</exception>
    public GeneratedParam(string name, object value)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (value is not (string or bool) && !(value is double d && double.IsFinite(d)))
            throw new ArgumentException($"the parameter '{name}' is {value?.GetType().Name ?? "null"}; a parameter is a finite number, a string or a bool", nameof(value));
        Name = name;
        Value = value;
    }

    public string Name { get; }

    /// <summary>A finite <see cref="double"/>, a <see cref="string"/> or a <see cref="bool"/>.</summary>
    public object Value { get; }
}

/// <summary>A mesh a <see cref="GeneratedRun"/> made: its name and its <see cref="CarveFile.MeshHash"/> when the run ended.</summary>
public sealed record GeneratedMesh(string Name, string Hash);

/// <summary>
/// One placement a run made (M-36, T-289): the placement's name (<c>window_north</c>, or <c>window_north/glass</c> for a child),
/// the part function it called, that call's arguments as JSON text kept as given, the call key (64 lowercase hex digits, opaque
/// here: the script language computes it), and the owner part it is an instance of, or null when it owns the geometry.
/// </summary>
public sealed record GeneratedPlacement(string Name, string Function, string Args, string CallKey, string? InstanceOf = null)
{
    /// <summary>What is wrong with the placement, or null.</summary>
    internal string? Problem()
    {
        if (string.IsNullOrEmpty(Name)) return "a placement's name is empty";
        if (string.IsNullOrEmpty(Function)) return $"the placement '{Name}' names no part function";
        if (InstanceOf is { Length: 0 }) return $"the placement '{Name}' is an instance of an empty name";
        if (!GeneratedRun.IsSha256(CallKey)) return $"the call key of '{Name}' is not a SHA-256: 64 lowercase hex digits";
        try { System.Text.Json.JsonDocument.Parse(Args ?? "").Dispose(); }
        catch (System.Text.Json.JsonException) { return $"the arguments of '{Name}' are not JSON"; }
        return null;
    }
}

/// <summary>
/// One run of a script that made meshes (M-35, T-244): the script's absolute path, the SHA-256 of its bytes as lowercase
/// hex, its parameters in order, and the meshes it made. A run naming a mesh the model does not hold is kept: the mesh may
/// have been deleted by hand. Equal by value, its lists element by element.
/// </summary>
public sealed class GeneratedRun : IEquatable<GeneratedRun>
{
    /// <exception cref="ArgumentException">The path is not absolute, the hash is not 64 lowercase hex digits, or a name is empty or given twice.</exception>
    public GeneratedRun(string script, string sha256, IReadOnlyList<GeneratedParam> parameters, IReadOnlyList<GeneratedMesh> meshes, IReadOnlyList<GeneratedPlacement>? placements = null)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(meshes);
        placements ??= [];
        if (Problem(script, sha256, parameters, meshes, placements) is { } problem) throw new ArgumentException(problem.Problem, problem.Field);
        Script = Path.GetFullPath(script);
        Sha256 = sha256;
        Params = [.. parameters];
        Meshes = [.. meshes];
        Placements = [.. placements];
    }

    /// <summary>The script's absolute path.</summary>
    public string Script { get; }

    /// <summary>The SHA-256 of the script's bytes when it ran, 64 lowercase hex digits.</summary>
    public string Sha256 { get; }

    public IReadOnlyList<GeneratedParam> Params { get; }

    public IReadOnlyList<GeneratedMesh> Meshes { get; }

    /// <summary>The placements the run made (M-36), in order; empty for a run of no part functions. Written to the file only when present.</summary>
    public IReadOnlyList<GeneratedPlacement> Placements { get; }

    /// <summary>
    /// The run without the meshes <paramref name="drop"/> picks and the placements of those names (RV-157 P2: a detached owner is
    /// hand-made, its instances still the run's): itself when it picks no mesh, null when neither a mesh nor a placement is left.
    /// </summary>
    public GeneratedRun? Without(Func<string, bool> drop)
    {
        if (!Meshes.Any(g => drop(g.Name))) return this;
        List<GeneratedMesh> meshes = [.. Meshes.Where(g => !drop(g.Name))];
        List<GeneratedPlacement> placements = [.. Placements.Where(p => !drop(p.Name))];
        return meshes.Count == 0 && placements.Count == 0 ? null : new GeneratedRun(Script, Sha256, Params, meshes, placements);
    }

    /// <summary>The first problem with a run's fields, named by field (<c>script</c>, <c>sha256</c>, <c>params</c>, <c>meshes</c>), or null.</summary>
    internal static (string Field, string Problem)? Problem(string? script, string? sha256, IReadOnlyList<GeneratedParam> parameters, IReadOnlyList<GeneratedMesh> meshes, IReadOnlyList<GeneratedPlacement> placements)
    {
        if (string.IsNullOrEmpty(script) || !Path.IsPathFullyQualified(script)) return ("script", $"the script path '{script}' is not absolute");
        if (!IsSha256(sha256))
            return ("sha256", $"'{sha256}' is not a SHA-256: 64 lowercase hex digits");
        if (parameters.Any(p => p is null)) return ("params", "a parameter is null");
        if (parameters.GroupBy(p => p.Name, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1) is { } twice)
            return ("params", $"the parameter '{twice.Key}' is given twice");
        if (meshes.FirstOrDefault(m => m is null || Model.NameProblem(m.Name) is not null || !IsSha256(m.Hash)) is { } bad)
            return ("meshes", bad is null ? "a mesh is null" : Model.NameProblem(bad.Name) ?? $"the hash of '{bad.Name}' is not a SHA-256");
        if (meshes.GroupBy(m => m.Name, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1) is { } again)
            return ("meshes", $"the mesh '{again.Key}' is given twice");
        foreach (var p in placements)
            if (p is null) return ("placements", "a placement is null");
            else if (p.Problem() is { } why) return ("placements", why);
        if (placements.GroupBy(p => p.Name, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1) is { } placedTwice)
            return ("placements", $"the placement '{placedTwice.Key}' is given twice");
        return null;
    }

    /// <summary>Whether <paramref name="hex"/> is 64 lowercase hex digits.</summary>
    internal static bool IsSha256(string? hex) => hex is { Length: 64 } && hex.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    public bool Equals(GeneratedRun? other) => other is not null && Script == other.Script && Sha256 == other.Sha256
        && Params.SequenceEqual(other.Params) && Meshes.SequenceEqual(other.Meshes) && Placements.SequenceEqual(other.Placements);

    public override bool Equals(object? obj) => Equals(obj as GeneratedRun);

    public override int GetHashCode() => HashCode.Combine(Script, Sha256, Params.Count, Meshes.Count);
}
