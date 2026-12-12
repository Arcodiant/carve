using System.Security.Cryptography;
using System.Text;

namespace Carve.Core.Scripts;

/// <summary>
/// The call key of a part call (T-288; D-8, <i>The language</i>): lower-case hex SHA-256 of a UTF-8 text of items, each
/// <c>decl N</c> or <c>arg N</c> and a newline, followed by its N bytes of UTF-8. The <c>decl</c> items come first: the canonical text of the
/// part's declaration, then of every fn and part it reaches (through its body and theirs), by name in ordinal order. The
/// <c>arg</c> items follow: each argument's JSON as the host receives it, defaults filled, in the order declared.
/// The canonical text is the tree printed back with no comment, no line or column, one statement per line, every operator
/// application in parentheses and every literal as its raw text, so it changes only when the declaration's meaning can.
/// </summary>
internal static class ScriptPartKey
{
    public static string Key(PartStatement part, IReadOnlyDictionary<string, FnStatement> fns, IReadOnlyDictionary<string, PartStatement> parts, IReadOnlyList<string> arguments)
    {
        using var prefix = Prefix(part, fns, parts);
        return Key(prefix, arguments);
    }

    /// <summary>How many declaration prefixes this thread has printed; a test's view of <see cref="Prefix"/>'s cost.</summary>
    [ThreadStatic] internal static int Printed;

