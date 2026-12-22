---
description: >-
  Review of M-47, round 2
---
# RV-198 — Review of M-47, round 2

**Status:** Answered

**Reviews:** M-47

**Round:** 2

**Previous:** RV-194

**Diff:** 4930dacc514da1a40937a72974032f1805f42b9c against origin/main

**Reviewer:** claude-opus-5-5 (one reviewer: the answers to RV-194, and the fix diff whole)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

Read-only review of `git diff 0bfe192a HEAD -- . ':!docs'` at `b088c6e2`. The build is clean, and the filtered tests
pass:

- Patina.Graphs: font, text, string and samples (139);
- Carve.Server: graph-slot, QuickReference and HelpTool (32);
- Carve.Graphs: layer and graph-slot (32);
- Carve.Core: layers and slot-parameter files (53);
- Patina.Server: tools (30).

Font cases were probed with a console program in `%TEMP%` against the built `Patina.Graphs.dll`, then deleted. No
scenario was run.

### A crafted font crashes the server process inside stb (AccessViolation): a CFF `.otf` bypasses every check

- **Where:** `src/Patina.Graphs/Fonts/FontTables.cs:79`, which reads `if (glyf.Offset < 0) return; // CFF outlines:
  stb reads them through its own bounds-checked buffers`.
- **Rubric:** correctness (error paths); design decisions (D-7, the ruling "bounds-check tables").
- **What is wrong:** the comment is false. stb_truetype 1.26 opens the CFF table as a 512 MiB buffer
  (`stbtt__new_buf(data+cff, 512*1024*1024)`, upstream `@TODO`). So every CFF INDEX, CharStrings, the Private DICT,
  Subrs, FDArray and FDSelect are read with no bound against the file.
- **Failing case:**
  - An unmodified `ROGFonts-Regular.otf` (CFF, no `glyf`) loads, so `.otf` works.
  - Set its CFF Name INDEX count to 0xFFFF and its offSize to 4 (3 bytes).
  - `FontFace.Load` then dies with `AccessViolationException at stbtt__buf_get8 … stbtt__cff_get_index …
    stbtt_InitFont`, at load.
  - This is the round-1 blocker by another door.
- **Fix direction:** bounds-check the CFF structures stb walks against the `CFF ` table's length, or refuse fonts
  without `glyf`. Refusing breaks T-386's `.otf` promise, so it is the person's call. Either way, correct the comment.
- **Severity:** blocker

**Outcome:** skipped: the person accepted the CFF risk for M-47 (2026-12-22) and asked for font validation to be its own work, filed as T-397.

*Answer:* The false comment at `FontTables.cs:79` now says CFF outlines are unchecked, stb reads them through an unbounded buffer, and T-397 tracks it (`7d6a5de3`). The retrospective lists it under Known and left.

### A composite glyph that names itself overflows the stack and kills the process

- **Where:** `src/Patina.Graphs/Fonts/FontTables.cs` (`CheckLoca` checks only the glyph header), and
  `FontFace.Rasterise` / `GlyphBox` (`FontFace.cs:151`, `:171`).
- **Rubric:** correctness (error paths); design decisions (the font-safety ruling).
- **What is wrong:** stb recurses through composite components with no depth limit or cycle check.
- **Failing case:** in Plex, glyph 111 (`"`) is a composite whose first component is glyph 110. Set that index to 111.
  `Load` succeeds, and rasterising `"` ends in an uncatchable `Stack overflow` (exit 127).
- **Fix direction:** walk each composite's component indices for cycles and depth. Whether that falls inside "bounds-check
  tables" is the person's call.
- **Severity:** should fix

**Outcome:** skipped: the person asked that font validation be recorded as its own work rather than widen M-47, filed as T-397 with this case.

*Answer:* `FontFace.Load`'s summary notes composite recursion is unchecked (T-397) (`7d6a5de3`).

### A symbol font throws a bare `System.Exception` out of validation instead of a fault

- **Where:** `src/Patina.Graphs/Fonts/FontFace.cs:93` (`stbtt_InitFont`) and
  `src/Patina.Graphs/GraphValidator.cs:394-398`, which catches `FontException` only.
- **Rubric:** correctness (error paths).
- **What is wrong:** stb throws a plain `Exception` when a font has no Unicode cmap, and the tools answer with the SDK's
  generic error instead of a fault on `font`.
- **Failing case:** of the 325 fonts in `C:\Windows\Fonts`, 315 load and none is falsely refused. The other 10 throw:
  `symbol.ttf`, `wingding.ttf`, `WINGDNG2.TTF`, `WINGDNG3.TTF`, `webdings.ttf`, `marlett.ttf`, `MTEXTRA.TTF`,
  `OUTLOOK.TTF`, `REFSPCL.TTF` and `BSSYM7.TTF`. This predates round 1.
