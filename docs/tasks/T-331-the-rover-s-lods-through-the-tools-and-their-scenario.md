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

### As built

Every implementing agent ran on Claude Sonnet 5.5 (three legs before this one, and this one); the diagnosis of the `lod2-front` colour miss ran on Claude Opus 5.5 (2026-12-21).

**The sample.** `tests/Carve.Core.Tests/RoverLodsSpec.cs` (+ `RoverLodsSpec.Model.cs`, `RoverLodsModel.Build()`) types the agreed sample; `samples/rover-lods.carve` is the scenario's own save, byte-compared. Level 2 on Cab (windscreen and two side windows, `WindowInset` 0.12, `WindowDepth` 0.03, glass `#3E5C76`) and Wheel_FL (24-sided, boss + lug ring, `LugInset` 0.04, `LugDepth` 0.03). Exact triangles: LOD 0 1,248 (budget 1,500), LOD 1 608 (700), LOD 2 148 (200). Per kept node: Chassis L0 12; Cab L0 12, L2 60; Mast L0 12; Lamp L0 12, L1 28; Wheel L0 28 (8-sided), L1 124 (16-sided), L2 284 (24-sided). Kept levels: Cab and Wheel_FL 0..2, Lamp 0..1, Chassis and Mast 0; LOD 1 cuts Axle_F and Axle_R to level 1, LOD 2 cuts depth 0 to level 0 and drops Lamp; collision level 0, 8 parts, at most 16 points each. Spec helpers: `LodList`, `Edits`, `Paint`, `RefinedParts`, `GlassFaces`, `BossRimFaces`, `CollisionLevel`, `CollisionParts`, `CollisionMostPoints`.

**The run folder** (`scripts/run-scenario.ps1 lods`): `frames/` (19 PNGs: `lod{0,1,2}-{back-left,front,top}` at 512, `mast-lod{1,2}`, `compare-lod{1,2}-{512,256}`, `reopened-*`), `user-data/`, `run.json`, `lods/rover-lods.carve` (the save), `judge.txt` (sure grid pixels and wrong ones per frame). The far size is 256 (`render` takes 256, 512, 1024 only; the person's ruling of 2026-12-21; T-334's text corrected).

**Adding a stage.** A static method in `LodsStages.cs` called in order from `LodsScenario.RunAsync` (build, frames, compare, saved); judge a frame with `CheckWhole(frame, placed, direction, least, ...)` (caption, `LodsJudge.AllRight`, `LodsJudge.TellsMirrorAndUp`, contrast); expected geometry from `LodsWorld.Draw(part, lod)`; a break is a `LodsBreak.Value` test plus a row in `breaks.tsv`.

**The colour miss and the rulings.** `lod2-front` first failed at 9 of about 14,500 sure pixels on the Chassis +X face beside the front wheel ((94, 113, 66) drawn, (93, 112, 63) predicted, tolerance 2). The person ruled "skip pixels at outlines" (2026-12-21); it was not used, because none of the 9 touches an outline (all eight neighbours show the same face). The cause, found by the Opus 5.5 diagnosis: the scenario gave `ColourRule` one view direction for the whole frame while the renderer lights each pixel as seen from the camera's position, also in an orthographic draw. **Decided by Waystone's filter, not the person, for the person to confirm or overturn:** in the Lods scenario only (`LodsJudge.cs`) the reflected terms (the light's specular, `SkySpecular`) are worked from each pixel's direction to the camera (the camera's position and the ray's hit point); the directional light's own direction stays fixed per frame; no constant is fitted; the outline rule is removed; tolerance stays 2; `ColourRule.cs`, `PartsWorld.cs` and scenario-parts are untouched. Before: 9 of 13,812 checked (outline rule) and 9 of about 14,500 under the plain rule failed in `lod2-front`. After: 0 wrong in all 19 judged frames (for example `lod2-front` 14,530 sure, 0 wrong). Noted in `docs/bugs/B-8-*` as a possible cause, not proven; fixing the shared rule stays with B-8.

**Time.** The clean run took 427 s; it is now about 100 to 180 s on the runner (queue and load vary). The cost was serial ray tests: `LodsJudge.TellsMirrorAndUp` (a parallel copy of scenario-parts' rule, same rule), the contrast and sure-pixel counts now run rows in parallel. No pixel is checked less.

**Breaks** (`breaks.tsv`, observed column): each of `cut-ignored`, `drop-ignored`, `lods-swapped`, `mirror` fails the run for its own reason. `lods-swapped` first crashed the mast close (no lamp in the expected LOD 1); fixed, then it failed on its checks. Run on the committed code; the clean run of that code passes with 19 identical frames.

**Frame review** (a Sonnet 5.5 subagent, on the clean run's 19 frames): all read as meant; cab windows read at 512 as blue recesses; the hub boss reads as a pale disc, but the lug ring reads as a ring, no separate lugs are seen (the sketch says a ring, not lugs); the compare panels' red shows the lost lamp at LOD 2 (plus a thin wheel fringe) and nothing at LOD 1; reopened frames match. Frames kept in `G:\My Drive\artifacts\carve\M-12\T-331\round-1`. Not checked: the frames pixel by pixel by the reviewer; the dark-wheel tolerance 4 (B-8) was not re-measured under the per-pixel direction.
