---
description: >-
  Review of M-48
---
# RV-212 — Review of M-48

**Status:** Answered

**Reviews:** M-48

**Round:** 1

**Previous:** —

**Diff:** 8d4b58ce632f4fb28a4c1381cebae7d8d4616c17 against origin/main

**Criteria:** e313a21052a80a3fee4b73d5377f88b3a82ea609

**Reviewer:** claude-opus-5-5 (three reviewers: the drawing core and nodes; the scenario stage and shared checks; the whole diff)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD` with
     the tracker's docs/ left out (reviews.diff_patch_id computes it). Criteria: filled at reserve,
     a fingerprint of the reviewed item's acceptance criteria and the design decisions they cite;
     leave it as it is. Reviewer: the model or agent that reviewed. The reviewer writes one ### per
     finding under ## Findings, saying what was found and where, with an **Outcome:** line left as
     —; the implementer fills each with `fixed`, `skipped: <reason>`, `no change needed: <reason>`
     or `deferred to <ID> (owner: <who>): <reason>`, then sets **Status:** Answered. Several
     reviewers in one round write into this one file, each under its own `## Findings: <its part>`
     heading in place of ## Findings; every ### under any of them is a finding. See the cairn
     skill's references/artifacts.md and orchestration.md. -->

## Findings: the drawing core and nodes (claude-opus-5-5)

### A fill loses its samples at rect's top and bottom edges: the area clip is wrong for fills
`src/Patina.Graphs/Nodes/Drawing/DrawingCore.cs:170` (rubric 1). A sample row's crossings are built only when the sample's centre `sy` is within `[_v0, _v1]`, but line 212 weights a sample by the share of its eighth-texel span inside `rect`, which is above 0 for a sample whose centre is just outside. That sample then gets winding 0 and `Sample` reads it as outside the fill. The result is a texel below the area-clip value by up to 8 x 0.5 / 64 = 1/16, about 16 levels. It happens when `frac(v1 * size)` lies in `(j/8, j/8 + 1/16)`, and the matching case at `v0`. The u direction is not affected, because crossings are counted whatever `sx` is. Strokes are not affected either. Probe (the real core, a scratch copy): a filled square covering the image, size 64, `rect` `[0, 10.05/64, 1, 32.05/64]`. Row 32 reads **0.0000** where its area is 0.05 (13 levels), while a stroke covering the same texels reads 0.0500. Under ruling S the clip is an area clip at an eighth of a texel, so this is a defect, and it would show in the 512-against-2048 check at a fill's clip edge. No test catches it. `TheClipHoldsAtEachEdgeOfRectAndNothingShowsOpposite` (`DrawingCoreTests.cs:166`) uses a stroke and a texel-aligned `rect` (0.25 x 16). In the samples, key3's `v1` 0.84 happens to fall outside the bad bands at both 512 and 2048. Fix direction: build crossings for every row whose span meets `rect`, that is `sy + 0.5/N > _v0 && sy - 0.5/N < _v1`.

**Outcome:** fixed

Fix: `DrawingCore` builds a row's crossings for every sample row whose span meets `rect` (`sy + 0.5/N > v0 && sy - 0.5/N < v1`); `AFillKeepsTheAreaOfRowsRectCutsAtItsTopAndBottom` reads 0.9 and 0.05 (the old code, shown failing, 0.875 and 0). Every sample regenerated without `--canonical`: no PNG changed (bytes identical).