- **Fix direction:** refuse a font with no Unicode cmap with a `FontException` before stb runs, and test it.
- **Severity:** should fix

**Outcome:** fixed

*Answer:* `FontFace.Load` refuses a font with no platform 0 or platform 3 (encoding 1 or 10) cmap with a `FontException`, before stb, and wraps any other `stbtt_InitFont` exception as one. Tested with Plex's cmap rewritten to 3/0, and as a fault on `font` through `GraphValidator` (`7d6a5de3`).

### Milestone retrospective: models, a stale hash and an omitted gap

- **Where:** `docs/milestones/M-47-text-as-a-mask.md:235` and "Never verified".
- **Rubric:** tracker hygiene.
- **What is wrong:**
  - The cleanup is cited as `f2f0aa52`; after the `filter-branch` it is `22d2071d`.
  - "Never verified" still says the GPOS format 1 pass-on and type 9 have no test, and that hostile fonts were tried on
    one truncated file. RV-194 covered both.
  - "Known and left" omits glyph outlines and CFF.
- **Severity:** nit

**Outcome:** fixed

*Answer:* The cleanup is cited as `22d2071d`. Never verified now names only the `kern` fallback, and the hostile-font line says what is checked. Known and left names T-397 (CFF, composites, outlines).

### Missing-glyph notes say "character N" but do not say it counts codepoints

- **Where:** `src/Patina.Graphs/Nodes/TextNode.cs:107` and `:113`.
- **Rubric:** correctness (message accuracy).
- **What is wrong:** an agent reads `(character 3)` beside a limit worded in UTF-16 code units. For `"😀中"` the note
  says character 2, where the UTF-16 index is 2.
- **Severity:** nit

**Outcome:** fixed

*Answer:* The notes read `(codepoint N)` in `TextNode`, the `GraphNote` doc, `TextStage`, `guide/patina/nodes.md` and the tests. The members' As built keep the old quote, and the retrospective says so.

### `check` and `open` word a graph note's material prefix differently

- **Where:** `src/Carve.Server/MaterialTools.cs:103` (`materials['x']: base_colour_texture: …`) and
  `src/Carve.Server/CheckTool.cs:82` (`materials['x'].base_colour_texture: …`).
- **Rubric:** correctness (message consistency).
- **What is wrong:** the same note is worded two ways. `GraphSlotProblem.Of` uses the dot form.
- **Severity:** nit

**Outcome:** fixed

*Answer:* `open`'s graph notes (slot and layer) now use `materials['x'].<slot>: …`, as `check` and `GraphSlotProblem.Of` do. Its other material warnings already did. Tests updated.

### Small doc slips in the fix

- **Where and what is wrong:**
  - `src/Patina.Graphs/Fonts/SfntReader.cs:25`: `<see cref="FontTables.Check"/>` names no member.
  - `scenarios/Carve.Scenario.Labels/LabelsWorld.cs:209-212`: the new site-based spread is implied by `InkMargin` and
    `GlowMargin` (60 each) on the same sites, so it cannot fail on its own. Dropping it would be honest.
- **Rubric:** tracker hygiene; tests cover scope.
- **Severity:** nit

**Outcome:** fixed

*Answer:* `SfntReader`'s cref names `FontTables.CheckTables`. The labels scenario's site-based spread check is dropped, with a comment that `InkMargin` and `GlowMargin` imply it. No threshold changed.

Checked, no finding:

- **RV-194's other answers hold:**
  - the GPOS cap (all 315 Windows fonts with GPOS load);
  - `SfntReader` negative reads;
  - the GPOS rule tests and their broken copies;
  - the stale-note docs;
  - the UTF-16 wording in every agent-facing limit;
  - the single pinned copy;
  - duplicate parameter names;
  - layer and breakup keys;
  - layer notes;
  - `check`'s notes test;
  - fonts in five suites;
  - T-390's Verify line;
  - the version-15 test;
  - `1e400`;
  - the Reference text;
  - `MaterialText`'s summary;
  - `CLAUDE.md` rows;
  - guide code spans;
  - carve `check`'s `notes` (only notes moved out of `ok`);
  - `edit_graph`'s text;
  - the history rewrite;
  - nested notes;
  - the TrueType `glyf` blocker.
- **Areas checked:**
  - `FontTables` on the TrueType path: no int overflow, zero-length tables handled, short and long `loca`, hmtx
    sizing, cmap formats 0, 4, 6, 12, 13 and 14, and no false refusals across 315 fonts;
  - the out-of-range glyph clamp;
  - samples: none changed.

## Summary

Round 2: one Opus 5.5 reviewer checked RV-194's 26 answers and the fix diff (`0bfe192a`..`b088c6e2`, about 900 lines across 35 files). Most answers hold. The font-safety blocker survives by another door, CFF outlines, which makes this the second round with the same finding open, so it goes to the person. A composite-glyph cycle and symbol fonts are new.
