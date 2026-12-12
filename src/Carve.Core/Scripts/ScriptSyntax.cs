namespace Carve.Core.Scripts;

// The syntax tree of a .carvescript (D-8, The language), as ScriptReader.Parse reads it. Every node carries the 1-based line and
// column (in chars) of its first character. The reader has already checked what can be checked without running: names resolve
// in scope, a param is never assigned, a fn's arity, a tool call only where one may stand. What is left is the interpreter's.

/// <summary>A node of the tree: where it starts in the text.</summary>
public abstract record ScriptNode(int Line, int Column);

/// <summary>A whole script: its top-level statements in order.</summary>
public sealed record ScriptProgram(IReadOnlyList<SyntaxStatement> Statements);

// ---- Statements

/// <summary>A statement. Two never share a line.</summary>
public abstract record SyntaxStatement(int Line, int Column) : ScriptNode(Line, Column);

/// <summary>A tool call standing as a statement (M-34's only statement).</summary>
public sealed record ToolStatement(ToolCall Call) : SyntaxStatement(Call.Line, Call.Column);

/// <summary><c>param name = literal</c>: top level, before any other statement. <see cref="Value"/> is a <see cref="NumberLiteral"/>, <see cref="StringLiteral"/> or <see cref="BoolLiteral"/>.</summary>
public sealed record ParamStatement(string Name, ScriptExpression Value, int Line, int Column) : SyntaxStatement(Line, Column);

/// <summary><c>let name = value</c>, block-scoped. <see cref="Value"/> may be a <see cref="ToolCall"/> (a named result), never inside a fn.</summary>
public sealed record LetStatement(string Name, ScriptExpression Value, int Line, int Column) : SyntaxStatement(Line, Column);

/// <summary><c>name = value</c>, reassigning a <c>let</c> in scope. Never a tool call.</summary>
public sealed record AssignStatement(string Name, ScriptExpression Value, int Line, int Column) : SyntaxStatement(Line, Column);

/// <summary><c>for name in from..to { body }</c>, <paramref name="To"/> exclusive; the variable is scoped to the body and may not be assigned.</summary>
public sealed record ForStatement(string Variable, ScriptExpression From, ScriptExpression To, IReadOnlyList<SyntaxStatement> Body, int Line, int Column) : SyntaxStatement(Line, Column);

/// <summary><c>if condition { then } else { otherwise }</c>. <see cref="Else"/> is empty with no <c>else</c>; an <c>else if</c> is an <see cref="Else"/> of one <see cref="IfStatement"/>.</summary>
public sealed record IfStatement(ScriptExpression Condition, IReadOnlyList<SyntaxStatement> Then, IReadOnlyList<SyntaxStatement> Else, int Line, int Column) : SyntaxStatement(Line, Column);

/// <summary><c>fn name(a, b) { body; return value }</c>: top level only; the body calls no tool and ends in its one <c>return</c>, held apart as <see cref="Return"/>.</summary>
public sealed record FnStatement(string Name, IReadOnlyList<string> Parameters, IReadOnlyList<SyntaxStatement> Body, ScriptExpression Return, int Line, int Column) : SyntaxStatement(Line, Column);

/// <summary>
/// <c>part name(a, b = 1) { body }</c>: top level only. The body may hold any statement but <c>param</c>, <c>fn</c> and <c>part</c>,
/// tool calls and <see cref="PlaceStatement"/> included; it sees its arguments, the fns, the parts and the built-ins, and has no
/// return: what it builds is the part. Each parameter's <c>Default</c> is null or a <see cref="NumberLiteral"/>,
/// <see cref="StringLiteral"/> or <see cref="BoolLiteral"/>, and every defaulted one follows every plain one.
/// </summary>
public sealed record PartStatement(string Name, IReadOnlyList<(string Name, ScriptExpression? Default)> Parameters, IReadOnlyList<SyntaxStatement> Body, int Line, int Column) : SyntaxStatement(Line, Column)
{
    /// <summary>How many arguments a call must give: the parameters with no default.</summary>
    public int Required => Parameters.Count(x => x.Default is null);
}

/// <summary>
/// <c>place(part: p, name: value, ...)</c>, the one statement that is no tool: top level or in a part's body, never in a fn.
/// Its arguments are named, in the order written; exactly one is <c>part</c>, whose value is a <see cref="PartCall"/> or a
/// <see cref="NameExpression"/> naming a let that holds one.
/// </summary>
public sealed record PlaceStatement(IReadOnlyList<(string Name, ScriptExpression Value)> Arguments, int Line, int Column) : SyntaxStatement(Line, Column);

