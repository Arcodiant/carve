---
description: >-
  Review of M-43, round 2: checking RV-136's answers
---
# RV-137 — Review of M-43, round 2: checking RV-136's answers

**Status:** Answered

**Reviews:** M-43

**Round:** 2

**Previous:** RV-136

**Diff:** 0f6cb4b3de82dc2c9879eeae685a7936654fa765 against origin/main

**Reviewer:** claude-opus-5-5

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings

### The short-segment refusal is not exact on a corner that turns and pitches: an accepted sweep still fails to build
**Where:** `src/Carve.Core/Sweep.cs:68-77` · **Rubric:** correctness · **Severity:** minor

The rule tests, per outline point, only whether ring b lands behind ring a along the segment's tangent. On a planar bend that is the fold. When the corners also pitch, `Placer` averages the two slid offsets, so the rings can also twist across each other with every point still ahead. Throwaway check under `%TEMP%` (20,000 random 3- to 5-point open paths, `up` +y, the 0.2 square and the tests' 0.1 x 0.06 L): no input was refused by this rule that would have built (0 cases), but 3 accepted inputs threw in `Build`. One example: the L outline, path `[0,0,0],[-0.3909818,0.02538343,0.47179565],[-0.3209718,0.01641418,0.52389514],[-0.38803834,-0.058132045,0.474025]`, `up` [0,1,0]. `Problems` returns nothing, and `Build` throws "faces[16]: face is self-intersecting" (a bowtie side quad). The tool turns that into `TryBuild`'s generic refusal, which names no argument. So these claims do not hold for pitched bends: RV-136's answer ("refuses it exactly, naming `path[i]`"), T-286's As built ("The sum is exact", line 74), the help and the guide. The test comment at `tests/Carve.Server.Tests/SweepToolTests.cs:97` ("no input is known to reach it now") is also false. The planar cases and their boundary tests are exact as claimed.

**Outcome:** fixed

*Answer:* `Problems` now also places each segment's two rings and splits its side quads exactly as `Build` does (a shared `SideCorners` helper) and runs `PolygonMesh.Create` on them; a segment whose faces would be refused is refused as `path[i]: ... its corners pitch so its rings twist across each other, folding a side face`. The review's path and two more are tests; the `SweepToolTests` comment is corrected and the `TryBuild` test kept. A 40,000-path randomized check (uncommitted, `%TEMP%\sweepfold`): no accepted path threw or failed `check`. It also showed the length rule refuses 5,633 pitched paths that would build with `check` silent, most of them folded inside out (4,275 of 4,414 square cases have a side face turned inward), and 0 on 20,000 planar paths. Waystone's filter ruled (2026-12-03, for the person to confirm or overturn): keep the rule, as 'refuse folds, including those check cannot see; refuse nothing on a margin'; the help and guide say so; T-307 (off-milestone) is to refuse only where a side face turns inward. Commits 7aa52790, b5653af9.

### `Up_decides_the_side...` now asserts something that cannot fail
**Where:** `tests/Carve.Core.Tests/SweepTests.cs:88` · **Rubric:** tests cover the Scope · **Severity:** nit

`Build` always makes outline count x path count vertices, so `Assert.Equal(a.Vertices.Count, b.Vertices.Count)` holds for any `up`. The old face-count assertion was nearly as weak. The swap leaves the tilted-`up` mesh `b` checked only for not throwing. `AssertSound(b, false)` would check what the split is meant to give for a tilted `up`: closed, `check` silent, no mirrored UVs. The test's real point, the `NotEqual` on `-up`, is unchanged.

**Outcome:** fixed

*Answer:* the test checks the end-ring vertex against `Bent[3] + 0.06 * normalize(cross(+z, up))` for `up` +y, -y and tilted, so it fails if `up` is ignored, and runs `AssertSound(b, false)` on the tilted mesh (7aa52790).

### `TryBuild` was inserted under `DefineGenerated`'s doc comment
**Where:** `src/Carve.Server/MeshToolSupport.cs:45-49` · **Rubric:** correctness (documentation) · **Severity:** nit

The new method and its `<summary>` sit between `DefineGenerated`'s existing `<summary>` and `DefineGenerated` itself. `TryBuild` now carries two summaries, the first describing `DefineGenerated`, and `DefineGenerated` has none.

**Outcome:** fixed

*Answer:* `TryBuild` and `DefineGenerated` each have their own summary (69d4a669).

### T-287's As built holds a carriage return where `\r` was meant
` was meant
**Where:** `docs/tasks/T-287-generators-acceptance-run.md:65` · **Rubric:** tracker hygiene · **Severity:** nit

The path reads `...\T-287` + byte 0x0D + `ound-2`. The backslash and `r` of `\round-2` were turned into a control character, the same failure as the guard's 0x08. The file's only CR byte is at offset 5328.
ound-2` were turned into a control character, the same failure as the guard's 0x08. The file's only CR byte is at offset 5328.

**Outcome:** fixed

*Answer:* the byte is a backslash and `r` again, checked by `repr`; the 16 docs and guide files the milestone touched have no other stray control bytes (69d4a669).

## Summary

One reviewer (claude-opus-5-5) re-read RV-136's 17 answers against the fix diff `9f7c4b42..HEAD` (8 commits, 35 files) and reviewed the fixes for new defects under the cairn core rubric.

Checked and holding:
- `wall` and `primitive` pass `interior: false`, with a tool test for each.
- `bake` collects the tiling sentence into `errors`.
- Instance-flag tests exist for both flags.
- The version-12 and `MeshHash` comments are corrected.
- Near-degenerate refusals in Wall, Prism and Sweep, each with a test.
- `TryBuild` catches `ArgumentException` and `InvalidOperationException`. `InternalsVisibleTo` for `Carve.Server.Tests` is acceptable: `Carve.Core` already does the same for its tests, and the backstop has no public input to reach it otherwise.
- The end cap `(-x, -y)`. The sweep frame `(s, n, -t)` is right-handed, so the start cap (facing -t) matches prism's z = depth cap `(x, -y)` and the end cap matches its z = 0 cap `(-x, -y)`, inward included.
- The triangle split. The diagonal is always corner 0 to 2. Both triangles take the quad's UV corners, so they are unmirrored. A throwaway check of the review's pitched path gives 24 triangles, closed, `check` silent and no mirrored face, outward and inward.
- The outline cap and 200,000-vertex cap. Prism returns early at its cap.
- Seams tests for all three generators.
- The guard regex: the bytes are a backslash then `b`, with no 0x08. The words are doorway, lintel, beam, handle and niche. Suite `generators-unit` runs it (`Tier!=regression`; it passed, 2 run and 8 skipped as `CARVE_GENERATORS_RUN` is unset). It matches whole words only, so a plural ("handles", "niches") would pass it; no served text has one today.
- The help, guide and CLAUDE.md row; T-283, T-284 and T-286 As built (apart from the "exact" claim above); the Retrospective's round-2 account.
- The round-2 folder exists at `artifacts/generators-round-2` (git-ignored).

Ran: the solution build, `generators-unit`, and the Sweep, Prism, Wall, Interior and Tiling tests in Core (77) and Server (62), all passing.

Not checked: the scenario-shapes run and its changed `sweep-handle-checker-front` frame; round 2's transcript beyond the As built; `scripts/run-generators-negatives.ps1`; the full unit and regression suites; the 2.2 s timing.
