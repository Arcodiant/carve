---
description: >-
  Review of M-47
---
# RV-194 — Review of M-47

**Status:** Open

**Reviews:** M-47

**Round:** 1

**Previous:** —

**Diff:** c91310c1265d49223c1169ec454431bc0bc1a434 against origin/main

**Reviewer:** claude-opus-5-5 ×3 (the font and text-node side; the carve side; the whole diff)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: the font and text-node side (claude-opus-5-5)

Read-only review of `milestone/M-47` at `0bfe192a`. The filtered tests pass: Patina.Graphs.Tests font, text, string,
exposed and engine-free (147), and Patina.Server.Tests NodeToolTests, TextToolTests and TextLayoutEngineCrossCheck
(35). The parsing findings were checked with a console probe built in `%TEMP%` against `Patina.Graphs.dll`, then
deleted.

### A crafted font crashes the server process inside stb (AccessViolation)

- **Where:** `src/Patina.Graphs/Fonts/FontFace.cs:104-133`. `Load` checks only the header, `cmap`, `head` and
  `hhea`, then hands the bytes to stb. The crash is in `Rasterise` (`:181`) and `GlyphBox` (`:201`), from
  `TextNode.Evaluate`.
- **Rubric:** 1 (correctness, error paths) and 5 (D-7).
- **What is wrong:** StbTrueTypeSharp is a pointer port of stb_truetype. It never bounds-checks a table offset or a
  `loca` entry against the file, and stb's own header says not to use it on untrusted fonts. A `.texgraph` names a font
  beside it, so a shared graph can carry a hostile font.
- **Failing case:** set only the `glyf` table record's offset of `IBMPlexSans-Bold.ttf` to 207000. That is inside the
  207,396-byte file, so `FindTable` passes it. `FontFace.Load` succeeds. Then `Rasterise(glyph 'A')` dies with
  `Fatal error. System.AccessViolationException at StbTrueTypeSharp.StbTrueType.stbtt__GetGlyphShapeT2/TT ...
  FontFace.Rasterise`, exit 139.
  - .NET cannot catch an AccessViolation, so `export`, `swatch` or `check` kills patina.
  - Carve bakes graph slots in its own process, so a material naming such a graph kills carve too.
  - A smaller overrun does not crash. It reads the memory next to the pinned array into the glyph bitmap, which leaks
    process memory into the exported PNG and breaks D-7.
- **Fix direction:** in `FontFace.Load`, before stb sees the bytes, check:
  - every table record's offset + length fits in the file;
  - every `loca` entry fits in `glyf`'s length;
  - `numberOfHMetrics` × 4 fits in `hmtx`;
  - every `cmap` subtable lies inside `cmap`.

  Otherwise refuse with a `FontException`. How far to go (validate everything, or accept the risk for local files) is
  the person's call.
- **Severity:** blocker

**Outcome:** —

### GPOS: a small font can force gigabytes of allocation and minutes per kerning pair

- **Where:** `src/Patina.Graphs/Fonts/GposKerning.cs:60-86` (`Read`) and `:105-121` (`Kerning`).
- **Rubric:** 1.
- **What is wrong:** nothing limits lookup count × subtable count.
  - Up to 65,536 lookup indices are kept, and each can point (by a 16-bit offset) at the same lookup listing up to
    65,535 subtables.
  - `Read` stores an `int[]` per lookup, and `Kerning` walks every subtable of every lookup for every pair.
- **Measured case:** Plex with its GPOS replaced by a 48 KB table: one `kern` feature, and 2,000 lookups all pointing
  at one type 2 lookup with 20,000 subtables.
  - The file is 255,458 bytes. `FontFace.Load` allocates 653 MiB, and one `Kerning('A','V')` takes 1,433 ms.
  - `TextLayout.Lay` calls `Kerning` up to 3 times per pair (`TextLayout.cs:97`, `:137`, `:169`), so a 512-character
    label spends about 36 minutes in validation.
  - `get_graph`, `export` and `check` each validate again (`ToolSupport.Notes` re-runs `Analyse`).
  - At the format's limits, `Read` allocates about 8 GB from a file under 300 KB.
- **Fix direction:** cap the total number of (lookup, subtable) entries, or dedupe them by offset, and refuse the font
  past the cap.
- **Severity:** should fix

**Outcome:** —

### `SfntReader.U16(-1)` reads `Data[-1]`; a type 9 extension can reach it

