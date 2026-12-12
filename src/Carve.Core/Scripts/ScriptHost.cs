using System.Text.Json;

namespace Carve.Core.Scripts;

/// <summary>
/// What a running script calls for each tool statement (<see cref="ScriptInterpreter"/>). The interpreter knows no tool names:
/// the host decides whether the tool exists and what it does. Called on the interpreter's thread, one call at a time.
/// </summary>
public interface IScriptHost
{
    /// <summary>
    /// Runs one tool call: <see cref="ScriptStatement.Tool"/>, its arguments in the order written, each one JSON value (a literal
    /// number with its raw text, a computed one as shortest round-trip text), and the <see cref="ScriptStatement.Line"/> it stands on.
    /// </summary>
    ScriptToolAnswer Call(ScriptStatement call);

    /// <summary>
    /// Runs one <c>place</c> statement (T-288): the host places the part <paramref name="placement"/> names, and builds it, when it
    /// chooses to, by calling <see cref="ScriptPlacement.Build"/> with the host the body's tool calls and places are to go to
    /// (a scratch model at the origin, say). Gives null when the placement is done, or why it failed, which stops the run with
    /// <c>line L: message</c> at the place; a body that failed stops the run at the body's own line, whatever this gives.
    /// A host that places no parts keeps this default, which refuses.
    /// </summary>
    string? Place(ScriptPlacement placement) => "this runner places no parts";
}

/// <summary>
/// One <c>place(part: f(...), name: value, ...)</c> as its host receives it (T-288; D-8, <i>The language</i>).
/// </summary>
/// <param name="Part">The part function's name.</param>
/// <param name="PartArguments">Its arguments by value, a missing trailing one as its default, in the order declared: each one JSON value, its numbers as shortest round-trip text (<c>1.20</c> is <c>1.2</c>), as the body sees them.</param>
/// <param name="Key">The call key: lower-case hex SHA-256, equal for two calls exactly when their function, every fn and part it reaches, and their arguments are equal by value (D-8 gives its exact input).</param>
/// <param name="Arguments">place's other arguments, <c>part:</c> left out, in the order written, each one JSON value as a tool call's are.</param>
/// <param name="Line">The 1-based line of the <c>place</c>.</param>
/// <param name="Build">
/// Runs the part's body against the host given, on the caller's thread, counting against the run's steps: its tool calls go to
/// that host's <see cref="IScriptHost.Call"/> and its places to its <see cref="IScriptHost.Place"/>, so children nest. Gives
/// null, or the error that stopped the body. Call it only inside <see cref="IScriptHost.Place"/>, any number of times or none:
/// after Place returns it throws <see cref="InvalidOperationException"/>. A body that failed in any call stops the run, even if a later call succeeds.
/// </param>
public sealed record ScriptPlacement(
    string Part,
    IReadOnlyList<JsonElement> PartArguments,
    string Key,
    IReadOnlyList<(string Name, JsonElement Value)> Arguments,
    int Line,
    Func<IScriptHost, ScriptRunError?> Build);

/// <summary>A host's answer to one call: a <see cref="Result"/> (bound by <c>let r = tool(...)</c>), or an <see cref="Error"/> that stops the run.</summary>
public sealed record ScriptToolAnswer(JsonElement Result, string? Error)
{
    /// <summary>The call succeeded with this result.</summary>
    public static ScriptToolAnswer Ok(JsonElement result) => new(result, null);

    /// <summary>The call failed; the run stops with <c>line L: message</c>.</summary>
    public static ScriptToolAnswer Fail(string message) => new(default, message);
}

/// <summary>Why a run stopped, and on which 1-based line; 0 for a refusal of the caller's params that no line holds.</summary>
public sealed record ScriptRunError(int Line, string Message)
{
    /// <summary><c>line 4: division by zero</c>.</summary>
    public override string ToString() => Line > 0 ? $"line {Line}: {Message}" : Message;
}

/// <summary>The steps a run has taken, against <see cref="ScriptInterpreter.StepBudget"/>; one counter shared by a run and the runs it starts.</summary>
public sealed class ScriptSteps
{
    /// <summary>Steps taken so far.</summary>
    public int Taken { get; internal set; }
}
