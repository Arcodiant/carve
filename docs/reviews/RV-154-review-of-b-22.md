---
description: >-
  Review of B-22
---
# RV-154 — Review of B-22

**Status:** Answered

**Reviews:** B-22

**Round:** 1

**Previous:** —

**Diff:** 71cd53a05e0dd833eee2cb5125a2a5203bcf5bc9 against origin/main

**Reviewer:** Claude Opus 5.5 (claude-opus-5-5)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

### The guide's new sentence sits in the `align` bullet, after the part-tree caveat

`guide/cutting.md:13`. The pointer to `vertices {"where":"all"}` is appended to the end of the `align` bullet, directly after "in a part tree place parts with `define_part`'s `translation` instead". Read in place, it can be taken as the alternative to that caveat, though a whole-mesh `move` works in the mesh's own coordinates exactly as `align` does, so the part-tree advice applies to it too. The `move` bullet, where someone looking for how to move a whole mesh would look first, still says nothing about it. One sentence in the `move` bullet (or a "both" in the caveat) would make it clear. Wording only. Nothing is wrong.

**Outcome:** fixed

The sentence is now a bullet of its own before `align`'s, naming `mesh` and carrying the part-tree caveat for a whole-mesh move (eba09789).

### The refusal writes `{"where": "all"}` and the descriptions and guide write `{"where":"all"}`

`src/Carve.Core/MeshEdits.cs:110` has a space after the colon, and `src/Carve.Server/MoveTool.cs:18`, `src/Carve.Server/RotateTool.cs:14` and `guide/cutting.md:13` don't. Both are valid JSON and both work, so this is cosmetic. Still, an agent may copy the text exactly, and the tests assert the refusal's exact text (`tests/Carve.Core.Tests/RotateScaleTests.cs:189-190`, `tests/Carve.Server.Tests/QueryArgumentTests.cs:68`), so one spelling across the four places is cheaper to keep consistent later.

**Outcome:** fixed

The refusal now writes `{"where":"all"}`, as the descriptions and guide do; the three exact-text test lines and the bug file follow (eba09789).

## Summary

The change does what B-22's decision asks, and nothing behaves differently. Only the refusal string and three description sentences changed. The empty-call refusal in `MeshEdits.Reposition` is the one shared body of move, rotate and scale. Their only callers are the three tools. Those tools are registered through `MeshToolSupport.Create`, which wraps them in `QueryArguments.Resolve`, and `run_script` invokes tools through the same wrapper. So every path that can reach the new text, including symmetric calls and scripts, can also use the query it suggests. The wording is accurate. `MeshQuery.Select` with `all` returns every live vertex, unattached ones included and tombstones left out. A query that matches nothing is refused by `QueryArguments` with its own message, so the refusal never tells someone to use the query they just gave. An instance or empty part is refused by `Model.Target` before the query is resolved. The old refusal text is quoted nowhere else in src, tests, guide, samples, scenarios or README; `MoveTests` and `RotateScaleToolTests` match only the unchanged "nothing to <verb>" prefix. The `help` references and the `guide/tools.md` rows need no change, because no argument changed. I ran `HelpToolTests` (the 3,686-character limit), `QueryArgumentTests` (the new test included), `RotateScaleToolTests` and `QuickReferenceTests`: 50 passed. The new test proves its claims: 16 vertices taken by each of move, rotate and scale, the moved bounds, the other mesh unmoved, and an empty call still refused with the new hint. Carve.Core takes on no new dependency. The two findings are wording nits.