### `d` at the cap with large coordinates allocates gigabytes in CheckParameters and stalls evaluation
`src/Patina.Graphs/Nodes/Drawing/PathData.cs:151-152`, `:21`, `Flattening.cs:57`, `DrawingCore.cs:103-108` (rubric 1). No bound is put on coordinates. Each Bézier or arc is capped at `MostSteps` = 65,536 points, and `MostCharacters` allows about 1,160 cubics. Probe: `"M0 0C" + "9e9 0 0 0 0 0 " x 1160` (16,245 characters, no fault) gives **76,021,761 points and 4.30 GB allocated in 2.1 s at size 1**, which is the `PathNode.CheckParameters` call (`PathNode.cs:264`) that runs on every define or edit. Evaluating it would then build two `Segment[]` of 76M entries (about 4.9 GB). `_edgeBands` is built by scanning every edge once for each of the `size/32` bands, 256 x 76M predicate calls at 8192, so it does not finish in practice. This all runs inside the global `lock (Prepared)` (`DrawingCore.cs:57`), so it also blocks every other drawing node. The cap's comment ("room for about 800 line commands") covers lines only. A cap on total flattened points, or on coordinate magnitude, is missing. The band loop should go over each edge's own bands instead of every band over every edge.

**Outcome:** fixed

Fix: By the person's ruling "Both limits" (2026-12-23): `path` faults on any point or `A` radius past ±16 UV (`PathData.MostReach`, "command n 'c' has a point or arc radius past 16 UV either way...") and on a mark past `PathData.MostPoints` = 4,194,304 points ("flattens to more than 4194304 points at 8192 texels..."), counted per command group so it stops early; the budget is enforced in `CheckParameters`, which now flattens at `TextureGraph.MaxSize` (8192), so a graph that checks clean draws at every size and evaluation never meets it. `arc` and `rounded_rect` need neither: their parameters are already 0..1 (at most about 3,217 steps a curve). The edge-band build walks each edge's own bands, not every band over every edge (same bands for any crossing, bytes unchanged). Tests: reach faults in `EveryNewFaultNamesTheCommand`, `AMarkPastMostPointsAt8192IsAFaultWhenTheGraphIsChecked` (600 cubics fault, 590 pass). `guide/patina/nodes.md` gives both limits.

### Flattening's MostSteps cap silently breaks the 1/256 bound, and the bound's numbers in the docs are stale
`src/Patina.Graphs/Nodes/Drawing/Flattening.cs:56-57,70`, `PathData.cs:152` (rubric 1, rubric 7). At the cap, `n` is clamped with no fault and no note, so the chord error can be far past `Tolerance`. Probe: `Flattening.Arc` of a circle with radius 1e5 UV at 8192 gives 65,536 steps, chords of 78,540 texels and a sagitta of **0.94 texel** (240 times the tolerance). About 0.35 texel of that error falls within an image's width of the start. `path`'s `A` reaches this with `M 0 0.5 A 100000 100000 0 1 1 0 0.50001`, a large-arc flag and huge radii. `arc` and `rounded_rect` (radii up to 1, at most 3,217 steps) do not reach it. The surrounding numbers are stale since T-378 set 1/256:
- `MostSteps`' comment says a full turn of radius 1 at 8192 "needs about 400". It needs about 3,217.
- `PathData`'s summary (lines 12-14) still says `8 * 0.25` and "within a quarter texel".
- `DrawingParameters.cs:8` says "a texel whose centre lies outside it is exactly 0", which is the clip ruling S replaced.
- The test `AnArcIsFlattenedWithinAQuarterTexel` (`DrawingCoreTests.cs:187`) is misnamed, since it asserts `Tolerance`.
- T-376's As built still gives `n = ceil(|sweep| * sqrt(R / 2))`.

**Outcome:** fixed

Fix: Under `MostReach` no curve nears `MostSteps` at 8192 (the most is about 14,600, an `S` with its reflected control at 48); `AtTheReachNoCurveComesNearMostStepsAt8192` holds the extremes (C+S, Q+T, a whole turn of radius 16 with its chords checked against 1/256, a scaled-up half at 22.6) under half of `MostSteps`. The stale numbers are fixed with the whole-diff finding below.

