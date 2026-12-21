---
description: >-
  text draws a string in a named font into an antialiased greyscale mask, laid out and clipped in a UV box; a missing glyph is drawn as .notdef and named in validation's new notes; the legend and screen samples
---
# T-388 — The text node

**Status:** In Progress

**Pri:** P1

**Milestone:** M-47

**Batch:** — (standalone)

**Depends on:** T-386, T-387

**Verify:** patina-unit, patina-regression, scenario-patina, scenario-patina-library-1, scenario-patina-library-2

## Goal

A Patina node, `text`, that draws a string in a font the graph names into an antialiased greyscale mask, the same
at every tile size and output size. It feeds the existing nodes, so one string can drive ink, roughness or a glow.
Two samples show it: a key legend and a screen label.

## Scope

- **`src/Patina.Graphs/Nodes/TextNode.cs`**, registered in `NodeRegistry`'s built-ins. It has no inputs and one
  grey output, `out`. Format: the node type is held from version 2, as T-240's `image` is (`TexGraphFormat.Current`).
  The parameters are the agreed sketch (M-47's file):
  - `text`: `ParamSpec.String` (T-387), at most 512 characters, default `"Text"`.
  - `font`: `ParamSpec.FilePath("font", "a .ttf or .otf file")`.
    - Resolved against the graph's folder, as `image`'s `path` is.
    - Read and parsed (T-386's `FontFace`) by `GraphValidator`, so a missing, unreadable or refused file is a fault
      on `font`, and a `text` node with no `font` is a fault naming it.
    - Listed in `GraphValidator.Files`, so carve's slot hash and patina's `open` list it.
  - `size`: the em height as a fraction of the image height, 0.005 to 1, default 0.1.
  - `box`: `Floats`, exactly 4, each 0 to 1, default `[0, 0, 1, 1]`, read as `[x, y, w, h]` with y down, as texels
    are. `w` or `h` of 0, `x + w > 1` and `y + h > 1` are each a fault (`CheckParameters`).
  - `align`: `left`, `centre` or `right`, default `centre`.
  - `valign`: `top`, `middle` or `bottom`, default `middle`.
  - `spacing`: a fraction of the em, −0.5 to 1, default 0.
  - There is no `weight`: the font file is the weight (the person's ruling).
- **Drawing.**
  - Lay the string out once per evaluation with T-386's `TextLayout`, in UV units. Do it at validation, or lazily
    per call, but it must not be state on the shared node type.
  - Each glyph is rasterised by stb as antialiased coverage at the output's pixel scale, with the sub-pixel shift of
    its pen position. Its bitmap depends only on the glyph, the scale and the shift, never on the tile, so a texel is
    the same in every tile.
  - Coverage is the 8-bit value / 255.
  - Where glyphs overlap, take the larger coverage.
  - A texel whose centre lies outside `box` is 0: **clipped, never wrapped**. A glyph crossing the image edge does
    not reappear on the far side, unlike every pattern node.
  - `InputRect` is moot (no inputs). The node must be safe under M-40's parallel strips: no shared mutable state.
- **Validation notes**, a new non-refusing list beside the faults. The person ruled that a missing glyph is drawn as
  `.notdef` and named, not refused. `GraphValidator` gains `Notes`, each naming its node and parameter in the faults'
  form:
  - a missing glyph: `nodes['label'].params['text']: IBMPlexSans-Bold.ttf has no glyph for U+4E2D (character 3); it
    is drawn as .notdef`;
  - lines that fall outside the box's height, clipped: `... 1 of 3 lines falls below the box and is not drawn`;
  - a glyph wider than the box.
  - patina shows the notes in `get_graph`, `open`, `export`, `swatch` (its result, not its picture) and `check` (its
    existing `notes`).
  - **Do not add description text to make room for this.** The budgets at planning (2026-12-20) were `define_graph`
    3,675, `export` 3,679, `check` 3,679, `swatch` 3,666 and `get_graph` 2,280, against 3,686. Results may carry
    `notes` without a sentence in the description; the `nodes` text for `text` says that notes are given.
  - carve shows them in T-390.
- **`nodes`**: a catalogue entry for `text` with a worked example run as written by `NodeToolTests`, and
  `define_graph`'s index of types gains `text`. Measure it: 11 characters were free at planning. If it does not fit,
  move index text into `nodes`. Do not raise the cap.
- **Samples**, through `tools/Patina.SampleGraphs`. Both graphs use `../fonts/IBMPlexSans-Bold.ttf` (T-386) and
  expose a string parameter `label` driving `text.text` (T-387).
  - **`samples/graphs/legend.texgraph`**, size 256: `text` `"A"`, `size` 0.6, centred in `box` `[0.1, 0.1, 0.8,
    0.8]`, outputs:
    - `base_colour`: a `blend` of light plastic `#d8d4c8` and dark ink `#202020` by the mask;
    - `roughness`: 0.6 on plastic and 0.3 on ink.
  - **`samples/graphs/screen.texgraph`**, size 512: `text` `"SATURN"`, `size` 0.22, centred in `[0.05, 0.25, 0.9,
    0.5]`, outputs:
    - `base_colour`: dark glass `#0c1410`;
    - a named grey-to-colour output `glow`: the mask through `gradient_map`, black to phosphor green `#40ff70`.
  - Their PNGs go in `samples/graphs/legend/` and `screen/`.
  - **Show the person the exported PNGs** (base colour, roughness and glow) before committing them. The look is
    theirs to approve. Stop for that ruling; a second agent picks up after it.
- **Tests**, `tests/Patina.Graphs.Tests/TextNodeTests.cs` (`unit`) and `TextSamplesTests.cs`:
  - **The canary.** `SATURN` in Plex Sans Bold, at 256 and the screen sample's parameters: the SHA-256 of the
    mask's bytes (each texel's coverage × 255, rounded, row-major) is pinned. Its message says that a change means
    the rasteriser's bytes moved (an engine bump raising StbTrueTypeSharp, or a .NET change), and that it goes back
    to the person, never re-taken silently. This is D-7's determinism canary for text (M-47's file).
  - **By hand**:
    - a texel in the middle of `T`'s stem is 1;
    - a texel between letters is 0;
    - the ink's bounding box in texels equals the layout's glyph boxes scaled, within one texel;
    - mean coverage at 256, 512 and 1024 agrees within 2 %.
  - **Tiling**: equal at every tile size and cap, as `EvaluationTests` holds the other nodes.
  - **Clipping**:
    - a box narrower than the text clips at its edge, with nothing past it;
    - a string placed across the right edge of the image leaves column 0 empty.
  - **Notes**:
    - a missing glyph drawn as `.notdef` (its ink present) and noted;
    - overflowing lines noted and not drawn;
    - a graph with notes still evaluates, and `check` is not refused.
  - **Faults**: no `font`, a missing file, a `.ttc`, a non-font, an empty `text`, a bad `box`.
  - **Driven by `label`**: `"B"` through `WithOverrides` equals a graph with `text: "B"` written in.
  - **Samples**: the PNGs equal the graphs; `CheckSamplesTests` runs clean on both. If a `check` rule flags a label
    as not tiling or as one value, stop and ask the person; do not loosen the rule.
  - **Breaks**, each of which must fail:
    - the mask wrapped at the edge;
    - glyphs added instead of maxed;
    - the box ignored;
    - layout in pixels;
    - the sub-pixel shift dropped;
    - kerning off.
  - **Time and memory.** Time the screen sample at 4096 and `SATURN` at size 1 at 8192. Record the figures, with the
    machine's load, under `### As built`. Add an 8192 export of a `text` graph to `ExportBoundedMemoryTests` (or a
    sibling `regression` class), holding the 2 GB peak. If a glyph rasterised once per tile it touches is too slow,
    stop and ask before adding a glyph cache: shared mutable state is a design question (M-40).