// ---- Expressions

/// <summary>An expression.</summary>
public abstract record ScriptExpression(int Line, int Column) : ScriptNode(Line, Column);

/// <summary>A JSON number, kept as its raw text (a leading '-' written against the digits is part of it: <c>-0.5</c>), so it reaches a tool unchanged.</summary>
public sealed record NumberLiteral(string Raw, int Line, int Column) : ScriptExpression(Line, Column)
{
    /// <summary>The number <see cref="Raw"/> writes.</summary>
    public double Value => double.Parse(Raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>A JSON string: <see cref="Raw"/> as written, quotes and escapes included; <see cref="Value"/> decoded.</summary>
public sealed record StringLiteral(string Raw, string Value, int Line, int Column) : ScriptExpression(Line, Column);

/// <summary><c>true</c> or <c>false</c>.</summary>
public sealed record BoolLiteral(bool Value, int Line, int Column) : ScriptExpression(Line, Column);

/// <summary><c>null</c>.</summary>
public sealed record NullLiteral(int Line, int Column) : ScriptExpression(Line, Column);

/// <summary><c>[a, b]</c>.</summary>
public sealed record ListExpression(IReadOnlyList<ScriptExpression> Items, int Line, int Column) : ScriptExpression(Line, Column);

/// <summary><c>{"key": value}</c>, keys as written and in order (a repeated key is kept, as JSON keeps it).</summary>
public sealed record ObjectExpression(IReadOnlyList<(StringLiteral Key, ScriptExpression Value)> Fields, int Line, int Column) : ScriptExpression(Line, Column);

/// <summary>A name in scope: a <c>param</c>, <c>let</c>, loop variable or fn argument (never a fn or built-in, which are only called).</summary>
public sealed record NameExpression(string Name, int Line, int Column) : ScriptExpression(Line, Column);

/// <summary><c>target.field</c>.</summary>
public sealed record FieldExpression(ScriptExpression Target, string Field, int Line, int Column) : ScriptExpression(Line, Column);

/// <summary><c>target[index]</c>.</summary>
public sealed record IndexExpression(ScriptExpression Target, ScriptExpression Index, int Line, int Column) : ScriptExpression(Line, Column);

/// <summary><c>f(x, y)</c>: positional arguments to a <c>fn</c> declared above, or to a built-in (<see cref="ScriptReader.Builtins"/>), the count checked.</summary>
public sealed record CallExpression(string Function, IReadOnlyList<ScriptExpression> Arguments, int Line, int Column) : ScriptExpression(Line, Column);

/// <summary><c>-x</c> or <c>not x</c>; <see cref="Operator"/> is <c>"-"</c> or <c>"not"</c>.</summary>
public sealed record UnaryExpression(string Operator, ScriptExpression Operand, int Line, int Column) : ScriptExpression(Line, Column);

/// <summary><c>left op right</c>; <see cref="Operator"/> is one of <c>+ - * / % == != &lt; &lt;= &gt; &gt;= and or</c>. Line and column are the left operand's.</summary>
public sealed record BinaryExpression(string Operator, ScriptExpression Left, ScriptExpression Right, int Line, int Column) : ScriptExpression(Line, Column);

/// <summary>
/// <c>tool(name: value, ...)</c> or <c>tool()</c>: a call to a name that is no fn or built-in. Stands only as a statement
/// (<see cref="ToolStatement"/>) or as a <see cref="LetStatement"/>'s whole value. The script knows no tool list; whether the tool exists is the runner's business.
/// </summary>
public sealed record ToolCall(string Tool, IReadOnlyList<(string Name, ScriptExpression Value)> Arguments, int Line, int Column) : ScriptExpression(Line, Column);

/// <summary>
/// <c>window(1.2, 1.4)</c>: a call to a <c>part</c> declared above, its arguments positional, a missing trailing one taking its
/// default. Its value is a part, which stands only as <see cref="PlaceStatement"/>'s <c>part:</c> or as a let's whole value.
/// </summary>
public sealed record PartCall(string Part, IReadOnlyList<ScriptExpression> Arguments, int Line, int Column) : ScriptExpression(Line, Column);
