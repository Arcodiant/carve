---
description: >-
  A Patina node that draws a string in a chosen font as an antialiased greyscale mask, for printed ink, roughness or a glowing label with no extra triangles
---
# M-47 — Text as a mask

**Status:** Done

**Depends on:** M-28

**One-liner:** *A Patina node that draws a string in a chosen font as an antialiased greyscale mask, for printed ink, roughness or a glowing label with no extra triangles*

## What this milestone delivers

A text node in [M-28](M-28-a-node-library.md)'s library: a string, font, size, weight, alignment and letter spacing
in, an antialiased greyscale mask out. It feeds the existing nodes, so one string can drive printed ink, roughness or
an emissive display on any UV-mapped surface, and later supply artwork to
[M-31](M-31-strokes-volumes-and-decals.md)'s projected decals.

- A reproducible default font, shipped with its licence and notices, its version recorded. Explicit font selection
  besides. No silent substitution from system fonts.
- A missing font or glyph is reported in the node's diagnostics.
- The mask is deterministic, as every graph is ([D-7](../design/D-7-texture-graphs-and-layered-surfaces.md)): the
  same pixels in patina and in Carve, pinned by a canary over a fixed string's mask.

Content: a key labelled `A` and a screen reading `SATURN`, changed through MCP to `B` and `TITAN`, saved, reopened and
exported. Both changes show in the preview and the `.glb`, with no external PNG and no triangles beyond the unlabelled
surfaces'.

## Why

From the VT-82 terminal build's revised requests (2026-12-20, draft 1). With no text in a graph, its lettering was
modelled: one box per run of pixels in a 5x7 font, 3,318 boxes, **39,816 of the export's 111,460 triangles (35.7%)**,
17,340 of them in the 98 key legends. The count was reproduced from `VT82.carve` and `VT82.glb` by a read-only script
in the requests.

**Decided by the person (2026-12-20): `Patina.Graphs` may take a font package.** The "no package at all" rule in
`CLAUDE.md` dates from [M-33](M-33-fast-png-encoding.md), where `StbImageWriteSharp` was replaced for speed and the
rule written down from the state left behind; no ruling ever argued against packages. What stands is D-7's: no
engine (so graphs are tested with no GPU), no `System.Random`, no wall clock, and determinism held by a canary. This
milestone rewords the `CLAUDE.md` rule to say so and narrows the guard tests (`ReferencesNoPackageAssembly`,
`TheProjectFileDeclaresNoPackage`) to allow the font package by name.

## Open at planning

- Which package. StbTrueTypeSharp is the engine's own (Empyrean.Graphics 0.139.3 loads TTF/OTF with it), pure C#;
  others may antialias better. Its licence, platforms and any native runtime needs go in the task.
- The default font: the engine's built-in 8x16 bitmap font (Arcodiant's own, and the one a game's HUD text uses, if
  its glyph data can be had outside the engine), or a redistributable TTF.
- Layout rules: follow the engine's `IFont` (line breaking, kerning, `HasGlyph`, a substitute glyph's drawing), so a
  string wraps and reports missing glyphs as it would in a game.
- Size: in pixels of the output, or in UV units so the layout holds at every output size.

**Decided at planning (2026-12-20).** Every ruling below is the person's, each on the option recommended to them,
except where it says otherwise.

- **Package: StbTrueTypeSharp 1.26.12**, the engine's own (Empyrean.Graphics 0.129.0, the pinned version, depends on
  it). It is public domain (its README), pure managed (netstandard2.0, no native assets) and has no dependencies.
  `Patina.Graphs` takes it by name; the guards allow it and nothing else (T-386).
- **No default font** (the person's ruling, against the recommendation and against this file's first line under *What
  this milestone delivers*). A `text` node names a `.ttf` or `.otf` file beside the graph, as `image` names a PNG.
  - A missing or unreadable file is a fault. There is no system-font fallback.
  - The samples and scenarios use **IBM Plex Sans Bold 1.3.6**, committed unmodified with its OFL licence in
    `samples/fonts/`.
- **Weight is the font file.** There is no `weight` parameter; a bold label names a bold file. (stb reads no
  variable-font axes.)