### T-378's "a half ellipse equal to path's A" has no test
`tests/Patina.Graphs.Tests/ArcNodeTests.cs:79` (rubric 2). The Scope bullet asks for `arc` to equal `path`'s `A` for the same arc. `AHalfEllipseIsItsPointsWorkedByHand` compares against hand-worked polyline points instead. T-378's As built defers the comparison until T-377 lands ("with it landed, a test beside it can compare the two"). T-377 has landed, and no such test exists in ArcNodeTests or PathCurvesTests. If `arc` and `A` differed in angle sense or tilt, nothing would fail.

**Outcome:** fixed

Fix: `ArcNodeTests.AHalfEllipseEqualsPathsAForTheSameArc` draws the tilted half ellipse by `arc` and by `path`'s `A` at 128 and finds no texel more than 1 level apart; `A` with its sweep flag flipped (the other half) differs in over 200.

## Findings: the scenario stage and shared checks (claude-opus-5-5)

### SwatchTiling.Predict's new luma classing changes what TextStage's cube judges
`scenarios/Carve.Scenario.Patina/SwatchTiling.cs:44-48` (the new `Kind`), reached with defaults from `TextStage.cs:277`. Rubric 1 (it breaks something elsewhere). The old rule classed a texel white on **red** >= 128. The new default classes it on **luma** >= 128, black <= 127.99, neither between. For the grid's grey texels this is the same: I checked all 256 grey levels and none changes class or falls in the gap. But TextStage hands `Predict` the legend's texels, which are not grey: plastic `#d8d4c8` mixed with ink `#202020`. Any edge texel with a mask of about 0.467 to 0.478 is now black where it was white. Example: (129.5, 127.4, 121) has red 129.5 (white before) and luma 127.4 (black now). In the committed `samples/graphs/legend/base_colour.png`, 5 texels change class. So the set of pixels the text cube judges has changed. Ruling A doesn't cover this: it lives in `ByFace`, which TextStage doesn't call. The remark at `SwatchTiling.cs:36-38` ("its defaults split at 128 as before") and the As built's "defaults unchanged" are both false for TextStage. Reading red when `whiteMin`/`blackMax` are left at their defaults would keep the old behaviour.

**Outcome:** fixed

Fix: `SwatchTiling.Predict`'s `whiteMin`/`blackMax` (and `SwatchCubeCheck.ByFace`'s) default to null, and left null a texel is white at red 128 or more and black below, the code before T-380 exactly; luma classing is used only where they are given, by the drawing cubes (`SwatchCubeCheck.Judge`, 150 / 60). Ruling A stays in `ByFace` for every cube. The remark and `TextStage.cs:276` ("white at red 128 or over") now say what the code does. `scenario-patina-drawing` passes.

### No check that a mark stays inside its tile ("no mark crosses a tile's edge")
`DrawingStage.cs:190-191` (the tiled cell). Rubric 2. The Scope bullet says the tiled cell shows the clip: no mark crosses a tile's edge. The tiled cell is checked against the same 512 export, tiled. If the drawing core wrapped a mark across the image edge, the export would hold the wrapped texels, the prediction would hold them too, and the cell would still pass. The byte-for-byte check against the committed PNGs doesn't help, because `tools/Patina.SampleGraphs` remakes those PNGs from the same code. The half-image shift break (`DrawingStage.cs:426`) shifts the prediction, not the product, so it shows a wrong prediction failing, not a wrap. The As built's "the outer 2 texels of every 512 export are one background colour" was measured by the frame review; the stage doesn't check it. ringed-planet has no `rect` and no clip check at all, so nothing in this stage would catch its ring wrapping.

**Outcome:** fixed

Fix: `DrawingStage.CheckBorder`: every 512 export's outer 2 texels must be its corner texel's colour (measured 0 off on all five exports, in `drawing-checks.tsv`). A mark the core wrapped across the image's edge would be in the export and so in the prediction; here it fails. Break "marks moved across the image's edge" (the base colour moved half an image, wrapping) fails it on all four samples (96 to 4,073 texels), ringed-planet included.