- **User docs**:
  - `guide/patina/nodes.md`: the `text` section with an example, fonts by path, UV units, clipping and notes;
  - `guide/patina/samples.md`: the two samples;
  - `guide/tools.md`: only if a row's text changes.

## Notes

- **Ruled by the person at planning (2026-12-20):**
  - the agreed parameters and clipping (the sketch);
  - UV units;
  - no default font;
  - weight is the file;
  - a missing glyph is `.notdef` plus a note;
  - Plex Sans Bold is the sample font;
  - full GPOS kerning (T-386).
- **Planner's defaults**, to go back to the person if they will not hold:
  - `size` 0.005 to 1;
  - `text` at most 512 characters;
  - the 2 % mean-coverage agreement;
  - the sample colours above, until the person approves the PNGs.
- **This task decides two things others build on**: the notes list (`GraphValidator.Notes`, its wording and form)
  and the node's parameters. T-390 shows the notes in carve, and T-389 and T-391 script against both. Write the
  exact note texts, the `Notes` API and the canary's hash under `### As built`.
- **It is heavy**: a node, a validator path, five tools' results, two samples and a ruling. Give it Opus. Plan two
  agents, the second after the person's look ruling (M-29 lesson: count on stops).
- **Byte-comparing checks that must not move**: every sample's PNG tests and scenario-patina's export comparisons.
  No existing graph changes. If one does, stop.