- **Where:** `src/Patina.Graphs/Fonts/SfntReader.cs:10`, reached from `GposKerning.cs:77`
  (`sub += (int)r.U32(sub + 4)`).
- **Rubric:** 1.
- **What is wrong:** the guard `(uint)at + 1 < (uint)Data.Length` wraps to 0 for `at == -1`, so `U16` reads
  `Data[-1]`. The class promises "a read past the end gives 0".
- **Failing case:** a type 9 lookup whose extension offset is `2^32 - (absolute subtable offset) - 1` makes
  `sub == -1`. Then `face.Kerning(A, V)` throws `IndexOutOfRangeException` from inside `GraphValidator`, instead of
  giving a fault or a 0 (reproduced).
- **Fix direction:** check `at >= 0` first, and bound `U32` and `U8` the same way.
- **Severity:** should fix

**Outcome:** —

### The GPOS rules in T-386's scope have no test that would fail without them

- **Where:** `tests/Patina.Graphs.Tests/FontTests.cs` and `TextLayoutTests.cs:205-220`, against `GposKerning.cs`:
  - `:143-156`, the format 1 pass-on;
  - `:141` and `:173`, the value-record sizing;
  - `:73-78`, the type 9 extension.
- **Rubric:** 2.
- **What is wrong:** every kerning test runs on Plex Sans Bold, which exercises neither the format 1 pass-on nor a
  type 9 extension. Value records with bits other than XAdvance set are also untested.
- **Failing case:** each of these wrong copies still passes every current test:
  - `return true` at `:155`, so there is no pass-on;
  - the type 9 branch dropped;
  - records sized `2 + 2` regardless of their format.
- **Fix direction:** add a small hand-built GPOS covering:
  - a format 1 subtable that misses the pair, followed by one that lists it;
  - a type 9 wrapper;
  - ValueFormat1 0x0005 with a non-zero ValueFormat2.

  Add each wrong copy above to the broken-copies table.
- **Severity:** should fix

**Outcome:** —

### Stale docs: lines outside the box are faults now, not notes

- **Where:** `src/Patina.Graphs/GraphValidator.cs:60-61` and `src/Patina.Graphs/Fonts/TextPlan.cs:6`.
- **Rubric:** 7.
- **What is wrong:**
  - `GraphValidator.cs:60-61` says "lines outside its box's height (not drawn)" and "A node at fault gives none".
  - `TextPlan.cs:6` says "the others are named in a note and not drawn".
  - The ruling of 2026-12-21 made those lines a fault (`TextNode.LineFaults`).
  - `GraphValidator.cs:181-184` still adds a node's notes after its line faults, so a node at fault does give notes:
    `"A中\nB\nC"` in a short box gives both the line fault and the `.notdef` note.
- **Severity:** nit

**Outcome:** —

### The 512 limit counts UTF-16 code units, but every message says "characters"

- **Where:** `src/Patina.Graphs/Nodes/NodeType.cs:213` and `:236`, `NodeCatalogue.cs:38`, and `TextNode.Notes`.
- **Rubric:** 1 (message accuracy).
- **What is wrong:** the check counts `Text.Length`, as T-387's spec says. The messages say "characters". Missing-glyph
  notes count codepoints.
- **Failing case:** 300 × U+1F600 is 300 characters but 600 code units, so it is refused as longer than "512
  characters".
- **Severity:** nit

**Outcome:** —

### Dead field and a second copy of the font