- **Layout follows the engine's `IFont`**: break at ASCII spaces, hard-break an over-wide word, always break on `\n`,
  pair kerning, and line height from the font. It is held against the engine's `BreakLines` by a cross-check test.
- **Kerning is Patina's own full GPOS reader.** The planning probe found stb_truetype's GPOS kerning stops at the
  first lookup that covers the left glyph. On Plex Sans Bold it gives 0 for `To`, `Ta`, `VA`, `TA` and `TI`, where
  the font gives −65, −70, −54, −65 and −4 (read with fontTools). It still uses stb for outlines, metrics and
  rasterising. The person asked whether to switch libraries; the answer was no, since only kerning is wrong. The
  engine's same gap is **engine need 13** in D-1.
- **Size and placement in UV units**: the em height as a fraction of the image height, and a box `[x, y, w, h]` in
  0..1. The layout is decided in font units, so it is the same at every output size.
- **A missing glyph is drawn as `.notdef` and named in a note.** Validation gains a non-refusing `notes` list,
  shown by patina's tools and as warnings in carve (T-388, T-390).
- **Text is changed through MCP by graph slot parameters in carve**: `{graph, output, size, parameters:
  {"label": "B"}}`.
  - Graphs gain string parameters an exposed parameter can drive (T-387).
  - Carve stores the slot parameters in **Carve file version 16**, the free one on `main` at planning. It is
    re-read before T-390 starts.
  - One graph serves many surfaces, which M-49 builds on.
- **The canary is two-sided.** A pinned hash of `SATURN`'s mask (T-388) holds the rasteriser's bytes. Carve's bake
  of the sample graphs equals patina's committed PNGs (T-390).