- **Files**: `TextNode.cs`, `NodeRegistry`, `TexGraphFile.cs` (the format line), `GraphValidator.cs` (fonts and
  notes), patina's `ToolSupport` and the five tools' result code, `NodeCatalogue`, define_graph's index,
  `tools/Patina.SampleGraphs/Program.cs` if a sample needs listing, `samples/graphs/legend*` and `screen*`, the tests
  and the guide pages. T-390 runs after this task.

### Hand-off

Agent 1 ran on Opus 5.5 (claude-opus-5-5). It stopped at its checkpoint (about 60 tool calls), with the look ruling
still to come. Nothing it wrote is outside the worktree except the candidate PNGs below.

**Done (committed):**
- `src/Patina.Graphs/Nodes/TextNode.cs`, registered in `NodeRegistry`; version 2 in `TexGraphFormat.Current`. Its
  parameters are the sketch's: `text` (String, 512, `"Text"`), `font` (FilePath), `size` 0.005..1 (0.1), `box` (4 floats
  in 0..1, `[0, 0, 1, 1]`), `align` (`centre`), `valign` (`middle`), `spacing` −0.5..1 (0). `CheckParameters` faults
  `w` or `h` of 0, `x + w > 1` and `y + h > 1` on `box`.
- `Fonts/TextPlan.cs`: the layout, made once per graph by `GraphValidator` and held on that node's `NodeParameters`
  (`internal TextPlan? TextPlan`), never on the shared type. `aspect` is passed as 1: a graph is square (one `size`),
  so no output is non-square today. `FontFace.GlyphBox` was added so a glyph that misses a tile is skipped without
  rasterising it. Glyphs are still rasterised once for each tile they touch. There is no cache.
- A line is drawn when the middle of its ascent-to-descent band lies inside the box's height. Otherwise it is not
  drawn and is noted ("above" or "below").
- `GraphValidator`: `ReadFont` (as `ReadImage` reads PNGs, with a per-validation font cache in `NodeBudget`), the font
  in `Files`, nested fonts carried through `Expand`.
  - **`GraphValidator.Notes(graph, registry)`** returns `IReadOnlyList<GraphNote>`, where `GraphNote(string Node,
    string Parameter, string Message)` and `Message` is the whole text. The note texts:
    - `nodes['t'].params['text']: IBMPlexSans-Bold.ttf has no glyph for U+4E2D (character 2); it is drawn as .notdef`
      (once per codepoint, at its first character, counted from 1 in codepoints);
    - `nodes['t'].params['text']: 2 of 3 lines fall below the box and are not drawn` (`1 of 3 lines falls ... and is
      not drawn`; also `above`);
    - `nodes['t'].params['text']: the glyph for U+0057 'W' (character 1) is wider than the box; it is clipped`
      (printable ASCII shows the character, the rest only `U+XXXX`).