- **Where:** `src/Patina.Graphs/Fonts/FontFace.cs:20` and `:38` (`_data`, assigned and never read), and `:132`
  (`GposKerning.Read(fileBytes)` keeps the caller's unpinned array).
- **Rubric:** 3.
- **What is wrong:** each face keeps two full copies of the font.
- **Severity:** nit

**Outcome:** —

Checked, no finding:

- **Thread safety:** no shared mutable state that affects pixels. stb's statics are statistics only, and the plan
  lives on the per-graph `NodeParameters`.
- **Determinism across tile and output sizes.**
- **The line-fault rule:** as ruled, tested above and below the box.
- **GPOS on well-formed fonts:** correct by reading.
- **The package:** pinned and referenced by property, unsafe code in one file, the guards narrowed by name.
- **The string kind and overrides.**
- **Tool notes.**
- **The 3,686-character description cap.**

## Findings: the carve side (claude-opus-5-5)

Read-only review at `0bfe192a`. These pass:

- `Carve.Core.Tests`, filtered to SlotParametersFileTests, MorphTargetFileTests, GeneratedFileTests and
  MaterialLayerTests (132);
- `Carve.Graphs.Tests` GraphSlotParametersTests (7);
- `Carve.Server.Tests` GraphSlotParametersToolTests and GraphSlotToolTests (33).

No scenario was run.

### A parameter name given twice in `define_material` / `define_layer` throws instead of being refused

- **Where:** `src/Carve.Server/MaterialTools.cs:386-398` (`ReadParameters`), which reaches `GraphSlotParameters.Of`
  at `src/Carve.Core/Material.cs:162-166`.
- **Rubric:** 1 (error paths).
- **What is wrong:** the file reader refuses a repeated key in words; the tool reader has no such check.
  - `{"parameters":{"label":"A","label":"B"}}` throws `ArgumentException` out of the tool, and the caller gets the
    SDK's generic invocation error.
  - The model is unchanged.
  - `define_layer` channels and `mask.breakup` share the same path.
  - No test sends a repeated key.
- **Severity:** should fix

**Outcome:** —

### Parameters on layer channels and breakups have no test on their bake keys, and none on a breakup at all

- **Where:** `src/Carve.Graphs/LayerFlatten.cs:376` and `src/Carve.Graphs/LayerMaskBake.cs:103`.
- **Rubric:** 2, against the scope bullet "the layer flatten (`LayerFlatten`, `LayerMaskBake`) passes a channel's
  parameters the same way".
- **What is wrong:**
  - Deleting `GraphSlotBake.WriteParameters(...)` from `LayerFlatten.WriteSlot` or from `LayerMaskBake.Key` fails no
    test, and would serve a stale flatten or mask after a relabel (the M-29 break).
  - Nothing passes `parameters` on `mask.breakup` anywhere: not the tool, not the file, not the bake.
  - The layer refusal case doesn't check that the model is unchanged.
- **Fix:** graphs-unit tests that the two keys differ when only a label differs, and a server test of
  `mask.breakup.parameters`.
- **Severity:** should fix

**Outcome:** —

### Layer graph channels' and breakups' notes are never warned

- **Where:** `src/Carve.Server/GraphSlotProblem.cs:127-142` (it walks `m.Textures` only), `src/Carve.Server/LayerTools.cs`,
  `CheckTool.cs:74` and `OpenTool.cs:116`.
- **Rubric:** 1, and 7.
- **What is wrong:** `define_layer` takes `parameters`, but a layer label with a missing glyph draws `.notdef` with no
  warning from `define_layer`, `check` or `open`. As built discloses it, but it is a gap.
- **Fix:** walk `m.LayerGraphs` in `Notes`, worded `layers['<name>'].base_colour: ...`, and return the notes from
  `define_layer` too.
- **Severity:** should fix

**Outcome:** —

### `check`'s note warning has no test

- **Where:** `src/Carve.Server/CheckTool.cs:74`, against the glyph test in `GraphSlotParametersToolTests`.
- **Rubric:** 2.
- **What is wrong:** removing `.Concat(GraphSlotProblem.Notes(m))` fails no unit test.
- **Severity:** should fix

**Outcome:** —

### The labels scenario's luma-spread check can hardly fail

- **Where:** `scenarios/Carve.Scenario.Labels/LabelsWorld.cs:209-216`.
- **Rubric:** 2.
- **What is wrong:** the spread is taken over the whole 512² frame, so the bezel against the sky passes it even with
  flat label faces. The site checks and the four breaks do bite.
- **Fix:** measure the spread over the face pixels only, or drop the check.
- **Severity:** nit

**Outcome:** —

### `graphs-unit`, `server-unit` and `scenario-replay` read `samples/fonts/` but don't list it as an input

- **Where:** `tests.json`.
- **Rubric:** 4.
- **What is wrong:** a change to the font carries forward the canary's pass and the server tests' passes. This is the
  same as the whole-diff reviewer's finding.
- **Severity:** should fix

**Outcome:** —

### T-390's `**Verify:**` leaves out `graphs-regression`, though `LayerMaskBake` and `LayerFlatten` changed

- **Where:** `docs/tasks/T-390-graph-slot-parameters-in-carve.md`, the Verify line.
- **Rubric:** 4.
- **What is wrong:** the bytes of every layer key changed, but `LayerMaskBakeRegressionTests` is not in the scope. The
  milestone verify ran it.
- **Severity:** nit

**Outcome:** —

### `Every_committed_sample_but_the_layered_crate_is_below_version_15` now passes a version 16 sample silently

- **Where:** `tests/Carve.Core.Tests/MaterialLayerTests.cs:396-404`.
- **Rubric:** 2.
- **What is wrong:** `labels.carve` satisfies `false == false`, so an old sample wrongly bumped to 16 would pass.
- **Fix:** assert `version < 15` for every sample but the two named.
- **Severity:** nit

**Outcome:** —

### The refactor `b58565e8` changed behaviour, and nothing tests the change

- **Where:** `src/Carve.Core/Material.cs` (`GraphSlotValue.TryRead`) and `src/Carve.Server/MaterialTools.cs:392`.
- **Rubric:** 2 and 7.
- **What is wrong:** `{"label": 1e400}` used to throw out of the tool; it is now refused in words. That is a fix, but
  nothing tests it.
- **Fix:** add the case to `Every_refusal_names_the_argument_and_changes_nothing` and to
  `Malformed_parameters_are_refused_naming_where`.
- **Severity:** nit

**Outcome:** —

### A value error doesn't list the graph's parameters, though the Reference says it does

- **Where:** `src/Carve.Server/MaterialTools.cs:146` and `src/Patina.Graphs/GraphParameters.cs:74-78`.
- **Rubric:** 1, and 7.
- **What is wrong:**
  - Only the unknown-name error lists the graph's parameters, though the Reference text says a value error does too.
  - A text too long for its box is reported against `.graph`, not `.parameters['label']`.
- **Severity:** nit

**Outcome:** —

### `MaterialText` lost its doc comment to `GraphSlotText`

- **Where:** `src/Carve.Core/CarveFile.cs:524-525`.
- **Rubric:** 7.
- **Severity:** nit

**Outcome:** —

Checked, no finding:

- version 16 written only when needed, and a version 15 file with `parameters` refused;
- bake key completeness and canonical ordering;
- overrides applied before the cache lookup;
- define-time validation leaving the model unchanged;
- `render` refusing `parameters`;
- `get_mesh` listing parameters only when there are some;
- the labels scenario's thresholds and four breaks;
- no PNG beside the `.glb`;
- no extra triangle;
- `samples/labels.carve`.

## Findings: the whole diff (claude-opus-5-5)

Reviewed `git diff origin/main...HEAD` at `0bfe192a`. `dotnet build Carve.slnx` is clean. These pass:
`QuickReference|NodeToolTests|TextToolTests` (patina, 22) and `QuickReference|GraphSlotParametersToolTests`
(carve, 17).

### CLAUDE.md: the `Patina.Graphs` and `Patina.Server` Layout rows merged into one line

- **Where:** `CLAUDE.md:82`, which reads `...+ 2 levels). || `src/Patina.Server` | `patina` (T-113)...`. It came in with
  `6b529861` (T-386).
- **Rubric:** 7.
- **What is wrong:** the newline between the two rows was lost, leaving a single `||`, so `src/Patina.Server` is no
  longer a row of its own.
  - The `a8aa7f2d` conflict fix of the `samples/` row is correct. This is a separate break.
- **Severity:** should fix

**Outcome:** —

### Literal newlines inside code spans in two guide pages

- **Where:** `guide/patina/nodes.md:42-43` and `guide/patina/parameters-and-nested-graphs.md:10-11`.
- **Rubric:** 1 (the user docs against the tool).
- **What is wrong:** a `\n` was written as a real newline, so the code span renders empty. A reader never learns that
  `\n` breaks a line.
- **Severity:** should fix

**Outcome:** —

### `samples/fonts/**` is missing from five suites whose tests read the font

- **Where:** `tests.json`. These suites read the font, but none lists it as an input:
  - `graphs-unit` (:38): `GraphSlotParametersTests`, the cross-process canary;
  - `server-unit` (:241);
  - `patina-regression` (:171): `TextBoundedMemoryTests`;
  - `scenario-patina` (:1172): `TextStage`;
  - `scenario-replay` (:952): `EveryToolStage.cs:78`.
- **Rubric:** 6.
- **What is wrong:** a change to the font alone would carry these suites' passes, so D-7's two-sided canary would not
  re-run.
- **Severity:** should fix

**Outcome:** —

### carve `check`: a glyph note makes `ok` false, and the warning does not name its material

- **Where:** `src/Carve.Server/CheckTool.cs:74`, `:142` and `:145`, and `src/Carve.Server/GraphSlotProblem.cs:140`.
- **Rubric:** 1 and 5.
- **What is wrong, part 1: `ok`.** T-388's rule is that notes never refuse, and patina's `check` keeps `ok` true with a
  note. carve's `check` puts the notes among its warnings, and `ok = health.Ok && envelope.Length == 0`.
  - Failing case: `{"label":"中"}` gives `ok: true` in patina but `ok: false` in carve.
  - T-390's spec asked for warnings, so either the notes go in a `notes` field of `check`, or `ok: false` is accepted.
    That is the person's call.
- **What is wrong, part 2: the wording.** The note warning in `check` lacks the `materials['x'].` prefix that every
  other graph-slot warning has (`GraphSlotProblem.Of`), and that `open` has (`MaterialTools.cs:103`). So two materials
  on one graph cannot be told apart.
- **Not tested:** `check`'s notes have no test. `GraphSlotParametersToolTests` covers `define_material` and `open`
  only.
- **Severity:** should fix

**Outcome:** —

### Stale text after the overflow ruling and the string kind

- **Rubric:** 7.
- **Where and what is wrong:**
  - `src/Patina.Graphs/GraphValidator.cs:60` and `src/Patina.Graphs/Fonts/TextPlan.cs:6`: overflowing lines are
    still described as notes.
  - `src/Patina.Server/EditGraphTool.cs:60`: `edit_graph`'s description lists the drivable kinds without text, so an
    agent is told it cannot expose `label`. This one faces agents (3,651 of 3,686).
  - `src/Patina.Graphs/GraphParameters.cs:42-44`: the class doc's list of drivable kinds lacks `String`.
  - `scenarios/Carve.Scenario.Patina/PatinaStages.cs:29`: the `For` summary lacks the `text` stage.
  - `guide/patina/parameters-and-nested-graphs.md:16`: the example says "1 to 64 characters", where `text` allows 512.
- **Severity:** should fix for `EditGraphTool.cs:60`; nit for the rest.

**Outcome:** —

### Milestone retrospective: models, a stale hash and an omitted gap

- **Where:** `docs/milestones/M-47-text-as-a-mask.md:202` and `:233`, and "Known and left".
- **Rubric:** 7.
- **What is wrong:**
  - T-390's Notes asked for Opus and two agents, but it ran on Sonnet in one agent, and the retrospective does not say
    so.
  - The cleanup is cited as `b8b4bf20` (Sonnet 5.5). That is a pre-rebase hash; the commit is now `f2f0aa52`, and its
    trailer says Opus.
  - "Known and left" omits T-390's disclosed gap: a layer's graph channel or breakup gives no note warnings.
- **Severity:** should fix

**Outcome:** —

### Run output is still in the branch history

- **Where:** `db3bdb7b` adds 25 files under `test-artifacts/labels/`, and `f2f0aa52` removes them.
- **Rubric:** 7.
- **What is wrong:** the final tree is clean, but a merge commit would carry those blobs into `main`'s history.
- **Severity:** nit (it depends on the landing strategy)

**Outcome:** —

### "All levels down" for notes has no test

- **Where:** `src/Patina.Graphs/GraphValidator.cs:57-63` and `tests/Patina.Graphs.Tests/TextNodeTests.cs`.
- **Rubric:** 2.
- **What is wrong:** no test has a `graph` node wrapping a `text` with a missing glyph, so dropping the expanded path
  would still pass.
- **Severity:** nit

**Outcome:** —

Checked, no finding:

- the notes API and its wording across consumers;
- overflow as a fault, applied consistently;
- the string kind's users;
- the rebase's `samples/` row, `Carve.slnx` and `tests.json`;
- `.gitignore`;
- TextStage's disclosed departures;
- `guide/tools.md`, README, and the package pin.

## Summary

Round 1 of M-47's review: three Opus 5.5 reviewers, read-only, at `0bfe192a`, split by area. The diff is about 100
files across Patina's fonts and node, carve's file format and bakes, and two scenarios.

- **The font and text-node side** (T-386 to T-388): it holds the risk of parsing untrusted font bytes, unsafe code
  and parallel tiles.
- **The carve side** (T-390, T-391): file version 16, the bake keys, the tools and the labels scenario.
- **The whole diff:** what falls between the members, the docs, the rebase, `tests.json` and tracker hygiene.

There are 26 findings, one of them a blocker: a crafted font crashes the process inside stb.