- **Checked at planning, not left to a task:**
  - stb loads Plex Sans Bold and gives antialiased coverage (`SATURN` at 64 px: 1,034 partial texels);
  - glyph lookup reports U+4E2D and U+1F600 missing;
  - the kerning fault above;
  - the description budgets against the 3,686 cut: `define_graph` 3,675, `edit_graph` 3,651, `export` 3,679,
    `check` 3,679 and `swatch` 3,666 in patina; `define_material` 3,678, `get_mesh` 3,684 and `render` 3,637 in
    carve. No task adds a sentence without moving text into `nodes` or `help`.
  - `.glb` export embeds textures (`GlbExport`'s `MemoryImage`), so "no external PNG" holds by construction and is
    tested.
  - The engine's built-in 8x16 font is Spleen (BSD-2), ASCII only, a PNG in the package. It was not taken, since
    there is no default.
  - No sound or motion is added, so there is no listening or real-time pass. The look of the ink and the glow is the
    person's, ruled on the PNGs in T-388 and on carve's frames in T-391.

**The agreed sketch.**

```
NODE  text   (no inputs; one grey output `out`, 0 outside glyphs and outside its box)
  text     string, 1..512 chars, '\n' breaks a line           (exposable as a graph parameter)
  font     path to a .ttf/.otf beside the graph (required; read at validation, like image's PNG)
  size     em height as a fraction of the image height, 0.005..1     default 0.1
  box      [x, y, w, h] in 0..1, the text laid out and CLIPPED inside it (no wrap across the image edge)
                                                                 default [0, 0, 1, 1]
  align    left | centre | right                                 default centre
  valign   top | middle | bottom                                 default middle
  spacing  letter spacing, a fraction of the em, -0.5..1         default 0
  Layout as IFont: break at ASCII spaces past box width, hard-break an over-wide word,
  always break on '\n', pair kerning (kern + GPOS), line height from the font's metrics.

   0,0 +------------------------------------+         box [0.1, 0.3, 0.8, 0.4]
       |                                    |         align centre, valign middle
       |    +--------------------------+    |
       |    |          SATURN          |    |  <- glyphs antialiased, 0..1 coverage
       |    +--------------------------+    |
       |                                    |
       +------------------------------------+ 1,1

CONTENT  (carve scenario `labels`, from a plain launch, through the tools)

   key: 18 x 18 x 8 mm box              screen: 160 x 90 x 10 mm box, front face UV 0..1
   top face UV 0..1
        +---------+                     +--------------------------------+
       /    A    /|                     |                                |
      +---------+ |                     |            SATURN              |  green glow (emissive)
      |         | +                     |                                |  on dark glass (base colour)
      |         |/                      |                                |
      +---------+                       +--------------------------------+
   ink: dark, rough 0.3 on
   light plastic, rough 0.6

   samples/graphs/legend.texgraph  text -> blend(plastic, ink) -> base_colour; -> roughness
                                   parameter `label` drives text.text (default "A")
   samples/graphs/screen.texgraph  text -> base_colour (dark glass), named output `glow` -> emissive
                                   parameter `label` (default "SATURN")
   samples/fonts/<font>.ttf + its licence, committed

   steps: build -> render front, three-quarter, close on the key top, grazing on the screen
          -> define_material with parameters {label:"B"} / {label:"TITAN"} -> same four frames
          -> save, open (frames byte-identical) -> export -> render_glb vs render (D-6 rule)
          -> .glb read back: two materials' textures equal carve's bakes, no PNG beside the
             model, triangle count = the same two boxes with plain colours (24)
```

**Order.**

| Wave | Tasks | Why |
|---|---|---|
| 1 | T-386, T-387 | fonts and layout; string parameters. There are no shared files except `CLAUDE.md`'s `Patina.Graphs` row (keep both sides). |
| 2 | T-388 | the node, the notes and the samples need both. A stop for the person's look ruling. |
| 3 | T-389, T-390 | patina's scenario; carve's slot parameters. These are separate files except `CLAUDE.md` (different rows). |
| 4 | T-391 | the carve content needs the samples' variants (T-389) and slot parameters (T-390). A stop for the person's look ruling. |

## Required tasks

- [ ] [T-386](../tasks/T-386-fonts-and-text-layout-in-patina-graphs.md) — Patina.Graphs takes StbTrueTypeSharp: a .ttf or .otf read for its glyphs and metrics, GPOS pair kerning read in full, and a string laid out in a box as the engine's IFont breaks lines; IBM Plex Sans Bold committed with its licence
- [ ] [T-387](../tasks/T-387-graph-parameters-drive-text.md) — A graph's exposed parameter may drive a text parameter, so swatch, export and check set a label's string through parameters as they set a number
- [ ] [T-388](../tasks/T-388-the-text-node.md) — text draws a string in a named font into an antialiased greyscale mask, laid out and clipped in a UV box; a missing glyph is drawn as .notdef and named in validation's new notes; the legend and screen samples
- [ ] [T-389](../tasks/T-389-labels-in-patina-s-scenario.md) — scenario-patina opens the legend and screen samples, relabels them through edit_graph and parameters, shows a missing glyph's note, and compares exports byte for byte with the samples
- [ ] [T-390](../tasks/T-390-graph-slot-parameters-in-carve.md) — A material's graph slot takes parameters, {graph, output, size, parameters}, set on the graph for its bake, kept in Carve file version 17, shown by get_mesh and check with the graph's notes
- [ ] [T-391](../tasks/T-391-the-labelled-key-and-screen-in-carve.md) — scenario-labels builds a key labelled A and a screen reading SATURN through the tools, relabels them B and TITAN, saves, reopens and exports; the .glb has no PNG beside it and no extra triangle

## Retrospective

Written 2026-12-21, before the person's go. The rebase onto `main`, the refactor pass and the review come after it.

**As planned.**

- **The text node works end to end.** Patina.Graphs takes StbTrueTypeSharp 1.26.12, allowed by name in the narrowed
  guards (T-386). It has its own GPOS kerning reader, and a layout held against the engine's `IFont.BreakLines` by a
  cross-check (13 strings and widths). The engine breaks lines by the same rules, so there was no divergence to rule on.
  String graph parameters (T-387), the `text` node with validation `notes` and the legend and screen samples (T-388),
  patina's text stage (T-389), slot parameters in Carve file version 17 (T-390; 16 at planning, see below), and `scenario-labels` (T-391) all
  landed. The key reads A then B, the screen SATURN then TITAN, through MCP. They are saved and reopened with
  byte-identical frames and exported. `render_glb` equals `render` on both frames (0 pixels differ).
- **The two-sided canary** is in: `SATURN`'s mask hash `35ac644b…` (T-388), and carve's bakes of the samples equal
  patina's committed PNGs (T-390's `GraphSlotParametersTests`).
