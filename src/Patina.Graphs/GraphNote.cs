namespace Patina.Graphs;

/// <summary>
/// A note (T-388): something validation found that does not refuse the graph, naming its node and parameter as a fault
/// does. <see cref="Message"/> is the whole text, <c>nodes['label'].params['text']: IBMPlexSans-Bold.ttf has no glyph for
/// U+4E2D (at codepoint 3 of the text); it is drawn as .notdef</c>.
/// </summary>
public sealed record GraphNote(string Node, string Parameter, string Message)
{
    public override string ToString() => Message;
}