### The halo's "no glow past the image edge" check cannot fail on a wrap in this sample
`DrawingStage.cs:346` and `:357`. Rubric 2. The trace's `rect` is u/v 0.08 to 0.92, so at 512 it stays at least 40 texels from every edge. The glow is `blur` `smooth` at radius 0.01: 5 texels a pass, 15 at most over three passes. So the glow is 0 within 16 texels of the edge whether or not the blur wraps, and the check holds for the very fault it names. It would only fail if the clip failed and the trace ran to u 1. No break is made for it.

**Outcome:** fixed

Fix: `blur` wraps by design (so that it tiles), so a glow reaches past the image's edge only when the trace comes within the blur's reach of it, which the `rect` clip prevents. The check stays (no glow within 16 texels of the edge) and is now shown failing on that fault: break "the trace's rect opened to the whole image" sets the trace's `rect` to 0..1 through `edit_graph`, exports `trace` and `glow` at 512, and the check fails (906 texels of glow within 16 of the edge, the wrapped glow at u 0 among them).

### Several checks are never shown failing (Goal: "Every check is shown failing")
Rubric 2. These have no break, required or recorded, in `drawing-breaks.txt`:
- the clip check, texels past `rect` (`DrawingStage.cs:224`);
- "the mark reaches the edge" (`:236`);
- the halo, beside the trace (`:356`) and at the edge (`:357`);
- ringed-planet's "outside the disc not the planet's colour" (`shown`, `:369`; the back-over break probes only `Hidden`, `:377`);
- the sphere silhouette (`:133`).

The person's ruling relieves the sphere and cube of the u-mirror only. It says nothing about the clip, halo or ring checks. A one-texel change to the far side of `rect` in the decoded 2048 texels, made on the scenario's side as the 2048-unfiltered break is, would show the clip check failing.

**Outcome:** fixed