- **The person ruled on the look twice and approved both times.** The four sample PNGs were approved in T-388. Carve's
  A/SATURN and B/TITAN frames, with T-391's chosen thresholds, were approved in T-391 round 1. No colour changed.
- **The order held.** T-386 beside T-387, then T-388, then T-389 beside T-390, then T-391. Both pairs touched
  `CLAUDE.md` only, and kept both sides.
- **No existing graph, sample PNG or committed sample changed.** Version 17 is written only when a slot has
  parameters.
- **`cairn milestone M-47 verify`** (2026-12-21, on the `local` queue, see below): every check passes but `review`,
  which comes after the go. 6 of 6 members are done and merged; 45 suites ran, 0 carried, 0 failed.
  `uncovered` warns for `CLAUDE.md` and `tools/Patina.SampleGraphs/Program.cs`.
- **Models:**

  | Member | Model | Agents (calls) |
  |---|---|---|
  | T-386 | Sonnet 5.5 | 2 (61, 11): the second only landed it, see below |
  | T-387 | Sonnet 5.5 | 1 (33) |
  | T-388 | Opus 5.5 (the member's notes asked for it) | 2 (68, 55): hand-off at the call checkpoint, then the look ruling |
  | T-389 | Sonnet 5.5 | 1 (52) |
  | T-390 | Sonnet 5.5 | 1 (75): past the checkpoint, with `verify` the step under way |
  | T-391 | Sonnet 5.5 | 2 (51, 20): hand-off before the look review, as planned |

  Sonnet held on every member it ran, with no rework of its code; the review then found gaps in what it tested (see
  *After the go*). The orchestrator's table had T-388 on Sonnet; the member's own note (Opus, two agents) was followed
  instead. **T-390's note also asked for Opus and two agents** ("design-heavy"). It ran on Sonnet in one agent: the
  orchestrator missed that note, and followed its own table.

**Not as planned.**

- **Overflowing lines are a fault, not a note** (the person, in T-388's look review). T-388's first agent chose the
  drawing rule: a line is outside when the middle of its ascent-to-descent band is outside the box. The person ruled
  "reject the tool call and explain why; add optional behaviours if a need appears". The notes list is now two kinds:
  a missing glyph drawn as `.notdef`, and a glyph wider than the box. A carve slot whose label overflows is refused
  at `define_material`.
- **T-388's 8192 timing case changed.** `SATURN` at size 1 is six lines in a square, and so a fault under that
  ruling. A single `S` at size 1 was timed instead: 150.8 s and 1,403 MB peak in Debug. No glyph cache was added.
  The person has not confirmed the substitute case.
- **T-386's `finish` did not land it.** The branch was never rebased over T-387, which landed first, and `finish`
  left a finish commit with no merge, though the agent reported `VERIFY PASS`. A second agent rebased (one
  `CLAUDE.md` conflict) and landed it. Every later brief asked for the landing to be shown with
  `git log origin/milestone/M-47`, and none failed again.
- **`TextLayout.Lay` took an `aspect` parameter** (default 1) that the spec did not have. The node passes 1, since
  graphs are square, so a non-square output cannot arise yet. The person has not ruled on it.
- **Choices members made that the spec did not settle**, all recorded in their `### As built`:
  - `define_graph`'s type index went to 3,702 characters with `text`. T-388 trimmed the `stripes`, `gradient_map`
    and `input` entries; their full text stays in `nodes`.
  - `define_material`'s graph-slot rules and worked example moved into its `help` Reference (T-390).
  - patina relabels through the graph parameter (`set_parameters`), not the node's `params`.
  - The screen is judged on the flat swatch only, since its label is in `glow`.
  - `SATURN 中` wraps the `.notdef` onto a second line (T-389).
  - `open` reports a missing font as a fault rather than refusing.
  - A u-mirror break on the cube faces was replaced with a turn.
  - `GeneratedFileTests.Samples()` skips `labels.carve`, as it skips `crate-layered.carve`.
- **T-391's first agent committed 25 files of run output under `test-artifacts/`.** `cairn test artifacts` writes
  there by default, and `.gitignore` only had `artifacts/`. They were removed and `test-artifacts/` ignored
  (Sonnet 5.5; after the rebase onto `main` and the history rewrite, that commit is `22d2071d`). After the go, the person
  ruled to drop the files from history too, which `git filter-branch` did over the milestone's commits only. T-82 made the same slip, and M-19 named it as a trap to put in every brief, but this
  milestone's briefs left it out.
- **The milestone verify hung on the Azure queue.** It held one HTTPS connection to the storage account for 33
  minutes, submitted nothing and wrote nothing. A first run was also stopped at a 30-minute limit with no output.
  With the person's go, `~/.cairn/config.json` was switched to the `local` backend for the run and put back after.
  The local runner (Mantorok) was draining for another session's M-45 work, then restarted and ran every suite.
- **Slot parameters are Carve file version 17, not 16.** At the rebase onto `main`, after M-44 took version 16 for
  LODs, slot parameters became version 17 (version 16 + parameters), by the person's ruling.

**Never verified.**

- **The legacy `kern` fallback** has no test font. The GPOS format 1 pass-on, type 9 and value-record sizes are now
  held by hand-built tables (RV-194).
- **Hostile fonts:** the TrueType tables are bounds-checked (RV-194, 17 refusals tested). The round-2 reviewer loaded
  all 325 fonts in `C:\Windows\Fonts`: 315 load and none is falsely refused, and the 10 symbol fonts with no Unicode
  `cmap` are refused as a fault (RV-198). CFF outlines, composite recursion and glyph outlines are not checked
  (below).
- **T-390's three required breaks** each have a named test, but the code was not broken to watch them fail.
- **No frame of carve's slot parameters was looked at in T-390.** T-391's frames, which the person approved, are the
  first render.
- **T-391's reopened and `.glb` frames** were judged by hash only (byte-equal to the B/TITAN frames).
- **The legend's `B` on patina's cube** (`text-legend-b-cube.png`, T-389) was seen by the agent only, not the person.
- **A non-square output:** it cannot arise yet.
- **The tools live through an ordinary MCP client** outside the scenarios.
- **The orchestrator opened no frame.** Every look was a member's or the person's.

**Known and left.**

- **[T-397](../tasks/T-397-validate-untrusted-fonts-before-stb-reads-them.md)** (P2, off-milestone): fonts are still
  not safe against a hostile file. A CFF `.otf` is read by stb through an unbounded buffer, a composite glyph that names
  itself overflows the stack, and glyph outlines are unchecked. Each crashes the process with an exception .NET cannot
  catch. The person accepted the CFF risk for M-47 (RV-198) and asked for font validation as its own work.
- **The members' `### As built` quote the notes as they were built** (`(character N)`). Since RV-198 the notes read
  `(codepoint N)`; the guide and tests say so.
- Engine need 13 (stb's partial GPOS kerning) stands; Patina's reader is the interim. No new engine need was found.
- `tools/Patina.SampleGraphs/Program.cs` is an input of no suite (`verify` warns `uncovered`).
- **Layer graph channels' and breakups' notes were never warned** (T-390 disclosed it). RV-194 closed it: `define_layer`,
  `check` and `open` now name them.
- Worktree folders `branches/task/T-386` to `T-391` were left on disk where `finish` could not delete its own cwd.
  All are unregistered from git.
- The Azure queue's client call has no timeout, so a hung connection holds `verify` silently. For cairn, not this
  repo.

**For the next plan.**

- **Name the `test-artifacts/` trap in every brief** that runs `cairn test artifacts`, or pass `--out` under the
  ignored `artifacts/`. It has now happened twice.
- **Have every member brief show the landing** (`git log origin/milestone/<id>` with its merge), not only
  `VERIFY PASS`. A `finish` from an un-rebased branch reported clean and did not land.
- **Settle overflow and similar refusal-or-warning questions at planning.** The line rule was the one ruling that
  moved the spec mid-milestone, and three members built on what it changed.
- **M-49 (the label atlas)** should size each box for its longest label, since an overflow is refused at define time.
  Each atlas entry is one `define_material` with its own `parameters`, kept apart by the bake key (T-390's
  `### As built`).
