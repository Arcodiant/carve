---
description: >-
  The rover refined to a third level through the tools, given three LODs within budget and its blockout as collision, and seen at every LOD and in comparison renders, saved as samples/rover-lods.carve
---
# T-331 — The rover's LODs through the tools and their scenario

**Status:** In Progress

**Pri:** P1

**Milestone:** M-12

**Batch:** — (standalone)

**Depends on:** T-328, T-329

**Verify:** core-unit, server-unit, scenario-lods

## Goal

M-12's content: M-9's rover, refined one level further through the tools, with three LODs and a collision level,
seen at every LOD and in the comparison render, every pixel worked from the geometry. It is saved as a sample.

## Scope

- **The agreed sample** (the person, 2026-12-15), typed once in a new `tests/Carve.Core.Tests/RoverLodsSpec.cs`
  beside `RoverSpec.cs`, which it extends and does not edit:

  ```
  LEVEL 2 (new, live): Wheel_FL 24-sided, hub boss + lug ring (inset+extrude on the boss cap)
                       Cab: side windows, inset + recess on +Z and -Z
  LOD  cuts                               Chas Cab Mast Lamp Whl   tris~  budget
  0    live                               L0   L2  L0   L1   L2    1,250  1,500
  1    Axle_F, Axle_R → L1                L0   L2  L0   L1   L1      610    700
  2    depth 0 → L0, Lamp dropped         L0   L0  L0   —    L0      148    200
  COLLISION level 0: 8 convex nodes (Chassis, Cab, Mast, Lamp, 4 wheels), ≤ 16 points each
  ```

  - The triangle figures are the planner's estimates. Work the exact counts in `RoverLodsSpec` and hold them in a
    `core-unit` test (`RoverLodsGeometry`), each by hand.
  - **The budgets are the agreed numbers.** If an exact count passes its budget, ask; do not change either.
  - The insets, depths and window sizes are numbers the sketch does not give. Choose them, name them once in the
    spec, and keep the windows inside the cab's side faces.
  - Collision at level 0 has 8 parts: the four wheel occurrences plus the Chassis, Cab, Mast and Lamp. Lamp is
    collided even though LOD2 drops it, because collision does not follow LODs.
- **A new scenario `scenarios/Carve.Scenario.Lods`**, joined to `Carve.Slnx`, with a `regression` suite
  `scenario-lods` in `tests.json` and stages in a `LodsStages.cs`:
  - **build.** Open `samples/rover.carve` (copied beside the scenario), refine to level 2 through `extrude`,
    `define_mesh` and `set_colour`, then `keep_level 2`, then `define_lod` 0, 1 and 2 and `set_collision 0`. Hold
    `get_parts`' triangles and budgets to the spec, and `check` silent.
  - **frames** (512 unless noted), each LOD from the back left (`[-1, 0.6, -1]`, so the cab-forward, mast-back
    layout shows which way x runs), from the front and from the top. Then a close frame on the mast at LOD1 and LOD2,
    where the lamp is present and then gone. Then `compare` for LOD1 and LOD2, each at 512 and at 256 (the far
    size).
  - **Every pixel is worked from the geometry** `get_mesh` gives, placed by the spec: link `PartsWorld.cs`, the
    Cuts ray test, the shed's camera and `ColourRule.cs`, as scenario-parts does.
    - The difference panel is predicted pixel by pixel from two ray tests, counting only the sure pixels, by
      scenario-parts' rule.
    - The caption's counts must agree with the prediction within the boundary pixels that rule leaves out.
    - The lamp's loss at LOD2 must show as red.
  - **saved.** `save` as `samples/rover-lods.carve`, compared byte for byte. Reopen it, with the frames byte-identical.
  - **Breaks** on the scenario side only, `CARVE_LODS_BREAK`: `cut-ignored`, `drop-ignored`, `lods-swapped` and
    `mirror`. Each must fail the run. List them in a `breaks.tsv`.
- **Docs:** the sample in `CLAUDE.md`'s *Layout* (`samples/` and the new scenario row), and the worked example in
  `guide/parts.md`'s *LODs and collision* section.

## Notes

- **Content for M-12's mechanics, landing with them** (the planning rule). It draws many new frames: plan one agent
  for the build and the checks, and a separate agent for the frame review from the start.
- **M-9's lessons apply here.** The rover is mirror-symmetric about z = 0, so no frame may rest its proof on a probe
  on that plane. The rear-right wheel is hidden from the front-left directions, so the top frame must show all four
  wheels. Hold every shaded frame to a luma contrast check (M-42).
- **Decided by Waystone's filter, for the person to confirm or overturn:** LOD2 drops the Lamp (148 triangles) and
  LOD1 stays wheels → L1, so the LODs get steadily coarser.
- **Pins:** `samples/rover.carve` and scenario-parts stay untouched. Ask before re-taking any baseline.
- The export, the viewer and the game are T-332's.
- **`scenario-lods` is not in `tests.json` at planning** (T-331 adds it), so it could not stand in `**Verify:**` then: add it to this task's `**Verify:**` line as soon as the suite exists.

### Hand-off

Written on Claude Sonnet 5.5, 2026-12-20, at the call checkpoint. HANDOFF, not finished.

Done and committed: `RoverLodsSpec.cs` / `RoverLodsSpec.Model.cs` / `RoverLodsGeometry` (14 cases pass in core-unit): exact triangles 1,248 / 608 / 148 against budgets 1,500 / 700 / 200 (all within; nothing to ask). The scenario `scenarios/Carve.Scenario.Lods` (build, frames, compare, saved stages; `breaks.tsv` written but the four breaks NOT yet run), joined to `Carve.slnx`, suite `scenario-lods` in `tests.json` (added to Verify), `samples/rover-lods.carve` taken from the scenario's own save (byte-compared by the scenario).