- patina: `ToolSupport.Notes` and `NoteLines`. Each note is a `note: ...` line in get_graph (before the graph text),
  open and export (at the end); `; note: ...` in swatch's caption (not its picture); and an entry in check's `notes`.
  No description changed except define_graph's index.
- `nodes`: `text`'s entry with a worked example (`NodeCatalogue.WorkedText`, run by `NodeToolTests`, with the font
  copied beside it). The index gained `text (a string's mask)`. To fit (it measured 3,702), it was trimmed: stripes'
  gist is now `bands`, gradient_map's `colour a grey` and input's `an input of this graph`. define_graph now measures
  at most 3,686 (`NodeToolTests` pass).
- Samples: `samples/graphs/legend.texgraph` and `screen.texgraph` (canonical form, so `text` is carried by the
  `label` parameter) and their PNGs, made by `tools/Patina.SampleGraphs`. No other graph or PNG changed. The
  `--canonical` run rewrote the other graphs' line endings only, and those were restored.
- Tests, all passing: `TextNodeTests` (canary, by hand, tiling, clipping, notes, faults, `label` through
  `WithOverrides`, six broken copies each caught), `TextSamplesTests`, and `tests/Patina.Server.Tests/TextToolTests.cs`
  (export and swatch with `{"label": "B"}` equal to the value set in the graph, which T-387 deferred here, and the notes
  in all five tools). `CheckSamplesTests` runs clean on both samples: no check rule flags either.
- **Canary hash** (SATURN, 256, screen parameters): `35ac644bf812f3c5a573f9613d7419783b89f497997010abcebfb27de3269978`.

**Candidate PNGs for the look ruling** (not yet shown to the person): `G:\My Drive\artifacts\carve\M-47\T-388\round-1\`:
`legend-base_colour.png`, `legend-roughness.png`, `screen-base_colour.png`, `screen-glow.png`. Agent 1 opened none of
them.

**Left:**
- The person's look ruling on those four PNGs, through `mcp__waystone__review`. If colours change, edit the graphs,
  re-run `tools/Patina.SampleGraphs`, then restore the other graphs' line endings if `--canonical` is used.
- **Time and memory:** time the screen sample at 4096 and `SATURN` at size 1 at 8192, and record the figures with the
  machine's load. Add an 8192 `text` export to `ExportBoundedMemoryTests` (or a sibling `regression` class) under the
  2 GB peak. A glyph at 8192 and size 1 is about 8k x 8k pixels, rasterised whole for every tile it touches, so this
  may be slow. If it is, stop and ask before adding a glyph cache.
- User docs: `guide/patina/nodes.md` (the `text` section), `guide/patina/samples.md` (the two samples) and, if needed,
  `guide/tools.md`. The `CLAUDE.md` Layout rows (`Patina.Graphs`: `text`, notes; `Patina.Server`: notes in five
  tools; `tools/Patina.SampleGraphs` and `tests/Patina.Graphs.Tests` rows).
- `### As built` (copy the API, note texts and hash above into it, and say that a non-square output cannot arise yet),
  then `verify`, `cairn lint` and `finish`.

**Not run:** `cairn task T-388 verify`. Only the filtered test classes above have been run, plus `CheckSamplesTests`
and `NodeToolTests`.

**Surprising:** the line rule (the middle of the band) is this agent's own choice, since the spec does not settle it.
A one-line string in a box shorter than its line can therefore vanish if its middle falls outside. Raise it with the
person alongside the look ruling.