Fix: each now has a required break in `drawing-breaks.txt`, made on the scenario side, that fails the check it names: one texel past each `rect` changed in the decoded 2048 texels (the clip check, 1 texel, on phosphor-trace, orbits and bezel); each mark cleared from the band inside its `rect` ("the mark does not reach its rect's edge", all three); the glow left out (the halo beside the trace, 4,676 of 4,676) and the trace's `rect` opened (the halo at the edge, above); the ring not drawn outside the planet's disc (every texel past radius 0.22 painted the planet's colour: 0 hidden, 122 shown); a pixel painted outside the sphere (the silhouette, 1 pixel, on all four samples). Only the cube's u-mirror stays recorded, as ruled.

### The drawing cubes' texel classes (luma 150 / 60) are a new rule with no recorded ruling
`DrawingStage.cs:31-32`, used at `:165`. Rubric 1 and the task's Notes ("a rule the existing library checks do not settle goes back to the person"). The grid splits texels at 128. The drawing cubes leave every texel with luma between 60 and 150 unjudged, along with every pixel whose footprint (twice the footprint, under D) touches one. The As built lists rulings A and D and says "no threshold moved", but neither the As built nor the stage's comment records where 150 and 60 come from or that the person ruled them. Judged counts are healthy (front 54,439 to 64,286), so the check is not empty. The finding is that this band was chosen, not ruled.

**Outcome:** no change needed: the person ruled 2026-12-23 to keep 150 / 60 for the drawing cubes

The ruling is recorded at the constants (`DrawingStage.cs`, `CubeWhiteMin`/`CubeBlackMax`) and in T-380's As built.

### PhosphorTraceBoundedMemoryTests is not in CLAUDE.md and the suite estimate is unchanged
`tests/Patina.Server.Tests/PhosphorTraceBoundedMemoryTests.cs` (an 8192 export with a 10-minute deadline, in `patina-regression`). Rubric 7. The `tests/Patina.Server.Tests` row of `CLAUDE.md` names the regression classes (`PatinaProcessTests`, `ExportBoundedMemoryTests`, `TransformDistanceBoundedMemoryTests`, `TextBoundedMemoryTests`) but not this one. `patina-regression`'s `est-seconds` (`tests.json`, 1240) was not raised for it, though orbits' 8192 export alone took 125.9 s in Debug (As built).

**Outcome:** fixed

Fix: `CLAUDE.md`'s `tests/Patina.Server.Tests` row names `PhosphorTraceBoundedMemoryTests` (the phosphor-trace base colour at 8192, a 10-minute deadline); `patina-regression`'s `est-seconds` is 1450, from `cairn test report --since 12h` (wall 1,452.6 s).

## Findings: the whole diff (claude-opus-5-5)

### The flattening comments still describe T-376's quarter-texel bound after T-378 moved the shared bound to 1/256
`src/Patina.Graphs/Nodes/Drawing/PathData.cs:12-14` (T-377's doc comment) gives a Bézier's steps as `n = ceil(sqrt(K * size / (8 * 0.25)))`, "which keeps every chord within a quarter texel". The code at `PathData.cs:152` divides by `8 * Flattening.Tolerance` (1/256). `src/Patina.Graphs/Nodes/Drawing/Flattening.cs:16` says of `MostSteps` that "a full turn of radius 1 at 8192 needs about 400". That figure is right at 1/4 (2π·sqrt(8192/2) ≈ 402). At 1/256 the same turn takes 2π·sqrt(8192·32) ≈ 3,217 steps. T-376's As built (`docs/tasks/T-376-...md:119-120`, "n = ceil(|sweep| * sqrt(R / 2)) ... at most a quarter texel off") is the hand-off the other members built against, and the diff no longer does that either. The cause is the same cross-member change in every case: T-378 changed the shared constant and did not update T-376's and T-377's comments. Rubric 1 (correctness of what the code says about itself) and 7 (As built against the diff). The rulings are not in question; only the text is stale.

**Outcome:** fixed

Fix: `PathData`'s summary gives `8 * Tolerance` and 1/256; `MostSteps`' comment gives 3,217 for radius 1 and about 14,600 within `MostReach`; `DrawingParameters`' `rect` describes ruling S's area clip; the test is renamed `AnArcIsFlattenedWithinTheTolerance`; T-376's As built gives `n = ceil(|sweep| * sqrt(R / (8 * Tolerance)))`, naming the old quarter-texel form.

### The cube helper now sorts texels by luma rather than red, and M-47's text stage relies on the old split
T-380 changed `SwatchTiling.Predict`'s default sort from "red >= 128" to luma (`scenarios/Carve.Scenario.Patina/SwatchTiling.cs`, the `Kind` function; its remark at :38 says the defaults "split at 128 as before" because the grid's texels are grey). `TextStage.cs:277` calls `Predict` with those defaults on the legend's coloured texels (`#d8d4c8` over `#202020`). The comment above that call (`TextStage.cs:276`) still says "as SwatchTiling reads its grid: white at 128 or over" of the red channel. On a legend edge texel the split moves from t ≈ 0.522 to t ≈ 0.533, so a few antialiased texels change class. T-380's As built (`docs/tasks/T-380-...md:79`) says "Helpers widened, defaults unchanged", but the defaults did change for this caller. `scenario-patina`, which is in T-380's Verify, passed, so the effect looks harmless. Still, both the As built and the M-47 comment are wrong about it. Rubric 7, and rubric 1 for the stale comment on the other member's side of the interface.

**Outcome:** fixed

Fix: as the scenario-stage finding above: left at its defaults `Predict` classes on red 128 again, so TextStage's legend texels class as before T-380; `TextStage.cs:276` says "white at red 128 or over"; T-380's As built says the defaults classed by luma until RV-212 and now read red as before, with luma only for the drawing cubes.

### The catalogue tells agents that drawn marks agree "at every size"
The `arc`, `path` and `rounded_rect` entries (`src/Patina.Server/NodeCatalogue.cs:43-45`) each end with "Edge texels are 8 x 8 sampled, so a mark agrees with itself at every size". What was built and ruled is narrower: 2048, box-filtered 4 x 4, lies within 4 levels of 512, on the drawn masks only (T-376's rulings A and G1). `guide/patina/nodes.md:82` already says this correctly: "agrees with itself within 4 levels". This text is what `nodes` serves to agents, and it promises more than any test holds. Rubric 1 (docs accuracy against the code and the rulings).

**Outcome:** fixed

Fix: `arc`, `path` and `rounded_rect` now end "Edge texels are 8 x 8 sampled, so at 2048 box-filtered to 512 a mark is within 4 levels of 512"; `NodeToolTests` (the 3,686 cap) passes.

## Summary

Round 1 of M-48, split three ways because the diff (52 files, about 2,900 lines) has two separate risk areas: the drawing core's numerics and parser, and the scenario's shared check helpers, which older stages also use. A third reviewer read the whole diff for what falls between members, the rebase with M-47's text node, the docs and the tracker. All three ran on claude-opus-5-5, at least as strong as every implementer.

- Covered DrawingCore (coverage rule, nonzero winding, the skip-to-centre bound, which is sound since samples lie within 0.62 texel of the centre and the 0.77 margin covers the 1/16 ramp, cell binning with reach + half diagonal, which misses no segment, tile and cap determinism), Flattening, the PathData parser (S/T reflection, relative after Z, implicit repeats, F.6.5/F.6.6, flags, the series Angle's accuracy and quadrants), the three nodes' radius clamp and turnsAboutRect, the registry and the listed tests; findings 1 and 2 and the cap's sagitta were confirmed by running the real core in a scratch copy, outside the worktree. Not measured: wall-clock time and memory of a normal 8192 export, and a NaN arc centre from endpoints closer than about 1e-160 (x1*x1 underflows, so 0 * inf gives NaN; the points then drop out harmlessly on net10's saturating cast, which I did not run).

- Covered DrawingStage whole, the diffs to PatinaStages, SwatchTiling, SwatchCubeCheck, LibrarySphere, the csproj and tests.json, every caller of the widened helpers (LibraryStage, SwatchTiling/SwatchCubeCheck's own grid checks, TextStage), the two new test files, and the last run's drawing-checks.tsv and drawing-breaks.txt. Clean: LibrarySphere and ByFace/Judge keep their old defaults for every older caller (ruling A applied as ruled, spread 2 only through Judge); the four Scope breaks are each caught by the check meant; the 512 export is compared byte for byte; the clip crops, size check, suite selection and determinism are sound. I did not look at frames, run anything, or measure the suite's wall time against the 300 s guard (est-seconds 150). Note: `cairn test artifacts` copied the last run into the worktree's ignored `test-artifacts/`; I left it there.

- Covered the shared interfaces across members and the rebase (NodeRegistry, NodeCatalogue, GraphFaultTests, NodeToolTests/MeshNodeToolTests, PatinaStages, tests.json, CLAUDE.md, the guide pages): `text` keeps its full `Says` entry, `nodes` gives every type's description, define_graph's index is names alone as NodeTool already said, and every worked example, the three new ones included, is run as written by `Every_types_worked_examples_run_as_written`. Checked the user docs against DrawingParameters and the three nodes' parameters, ranges and defaults; the four samples against samples.md and the sketches (and looked at two swatch PNGs); the Verify lines; As built and the Refactor pass (true: BoxFilter.Diffs replaces the five loops); `cairn lint` is clean, no Hand-off is left, and all five members are Done. I did not build or run any suite (another reviewer may be using the worktree), so define_graph's length after arc and rounded_rect (about 3,117 by the retrospective's 3,098 plus the two names) is estimated, not measured; I did not read DrawingCore's or DrawingStage's logic in depth, which is the other two reviewers' part.
