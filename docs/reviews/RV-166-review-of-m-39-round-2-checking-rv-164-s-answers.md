---
description: >-
  Review of M-39, round 2: checking RV-164's answers
---
# RV-166 — Review of M-39, round 2: checking RV-164's answers

**Status:** Answered

**Reviews:** M-39

**Round:** 2

**Previous:** RV-164

**Diff:** f2c74735fac95f149478c8f15d33b1a2b7e2a944 against b467a839

**Reviewer:** one reviewer, claude-opus-5-5, checking RV-164's 19 answers and the fix commits

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

### Nine of RV-164's Fix lines name commits that are not on the branch
`docs/reviews/RV-164-review-of-m-39.md:78, 103, 110, 117, 124, 131, 138, 145, 184`. Rubric 7 (tracker hygiene: the record must match the diff).

These Fix lines cite pre-rebase hashes. None of them is an ancestor of `milestone/M-39` at `95157c6f`:
- `fd8cf6cc`, `161fee0a`, `ec12ab7f`, `ea034fc7`, `8dfb449f`, `08f20748`, `667c7350` and `fa515059` are dangling objects that remain only until a gc;
- `ad0e3b8e` (line 78) is not in the repo at all.

The commits on the branch are, in the same order: `c44f4a13`, `b682dbfc`, `8bf09a2a`, `ff820474`, `7453dd69`, `d73fbbc7`, `d307a06c`, `798acf23`, and `c6327187` alone for line 78.

Once merged, a reader cannot follow these Fix lines to the code. Fix: replace each hash with the one on the branch.

**Outcome:** fixed

Fix: `8f28c807`.

### CLAUDE.md's new Cuts row says the bevel stage sees the block "from three sides"; it sees it from four
`CLAUDE.md:95` (the `BevelStage.cs (T-257)` sentence added by `798acf23`), against `scenarios/Carve.Scenario.Cuts/BevelStage.cs:80-91`. Rubric 7.

The stage captures `bevel-front-right`, `bevel-back-right`, `bevel-top` and `bevel-left`, plus the `bevel-wire` wireframe (`:96`). Its own summary (`:15-16`) lists all four directions and the wireframe. Fix: "seen from the front-right, back-right, above and the left, in the wireframe with the new faces highlighted, and smooth ...".

**Outcome:** fixed

Fix: `8f28c807`.

### README's bevel line still leaves out that the sample is smooth
`README.md:15-18`, against `tests/Carve.Core.Tests/BevelSampleTests.cs:36` (`MeshShade.Of(ShadingMode.Smooth, [(2, 3)])`). Rubric 1.

RV-164 named three things the sample has beyond the bare call: face colours, a hard top-front edge and smooth shading. `d307a06c` names the first two only. `mark_edges` makes an edge hard on a flat mesh too (`ShadingTools.cs:58`). So the call on "the coloured block with its top-front edge hard" gives a flat file, not `samples/bevelled-block.carve`. Fix: "on the coloured block, smooth with its top-front edge hard, gives ...".

**Outcome:** fixed

Fix: `8f28c807`.

### `Place`'s summary still says a re-made stencil is over the vertices before the edit
`src/Carve.Core/MeshEditor.cs:61-62`, against `:71` (`LiveVertex`), `src/Carve.Core/AttributeLayer.cs:76-78` and `tests/Carve.Core.Tests/MeshEditorTests.cs:433`. Rubric 1 (Nit: contract text behind the code).

`d4343ec4` makes a re-made vertex's stencil carry from a new vertex on purpose ("a re-made vertex (Place's stencil) see the ones they name"), and its test calls `Place(x.L2, ..., remade: Stencil.Of(a))` with `a` new. The summary still reads "re-made as that blend of the vertices before the edit". Fix: "a blend of live vertices, new ones included (their values as made)".

**Outcome:** fixed

Fix: `8f28c807`.

### The description's new reflex refusal hangs "there" on the wrong vertex
`src/Carve.Server/BevelTool.cs:28` (`7453dd69`). Rubric 1 (Nit; a description gives the rules that change a call).

"... a vertex without exactly 3 edges, a face corner there of 180 degrees or more, ..." reads as a corner at a vertex without 3 edges. The rule is a face corner at any bevelled vertex (`MeshBevel.cs:84-95`, after `b682dbfc`). Fix: "a face corner of 180 degrees or more at a bevelled vertex", then re-check the 3,686 limit.

**Outcome:** fixed

Fix: `8f28c807`.

## Summary

One Opus 5.5 reviewer read RV-164's answers and every fix commit after `03910d3f`. 18 of 19 answers hold; the README one does not (it is the third finding here). 5 findings.

- A stencil naming a new vertex loses its weights and deltas: holds. `d4343ec4` makes new vertices first, in ascending id, and feeds them to Create and Move. A stencil over source ids gives the same values as before, so no golden moves. The test fails without the fix (b's weights would be empty). It matches T-251's `### As built`.
- The guard does not see `Assemble`/`WithVertices`/`Made`: holds. The three planted calls are uncaught without the fix. D-8 and the retrospective name the lists.
- No golden for decimate and the height flips; no test for `Rewrite(int, Face)`: holds. Six new goldens were added and no existing golden changed. There are equivalence scenarios for the no-origin `Rewrite` and `AddFace`, plus their refusal tests.
- FaceSplit and tessellate discard `Split`'s ids: holds in code (`c6327187`). Its Fix line cites `ad0e3b8e`, which is not in the repo (finding 1).
- `Commit(validate: false)` reports removals it does not make: holds. The test fails without the throw.
- The `Rewrite` summary sits on `AddFace(Face)`: holds.
- No test pins the width at a non-right corner: holds. Expected (0.95, 1, 0.05); `w * sin` gives (0.975, 1, 0.025) and fails. No inner point lies on a non-right face of that prism, so the second ask has nothing to test.
- Filter ruling (2) narrower than recorded: holds. The check now runs before the `!bin && !bout` skip, for every corner at a bevelled vertex. That matches T-255's ruling (2). The new Core and tool tests fail without it. core-unit, server-unit and scenario-cuts pass, so no golden or frame moved.
- The no-rim-creases check can pass unmeasured: holds. Chamfer 7 is [2,3], the top-front edge, and its two long rims are the hard ones. The 0.1 limit is unchanged.
- The `CreaseStep` comment says the opposite: holds.
- The description omits two refusals: holds. Wording nit in finding 5.
- Not every refusal tested through the tool: holds.
- README misdescribes the call and the sample: does not hold. The call is now right, but the sample's smooth shading is still left out (finding 3).
- The records say `CopyEdge` is still there: holds. The `create:` requirement is noted on `EdgeLayer.Create`, in T-254 and in the retrospective. The refactor-pass hashes are on the branch.
- D-8's Invariant claims more than the code: holds. The narrowed claim is true: the five patch sites listed are exactly the `With*` calls after `Commit` in Core edits.
- CLAUDE.md's Cuts and samples rows: holds for what was asked. The added text has one untrue detail (finding 2).
- "180 edit cases" is 179: holds. There are 185 `.result.txt` files: 179 plus the 6 new.
- Retrospective and T-254 describe code the refactor pass changed: holds. There are seven `Made` calls in five files, as stated.
- StandardLayers' doc comments: holds.
