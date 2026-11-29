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
}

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