    /// <summary>The hash with the <c>decl</c> items in, which a run keeps per part (RV-157 L3) so a place hashes only its arguments.</summary>
    internal static IncrementalHash Prefix(PartStatement part, IReadOnlyDictionary<string, FnStatement> fns, IReadOnlyDictionary<string, PartStatement> parts)
    {
        Printed++;
        var input = new StringBuilder();
        foreach (var text in Declarations(part, fns, parts))
            input.Append("decl ").Append(Encoding.UTF8.GetByteCount(text)).Append('\n').Append(text);
        var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes(input.ToString()));
        return hash;
    }

    /// <summary>The key of <paramref name="prefix"/>'s declarations and these arguments; <paramref name="prefix"/> is left as it was.</summary>
    internal static string Key(IncrementalHash prefix, IReadOnlyList<string> arguments)
    {
        var input = new StringBuilder();
        foreach (var json in arguments)
            input.Append("arg ").Append(Encoding.UTF8.GetByteCount(json)).Append('\n').Append(json);
        using var hash = prefix.Clone();
        hash.AppendData(Encoding.UTF8.GetBytes(input.ToString()));
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    /// <summary>The part's canonical text, then each fn and part it reaches, by name.</summary>
    internal static List<string> Declarations(PartStatement part, IReadOnlyDictionary<string, FnStatement> fns, IReadOnlyDictionary<string, PartStatement> parts)
    {
        var own = new Printer(fns);
        own.Statement(part);
        var reached = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var pending = new Queue<string>(own.Reached);
        while (pending.TryDequeue(out var name))
        {
            if (name == part.Name || reached.ContainsKey(name))
                continue;
            var printer = new Printer(fns);
            printer.Statement(fns.TryGetValue(name, out var fn) ? fn : parts[name]);
            reached[name] = printer.Text.ToString();
            foreach (var next in printer.Reached)
                pending.Enqueue(next);
        }
        return [own.Text.ToString(), .. reached.Values];
    }

    private sealed class Printer(IReadOnlyDictionary<string, FnStatement> fns)
    {
        public readonly StringBuilder Text = new();
        public readonly List<string> Reached = [];

        public void Statement(SyntaxStatement s)
        {
            switch (s)
            {
                case PartStatement part:
                    Text.Append("part ").Append(part.Name).Append('(');
                    Each(part.Parameters, x =>
                    {
                        Text.Append(x.Name);
                        if (x.Default is { } fallback)
                        {
                            Text.Append(" = ");
                            Expression(fallback);
                        }
                    });
                    Text.Append(") {\n");
                    Block(part.Body);
                    Text.Append("}\n");
                    break;
                case FnStatement fn:
                    Text.Append("fn ").Append(fn.Name).Append('(').AppendJoin(", ", fn.Parameters).Append(") {\n");
                    Block(fn.Body);
                    Text.Append("return ");
                    Expression(fn.Return);
                    Text.Append("\n}\n");
                    break;
                case ParamStatement p:
                    Text.Append("param ").Append(p.Name).Append(" = ");
                    Expression(p.Value);
                    Text.Append('\n');
                    break;
                case LetStatement l:
                    Text.Append("let ").Append(l.Name).Append(" = ");
                    Expression(l.Value);
                    Text.Append('\n');
                    break;
                case AssignStatement a:
                    Text.Append(a.Name).Append(" = ");
                    Expression(a.Value);
                    Text.Append('\n');
                    break;
                case ToolStatement t:
                    Expression(t.Call);
                    Text.Append('\n');
                    break;
                case PlaceStatement pl:
                    Named("place", pl.Arguments);
                    Text.Append('\n');
                    break;
                case ForStatement f:
                    Text.Append("for ").Append(f.Variable).Append(" in ");
                    Expression(f.From);
                    Text.Append("..");
                    Expression(f.To);
                    Text.Append(" {\n");
                    Block(f.Body);
                    Text.Append("}\n");
                    break;
                case IfStatement i:
                    // An else-if chain is printed in a loop, so its length never reaches the stack.
                    Text.Append("if ");
                    Expression(i.Condition);
                    Text.Append(" {\n");
                    Block(i.Then);
                    while (i.Else is [IfStatement next])
                    {
                        Text.Append("} else if ");
                        Expression(next.Condition);
                        Text.Append(" {\n");
                        Block(next.Then);
                        i = next;
                    }
                    if (i.Else.Count > 0)
                    {
                        Text.Append("} else {\n");
                        Block(i.Else);
                    }
                    Text.Append("}\n");
                    break;
                default:
                    throw new ArgumentException($"no canonical text for {s.GetType().Name}");
            }
        }

        private void Block(IReadOnlyList<SyntaxStatement> statements)
        {
            foreach (var s in statements)
                Statement(s);
        }

        private void Named(string name, IReadOnlyList<(string Name, ScriptExpression Value)> arguments)
        {
            Text.Append(name).Append('(');
            Each(arguments, a =>
            {
                Text.Append(a.Name).Append(": ");
                Expression(a.Value);
            });
            Text.Append(')');
        }

        private void Positional(string name, IReadOnlyList<ScriptExpression> arguments)
        {
            Text.Append(name).Append('(');
            Each(arguments, Expression);
            Text.Append(')');
        }

        private void Each<T>(IReadOnlyList<T> items, Action<T> write)
        {
            for (var i = 0; i < items.Count; i++)
            {
                if (i > 0) Text.Append(", ");
                write(items[i]);
            }
        }

        private void Expression(ScriptExpression e)
        {
            switch (e)
            {
                case NumberLiteral n: Text.Append(n.Raw); break;
                case StringLiteral s: Text.Append(s.Raw); break;
                case BoolLiteral b: Text.Append(b.Value ? "true" : "false"); break;
                case NullLiteral: Text.Append("null"); break;
                case NameExpression n: Text.Append(n.Name); break;
                case ListExpression l:
                    Text.Append('[');
                    Each(l.Items, Expression);
                    Text.Append(']');
                    break;
                case ObjectExpression o:
                    Text.Append('{');
                    Each(o.Fields, f =>
                    {
                        Text.Append(f.Key.Raw).Append(": ");
                        Expression(f.Value);
                    });
                    Text.Append('}');
                    break;
                case FieldExpression f:
                    Expression(f.Target);
                    Text.Append('.').Append(f.Field);
                    break;
                case IndexExpression x:
                    Expression(x.Target);
                    Text.Append('[');
                    Expression(x.Index);
                    Text.Append(']');
                    break;
                case CallExpression c:
                    if (fns.ContainsKey(c.Function))
                        Reached.Add(c.Function);
                    Positional(c.Function, c.Arguments);
                    break;
                case PartCall pc:
                    Reached.Add(pc.Part);
                    Positional(pc.Part, pc.Arguments);
                    break;
                case ToolCall t:
                    Named(t.Tool, t.Arguments);
                    break;
                case UnaryExpression u:
                    Text.Append('(').Append(u.Operator).Append(u.Operator == "not" ? " " : "");
                    Expression(u.Operand);
                    Text.Append(')');
                    break;
                case BinaryExpression b:
                    // A left-deep chain is printed from its leftmost operand in a loop, so its length never reaches the stack.
                    var spine = new Stack<BinaryExpression>([b]);
                    var leftmost = b.Left;
                    while (leftmost is BinaryExpression inner)
                    {
                        spine.Push(inner);
                        leftmost = inner.Left;
                    }
                    Text.Append('(', spine.Count);
                    Expression(leftmost);
                    while (spine.TryPop(out var x))
                    {
                        Text.Append(' ').Append(x.Operator).Append(' ');
                        Expression(x.Right);
                        Text.Append(')');
                    }
                    break;
                default:
                    throw new ArgumentException($"no canonical text for {e.GetType().Name}");
            }
        }
    }
}