Surprises:
- `render` takes sizes 256, 512 and 1024 only, so the agreed far size 128 could not be drawn (the person ruled 256, 2026-12-21; T-334 corrected too). The scenario uses 256 as the far size (`Far` in `LodsStages.cs`). Option to confirm: keep 256 (recommended) or add 128 to render (T-329's code).
- One open failure: `lod2-front` has 7 to 9 sure grid pixels (of ~14,500) on the Chassis +X face beside the front wheel at (94,113,66) against the predicted (93,112,63): blue is 3 off, tolerance is 2. The pixels sit a few px from the wheel's silhouette, so it looks like an edge-filter effect the 'sure' rule does not exclude, not a product fault. It needs a ruling, not an invented number: (a) tolerance 3 for the olive chassis faces in the LOD frames, (b) a stricter sure rule (eight neighbours, `SeenNarrow`) in `PartsJudge.Judge` for this scenario only, or (c) a different front direction (a guess). Recommend (b).
- The front frames are orthographic from (1.6, 1.2, 2.2) (tried to remove the perspective as a cause; it was not the cause); the mast close is from (1, 1.5, 0.5) so the plain LOD 2 mast box has luma spread 32 (the first direction gave 14).
- compare at LOD 1 has no surely-lost or gained pixel (the wheels differ only on edge pixels); the panel is still predicted pixel by pixel. LOD 2 at 512 loses 317 sure lamp pixels, all red.

Left: the ruling above; run the four breaks (each must fail; run as `pwsh -NoProfile -Command "$env:CARVE_LODS_BREAK='cut-ignored'; scripts/run-scenario.ps1 lods -TimeoutSeconds 900"` through `cairn test submit --command ... --resources gpu --requires vulkan`); the frame review by a sonnet subagent (frames are in the job's artifacts; looked at myself: wheel rim and cab window read well); CLAUDE.md Layout row and `samples/` entry; the worked example in `guide/parts.md`; core-unit, server-unit and `cairn lint`; `### As built`; `cairn task T-331 verify` and `finish`. Calls used: about 48; images opened: 4.
#### Second leg (Claude Sonnet 5.5, 2026-12-20/21, ~24 calls, 0 images)

Done: rebased onto origin/milestone/M-12 (clean); CLAUDE.md Layout row for `scenarios/Carve.Scenario.Lods` and the `rover-lods.carve` entry in `samples/`; the worked example at the end of `guide/parts.md`; core-unit and server-unit PASS (core-unit first failed on two sample-wide round-trip tests that did not know `rover-lods.carve` holds LODs: `GeneratedFileTests.Samples` now skips it, `LodFileTests.Every_committed_sample_writes_back_byte_for_byte` expects 3 LODs and collision level 0 for it; no golden touched).

Left, all waiting on the two rulings (the orchestrator's answers had not reached the agent after ~6 minutes): (1) the `lod2-front` colour miss: option (b) needs a scenario-local judge using `SeenNarrow` in `LodsStages.cs`/`LodsFrames.cs`, since `PartsJudge.Judge` is in scenario-parts' `PartsWorld.cs`, which must stay untouched; (2) far size 256 vs 128. Then: clean scenario run, frame review (sonnet subagent, brief from the task message: hub boss with lug ring at level 2 and cab windows at 512 against the dark background, and whether the compare panels' red shows the lost lamp), the four breaks into `breaks.tsv`, copy frames to `G:\My Drive\artifacts\carve\M-12\T-331\round-1`, `### As built`, `cairn lint`, `verify`, `finish`. If answer (1) is (b), the guide/CLAUDE.md need no change; if the far size becomes 128 (render change), T-329's code and guide change and the compare sentence in CLAUDE.md row says 'compare at far size'.

#### Third leg (Claude Sonnet 5.5, 2026-12-21), STOPPED on the outline ruling

The person's rulings of 2026-12-21: far size 256 (render unchanged; "128" corrected to 256 in this file and in T-334's); `lod2-front`: skip pixels at outlines, in the Lods scenario only (a pixel is checked only if all eight pixels around it show the same face, tolerance 2), after showing every failing pixel touches the wheel's outline.

Done: `scenarios/Carve.Scenario.Lods/LodsJudge.cs` (own copy of the judge with the rule, rows in parallel, `outline-rule.txt` written to the run folder with per-frame counts and each plain-rule failure's eight neighbours' faces); `LodsFrames.cs` and `LodsStages.cs` call it. The run takes about 450 s on the runner.

Finding: the 9 failing pixels do NOT touch an outline. All are `lod2-front` Chassis face 5 at (428,272) and (432,272..300 step 4): colour (94,113,66) or (95,113,66) against the predicted (93,112,63), and all eight neighbours' faces are 5. So the rule does not remove them, `lod2-front` still fails (9 of 13,812), and the edge-filter explanation of the first leg is wrong for these pixels. They form a vertical run on x = 432, y 272 to 300, 4 px apart, drifting by one in R from y 288. Not yet explained (candidates: the draw's lighting varies a little over that face, a wheel shadow or ambient term the scenario's shade does not model, or a face the ray test mis-assigns). Counts before the rule (sure) and after (checked) per frame are in the report to the orchestrator: the rule removes 5 to 8 per cent of every frame's grid, none emptied.
