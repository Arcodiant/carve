---
description: >-
  Review of M-47, round 3
---
# RV-202 — Review of M-47, round 3

**Status:** Answered

**Reviews:** M-47

**Round:** 3

**Previous:** RV-198

**Diff:** 39e49f9911d679a491a183daad338d609485b3a5 against origin/main

**Reviewer:** claude-opus-5-5 (one reviewer: the answers to RV-198 and its fix commit)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

Read-only review of RV-198's seven answers and the fix `7d6a5de3`, plus the docs commits after it, at `6dea4249`.
The build is clean, and the filtered tests pass: Patina.Graphs font and text (93), Carve.Server graph-slot, quick
reference and check (30), and Patina.Server text tool and quick reference (4). Font cases were probed with a console
program in `%TEMP%`, then deleted. No scenario was run.

### `(codepoint N)` reads as a codepoint's value, not as a position

- **Where:** `src/Patina.Graphs/Nodes/TextNode.cs:108` and `:114`; `guide/patina/nodes.md:59`;
  `src/Patina.Graphs/GraphNote.cs:6`.
- **Rubric:** correctness (message accuracy); RV-198 finding 5's answer.
- **What is wrong:** `has no glyph for U+4E2D (codepoint 3)` can be read as U+0003. N is the 1-based position counted
  in codepoints, but no agent-facing text says so (only the internal `<summary>`).
- **Failing case:** `"A中B"` gives `(codepoint 2)`. Wording such as `(at codepoint 2 of the text)` would not be misread.
- **Severity:** nit

**Outcome:** fixed

*Answer:* Both notes read `(at codepoint N of the text)`, also in the `GraphNote` doc, `guide/patina/nodes.md`, `TextStage` and the tests. No description changed (`d241da42`).

### `open`'s new prefix is not reflected in the guide or recorded against T-390

- **Where:** `guide/materials.md:19`; `docs/tasks/T-390-graph-slot-parameters-in-carve.md:116`.
- **Rubric:** user docs kept current; tracker hygiene.
- **What is wrong:** since `7d6a5de3`, `open`'s notes read `materials['keys'].base_colour_texture: …`, but the guide
  shows `base_colour_texture: …` for `open`, and T-390's As built still says the prefix is `materials['<name>']: `.
- **Severity:** nit

**Outcome:** fixed

*Answer:* `guide/materials.md` shows `open`'s `materials['<name>'].base_colour_texture: …`. T-390's As built gains a line saying so since RV-198 (`d241da42`).

### Two lines left stale by the fix

- **Where:** `docs/tasks/T-397-validate-untrusted-fonts-before-stb-reads-them.md:28`;
  `scenarios/Carve.Scenario.Labels/LabelsWorld.cs:138`.
- **Rubric:** tracker hygiene.
- **What is wrong:**
  - T-397's Scope says the `FontTables.cs:79` comment "wrongly says stb bounds-checks them". `7d6a5de3` corrected it.
  - `LabelsWorld.Frame`'s `<summary>` still credits the luma-spread check that the same commit dropped.
- **Severity:** nit

**Outcome:** fixed

*Answer:* T-397's CFF bullet says the comment is correct since RV-198. `LabelsWorld.Frame`'s summary says the ink and glow margins imply the spread (`d241da42`).

Checked, no finding:

- **Findings 1 and 2 (CFF, composites):** the comments, T-397 and the retrospective say they are unchecked, accurately.
- **Finding 3:** `CheckUnicodeCmap`'s rule matches stb's own selection exactly.
  - Probed 7 ways on rewritten Plex records.
  - Of the 325 Windows fonts, 315 load and the 10 symbol fonts give `FontException`; no other exception type comes
    out.
  - Both new tests fail without the fix.
- **The `stbtt_InitFont` wrap.**
- **Findings 4 to 7:**
  - the retrospective;
  - no `(character N)` outside the As built quotes;
  - `open` matches `check`, and no consumer expects the old form;
  - the dropped spread check was redundant, and no break relied on it.
- **The description cap.**
- **Samples:** unchanged.

## Summary

Round 3: one Opus 5.5 reviewer checked RV-198's answers and the fix `7d6a5de3`. All seven answers hold. Three nits were found, all wording or docs.
