---
description: >-
  Review of M-43
---
# RV-136 — Review of M-43

**Status:** Answered

**Reviews:** M-43

**Round:** 1

**Previous:** —

**Diff:** a8e3f8b85c1f6db018154adbf50a3c7d427830f0 against origin/main

**Reviewer:** claude-opus-5-5 x3 (the flags and file format; the generators' geometry and tools; the whole diff)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Summary

Three reviewers, all Opus 5.5 (stronger than the Sonnet 5.5 implementers), run in parallel. The diff (67 files, +3,200 lines) was split by area: the flags and Carve file version 12 (persistence, the main risk surface), the three generators' Core geometry and tools, and one pass over the whole diff for interfaces, texts, docs, stages, the acceptance test and the tracker. The wall/primitive interior-flag finding was raised by all three and is answered once per section.

## Findings: the flags and Carve file version 12 (T-283, T-298) (claude-opus-5-5)

### primitive and wall replacing an interior mesh keep its interior flag, unlike tiling
**Where:** `src/Carve.Server/ModelStore.cs:97-101` · **Rubric:** correctness (edge cases) · **Severity:** minor

`Define` sets `interior` only when the caller passes it. `define_mesh`, `prism` and `sweep` always pass it. `primitive` (`DefineGenerated(..., level)`) and `wall` (`tiling: true` only) pass null, so they keep the old entry's flag. Tiling is handled the other way: the same method clears it on any definition that is not a generator ("a hand mesh is not tiling"). The failure: `prism name=n inward:true`, then `primitive kind=box name=n` (or `wall name=n`), gives a fresh outward box that is still marked interior. `check` then reports `interior-outward` on a correct box, and neither tool can clear the flag. The only way out is `define_mesh`. T-283's As built says primitive keeps it on purpose, but its Scope only promises that *edit* tools keep the flag. A new mesh that a generator winds has no reason to inherit an interior flag. Passing `interior: false` from `primitive` and `wall` would make the two flags behave alike.

**Outcome:** fixed

*Answer:* `wall` and `primitive` pass `interior: false` when they define a name; only edits keep the flag. Test: an inward prism replaced by `primitive`, then by `wall`, clears the flag and `check` is silent. Help and guide updated. Waystone's filter's ruling (2026-12-03), recorded in T-283's and T-284's As built for the person to confirm or overturn.

### bake's tiling refusal drops the other argument errors it has collected
**Where:** `src/Carve.Server/BakeTool.cs:229-230` · **Rubric:** correctness · **Severity:** minor

By line 229, `errors` may already hold surface-name, curvature, occlusion, padding, mask-name or file-clash problems. The early return only fires when `named` or `side` is null, so with a valid mesh and size those errors are still pending. The tiling branch then returns `Failed("bake", [tiling sentence])` and discards all of them. So `bake {"size":256,"padding":-1,"surface":[{"name":"nope"}]}` on a wall reports only "unwrap first". After `unwrap`, the next call reports the others. This breaks the description's "Errors, all listed at once" (`BakeTool.cs:71`). Fix: `errors.Add(...)` the sentence and return `Failed("bake", errors)`.

**Outcome:** fixed

*Answer:* the tiling sentence joins `errors` and every error is returned at once; a test shows three.

### "An instance shows its source's flag" has no test, and no tool shows it
**Where:** `src/Carve.Core/Model.cs:211-216`; `tests/Carve.Core.Tests/TilingMeshTests.cs:13-20`, `InteriorMeshTests.cs:19-25` · **Rubric:** each Scope bullet has a test · **Severity:** minor

Both T-283's and T-298's Scope say an instance answers with its source's flag. `IsInterior`/`IsTiling` do the `FindPart(name)?.InstanceOf` redirect, but no test calls either one with an instance name. Removing the redirect fails nothing. No tool shows it either: `get_mesh` resolves through `Model.Target`, which refuses an instance name (`Model.cs:388-394`) before `IsInterior(partName)` runs, and `check`/`bake` go through the same refusal. So the bullet is untested, and no tool exercises it.

**Outcome:** fixed

*Answer:* `InteriorMeshTests` and `TilingMeshTests` each call the flag with an instance name. No tool reaches an instance's flag (`Model.Target` refuses an instance name first); that stays as it is.

### Stale comments after tiling joined version 12
**Where:** `src/Carve.Core/CarveFile.cs:83-84`, `:127`, `:252`, `:323-326` · **Rubric:** correctness (documentation of a file field others build on) · **Severity:** nit

- The class remarks (83-84) and the version-choice comment (252) still say version 12 is written "only when some mesh is interior". It is also written for tiling.
- The `HoldsParts` summary (127) still lists "7, 9, 10 and 11".
- The `MeshHash` summary (323-326) says it hashes the mesh "as a version 11 file writes it … and nothing else". It now also hashes the `interior`/`tiling` lines, since `WriteMesh` writes them whatever version it is given. Toggling a flag therefore changes the hash, so `run_script` (`RunScriptTool.cs:371`) counts a generated mesh whose flag changed as edited. That is reasonable, but the summary should say so.

T-289 will key version 13 off these comments.

**Outcome:** fixed

*Answer:* the comments say version 12 is written for interior or tiling, `HoldsParts` lists 12, and `MeshHash` says it hashes the flag lines.

## Findings: the generators' geometry and tools (T-284, T-285, T-286) (claude-opus-5-5)

### Near-degenerate input passes `Problems` and then `Build` throws, so the tool fails without a refusal naming the argument
**Where:** `src/Carve.Core/Sweep.cs:44`, `:62`, `src/Carve.Core/Prism.cs:30`, `src/Carve.Core/Wall.cs:25`, and the `Build` calls in `SweepTool.cs`, `PrismTool.cs`, `WallTool.cs:97` · **Rubric:** correctness · **Severity:** minor

Repeat checks compare points with exact `==`, and size checks only test `> 0`. Confirmed in a throwaway program: `Sweep` with path `[0,0,0],[1e-25,0,0],[1,0,0]` passes `Problems`, every vertex is NaN, and `Build` throws "vertices[0]: coordinate is not finite"; path `[0,0,0],[1e-20,0,0],[1,0,1]` throws "faces[0]: face cannot be triangulated"; `Prism` outline `[0,0],[1e-30,0],[1,0],[1,1],[0,1]` throws "faces[2]: face has zero area"; `Wall.Build(4, 2.5, 1e-30, [])` throws likewise. The tools call `Build` straight after `Problems`, so each ends in an unhandled exception, not a refusal naming its argument.

**Outcome:** fixed

*Answer:* `Problems` refuses repeated points, tiny sizes and openings with a 1e-6 relative tolerance, naming the argument; the four inputs are tests. `MeshToolSupport.TryBuild` turns any remaining `Build` exception into a refusal, with a direct test (which needed `InternalsVisibleTo` for `Carve.Server.Tests`).

### `wall` over a name that is marked interior keeps the flag, so `check` reports the wall inside-out
**Where:** `src/Carve.Server/WallTool.cs:98`; `src/Carve.Server/ModelStore.cs:97-101` · **Rubric:** correctness · **Severity:** minor

Same defect as the first finding of the flags section, confirmed in Core: an outward wall with `interior: true` gives `interior-outward`. `PrimitiveTool` has the same behaviour from before this milestone; the refactor kept it unchanged.

**Outcome:** fixed

*Answer:* as the first finding of the flags section.

### The sweep's end cap reads rotated 180 degrees, not "as prism's caps"
**Where:** `src/Carve.Core/Sweep.cs:165-170` · **Rubric:** correctness (Scope: "Caps as `prism`'s caps") · **Severity:** minor

The start cap gets `(x, -y)`, upright from outside. The end cap gets `(x, y)`; seen from outside, looking along -t, the upright layout is `(-x, -y)`, which is what prism's z = 0 cap uses. `(x, y)` is not mirrored, but upside down and reversed relative to the start cap and to prism's caps. As built records `(x, y)` without raising it as a deviation.

**Outcome:** fixed

*Answer:* the end cap is `(-x, -y)`, upright from outside as prism's z = 0 cap; a numeric test covers outward and inward; `SweepStage`'s cap prediction, the help and the guide updated. The one changed frame (`sweep-handle-checker-front`) shows the cap turned 180 degrees; the cap is too small in it to confirm upright by eye.

### A corner that turns and pitches gives non-planar side faces, so `check` is not silent on an allowed sweep
**Where:** `src/Carve.Core/Sweep.cs:111-119` · **Rubric:** correctness / design decisions · **Severity:** minor

Path `[0,0,0],[1,0,0],[1.5,1,0],[1.5,2,0.3]` with `up` +z and a 0.1 x 0.06 L outline passes every refusal; `check` then warns on faces 6 to 17: "face is not planar: a vertex is 0.000856 off its plane (limit 0.000107)". The Scope says `check` is silent, and lists no refusal for this path. As built decided it ("not refused as the spec lists no such refusal") instead of putting it to the person.

**Outcome:** fixed

*Answer:* a side quad non-planar by `check`'s own test is built as two triangles (corner 0 to 2); no refusal added. The finding's path gives `check` silent and a closed mesh, and a plain bent path still gives only quads. `Up_decides_the_side...` now compares vertex counts rather than face counts, since a tilted `up` splits sides. Waystone's filter's ruling.

### Point caps do not bound the work: the sweep's outline has no cap, and prism checks its cap only after the quadratic checks have run
**Where:** `src/Carve.Core/Sweep.cs:30-34`, `:90-92`; `src/Carve.Server/SweepTool.cs` (outline parse); `src/Carve.Core/Prism.cs:22-34` · **Rubric:** correctness (trust boundary) · **Severity:** minor

A 30,000-point sweep outline is accepted (`Problems` took 10 s; the mesh is outline x path points, up to 30,000 x 1,024 vertices). Prism records the 1,024 refusal but still runs its O(n^2) repeat and crossing scans; a 30,000-point outline took 3.2 s to be refused. The Scope caps only the sweep's path, so the outline gap is the person's to settle; prism should return as soon as the total is over its cap.

**Outcome:** fixed

*Answer:* the sweep outline is capped at 1,024 points and outline x path points over 200,000 is refused naming both; prism returns at its cap before the quadratic scans. A sweep of 199,800 vertices builds in 2.2 s and `MeshHealth.Create` takes 1.9 s (Core). Waystone's filter's ruling.

### No test checks the seams
**Where:** `src/Carve.Core/GeneratorSupport.cs:139`; `tests/Carve.Core.Tests/{Wall,Prism,Sweep}Tests.cs`, `tests/Carve.Server.Tests/{Wall,Prism,Sweep}ToolTests.cs` · **Rubric:** tests cover each Scope bullet · **Severity:** minor

T-284's Scope says seams are marked at the wall's edges, as `primitive` marks its own, and prism and sweep follow it. No generator test, tool test or stage asserts on seams; replacing `WithSeamedUvs` with `WithUvs` would fail nothing.

**Outcome:** fixed

*Answer:* a seams test for each of wall, prism and sweep.

### The 135-degree corner limit was not measured, though the Notes require it
**Where:** `src/Carve.Core/Sweep.cs:16`; `docs/tasks/T-286-the-sweep-tool.md` (### As built) · **Rubric:** design decisions · **Severity:** nit

The Notes say "Settle the corner limit from a measured frame of the mitre, not by eye". The scenario's sharpest corner is 90 degrees. At 135 degrees the mitre stretches about 2.6x, which with a short segment can fold the mesh into itself, also unrefused.

**Outcome:** fixed

*Answer:* measured, in T-286's As built: the mitre stretches 2.61x at 135 degrees, 1.41x at 90; the limit stands. A fold comes from a segment too short for its corners' mitres, at any angle, so `Problems` now refuses it exactly, naming `path[i]` and the length it needs (0.4828 m at 135 degrees and 0.2 m at 90 for a 0.2 m square outline); 0.1% over builds with `check` silent and 0.1% under is refused. Waystone's filter's ruling.

## Findings: the whole diff (claude-opus-5-5)

### The "no text names a piece of the round" fact can never fail, and the texts do name the pieces
**Where:** `tests/Carve.GeneratorsAcceptance.Tests/ReferenceRound.cs:71` · **Rubric:** correctness / honest `**Verify:**` · **Severity:** major

The regex in `No_description_or_help_text_names_a_piece_of_the_round` has literal backspace characters (0x08) where a backslash-b word boundary was meant (`od -c` shows control bytes, not a backslash and a `b`). This has been so since 54b7067f, so the pattern only matches a word wrapped in backspaces and the fact always passes. Run at HEAD, it passed, yet the served texts still contain the brief's words:
- `DefineMeshTool.cs:43` (description): "(a room, a niche)"
- `DefineMeshTool.cs:61` (help Reference): "a room, a niche, a vault"
- `PrismTool.cs:20` (description): "e.g. a niche"
- `SweepTool.cs:17` (description): "a handle"

So M-35's lesson is broken in the texts the round's agent read, and the guard against it does nothing. T-287's As built (line 63) and the M-43 Retrospective (line 92) claim the fact "caught" define_mesh's "a room or niche" and that the help no longer names a niche. Only `InteriorText` was changed; the description and Reference still say "niche".

**Outcome:** fixed

*Answer:* the regex now holds real word boundaries (verified by bytes), covers doorway, lintel, beam, handle and niche, and runs in a new required suite, `generators-unit`. Against the unchanged texts it failed on define_mesh, prism, sweep and define_mesh's help, which were then changed (niche, beam, handle removed). Round 2 (Sonnet 5.5, same brief and plant) passed 10 of 10 and replaces round 1, which T-287's As built and the Retrospective keep as possibly led, with the claims about the guard corrected.

### wall and primitive keep a stale interior flag when they replace a mesh
**Where:** `src/Carve.Server/WallTool.cs:98`, `src/Carve.Server/PrimitiveTool.cs:108`, `src/Carve.Server/ModelStore.cs` (`Define`) · **Rubric:** correctness (interface between T-283 and T-284/T-285/T-286) · **Severity:** minor

`DefineGenerated(..., interior: null)` leaves the flag as `Model.With` carried it. `prism` and `sweep` pass `inward`, and `define_mesh` passes its argument (false when absent), so those three set the flag fresh; `wall` and `primitive` keep the old name's flag. `prism {"name":"x",...,"inward":true}` then `wall {"name":"x",...}` gives an outward wall still marked interior, and `check` reports `interior-outward`. Tiling, in the same `Define`, is reset by every definition, so the two flags follow opposite rules. No test covers a generator replacing an interior mesh. (Same defect as the first finding of the flags section.)

**Outcome:** fixed

*Answer:* as the first finding of the flags section.

### The prism guide bullet leaves out the tiling mark
**Where:** `guide/meshes-colours-and-surfaces.md` (the `prism` bullet) · **Rubric:** user docs kept current (Working rules) · **Severity:** minor

The `wall` and `sweep` bullets say the mesh is marked tiling, that `check` skips UV overlap, and that `bake` needs `unwrap` first. The `prism` bullet does not, although `PrismTool` sets `tiling: true` and its description says so (`PrismTool.cs:23`).

**Outcome:** fixed

*Answer:* the prism bullet has the tiling sentence.

### The Shapes row in CLAUDE.md is missing the three new stages and their six breaks
**Where:** `CLAUDE.md:96` · **Rubric:** tracker hygiene / docs · **Severity:** minor

The row lists the stages and every `CARVE_SHAPES_BREAK` value but not `WallStage`, `PrismStage`, `SweepStage`, `ShapesChecks.CheckerSample`, nor the breaks `wall-winding`, `wall-uv-mirror`, `prism-cap-mirror`, `prism-inward-unflagged`, `sweep-no-mitre`, `sweep-twist`.

**Outcome:** fixed

*Answer:* the Shapes row lists the three stages, `ShapesChecks.CheckerSample` and the six breaks.

### get_mesh does not document its new `interior` and `tiling` fields
**Where:** `src/Carve.Server/GetMeshTool.cs:223-224` · **Rubric:** correctness of descriptions / help · **Severity:** minor

`get_mesh` now returns `interior: true` and `tiling: true`, but neither its description nor its `help` Reference names either field. An agent reading `get_mesh`'s own help cannot learn what `tiling` means or that it blocks `bake`.

**Outcome:** fixed

*Answer:* `get_mesh`'s help Reference names `interior` and `tiling`.

### T-284's As built is out of date on the tiling change
**Where:** `docs/tasks/T-284-the-wall-tool.md:81,83-84` · **Rubric:** As built against the diff · **Severity:** nit

It says the stage checks "`check` saying only UV overlap" and that T-298 was "filed off-milestone". Since T-298, `WallStage` expects `check` to say nothing, and T-298 was pulled into M-43.

**Outcome:** fixed

*Answer:* T-284's As built is current on tiling and on T-298 being pulled into M-43.

