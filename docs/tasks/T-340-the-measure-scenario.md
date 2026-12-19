---
description: >-
  scenario-measure declares the rover's relationships through the tools, measures and casts rays worked from the geometry, breaks two relationships by edits and saves the related rover
---
# T-340 — The measure scenario

**Status:** In Progress

**Pri:** P1

**Milestone:** M-11

**Batch:** — (standalone)

**Depends on:** T-338, T-339

**Verify:** server-unit, scenario-replay, scenario-measure

## Goal

The running product, driven through its MCP tools, shows the milestone end to end on the rover:
- relationships are declared;
- every measure and a ray are checked against numbers worked apart from the product;
- two edits break relationships and the report says so;
- the related rover is saved.

Numbers only: M-11 adds no look and no frame (the person's decision).

## Scope

- **Project** `scenarios/Carve.Scenario.Measure/`, set up as in CLAUDE.md's *Writing a scenario*. It joins
  `Carve.slnx` and gets a `regression` suite `scenario-measure` in `tests.json`, with a layout row in `CLAUDE.md`.
  Stages run in the order of `MeasureStages.cs`, one class per file (a later stage adds its file and one line there).
  Once the suite exists, add `scenario-measure` to this task's `**Verify:**` line (lint refuses a suite not yet in
  `tests.json`).
- **`MeasurePlan.cs`** works every expected number apart from the product, from `get_mesh`'s vertices placed by
  `get_parts`' transforms with its own brute-force triangle code (no product library). It covers distance, gap,
  ground gap, crossing, symmetry worst and ray hits.
- **Stages:**
  1. **Declare** (`DeclareStage.cs`): `open` `samples/rover.carve` (copied beside the scenario), then the six
     relationships of T-339 by `relate`. Each result's block has `broken: []`, and `held` counts up to 6.
  2. **Measure** (`MeasureStage.cs`): every `measure` kind and two `cast_ray`s, each checked against
     `MeasurePlan`. These are distance Wheel_FL–Chassis, gap Cab–Chassis along -y, gap Wheel_FL–Chassis along -z,
     overlap Cab–Chassis (contact, no pairs), clearance Wheel_FL, and the ray from (0.5, 2, 0) down with and
     without `ignore: [Cab]`.
  3. **Break** (`BreakStage.cs`):
     - Cab's translation lifted 0.05 by `define_part`: `cab-seat` broken, `new`, gap 0.05, the other five held.
       Then `undo`: `cab-seat` in `fixed`.
     - The Chassis widened to z ±0.65 by a symmetric `move` of its ±z faces: `wheel-clear` broken (they cross),
       `cab-centre` still held (the widening is symmetric), the rest held. Then `check`, whose warnings name
       `wheel-clear`. Then `undo`.
     - A `run_script` of both breaks: one block.
  4. **Script** (`ScriptStage.cs`): `save_script`, `clear`, run it. `get_parts`' `relationships` are equal, and so
     is the saved file.
  5. **Saved** (`SavedStage.cs`): `save` compared by content with `samples/rover-related.carve` (copied beside the
     scenario), `open`ed again, and `get_parts` showing all six held.
- **Breaks** on the scenario side only, under `CARVE_MEASURE_BREAK`, each of which must fail:
  - `gap-sign`: the expected gap's sign flipped;
  - `mirror-plane`: the plan mirrors across x;
  - `lift-ignored`: the expected Cab lift is 0;
  - `contact-crosses`: the plan counts the Cab's contact as crossing.

  They are kept as a table in the milestone's evidence folder.

## Notes

- **Decided at planning (2026-12-15), by the person:** the rover, numbers only, no new render look;
  `samples/rover.carve` stays byte for byte.
- Before writing the plan's numbers, check each against T-335's, T-336's and T-339's tests and As built. If the
  product and the plan disagree, find out which is wrong from the geometry; do not loosen the plan's number.
  Disagreements that are the spec's go to the person in one question (M-4 and M-9's lesson).
- Concrete: Sonnet.
- Measure the suite's run time. If it is past two thirds of its timeout, ask before splitting.
- A rule the spec does not settle, or a check this would loosen, goes back to the person rather than landing.

### As built

Built on Claude Sonnet 5.5, as one agent, no subagents, no images (numbers only, no frames).

- **Scenario** `scenarios/Carve.Scenario.Measure/` (joins `Carve.slnx`; suite `scenario-measure` in `tests.json`; layout row in
  `CLAUDE.md`). Stages in `MeasureStages.cs` order: Declare, Measure, Break, Script, Saved, one class per file. A run takes about
  9 s (est. 30 s), far under the timeout. `MeasurePlan.cs` places `get_mesh`'s vertices by `get_parts`' transforms and works distance,
  gap, ground gap, crossing, symmetry worst, centres, ray hits and which of the six relationships hold, with its own triangle code.
  The Break stage's expected broken sets come from the plan's own copy of each edit, not from the product.
- **Deviations from the spec (T-247 and tool facts, for the person to see):**
  - the widening is one `move` of the +z face with `symmetric: "z"` (its mirror partner follows), not a pair of moves: a
    script may not move a hand-made mesh (T-247), and two separate moves would break `cab-centre` between them;
  - so "a `run_script` of both breaks" cannot widen the Chassis; the script is the Cab's lift plus `define_part` of Wheel_FL to
    z 0.6, which breaks `cab-seat`, `wheel-clear` (its inner face goes through the chassis side) and `front-pair`; one block, held 3;
  - `check` needs `mesh` on a multi-mesh model and answers a tool error when not ok; its warnings are read all the same.
- **Ray tie**: the Cab's underside and the Chassis top are both at 1.2; the product lists the Chassis first (part order in the
  tree), where the description says only "by part". The plan orders ties by tree order. Worth one sentence in the description.
- **Samples**: `rover.carve` and `rover-related.carve` are copied beside the scenario and read from the repo's `samples/`;
  `rover.carve` is untouched, and `save` after the break/undo/script round trips equals `rover-related.carve` byte for byte.
- **User docs**: nothing needed (no tool, argument, sample or run condition changed for a user).
- **Break table** (each run with `CARVE_MEASURE_BREAK`; the clean run passes):

| Break | Fails |
|---|---|
| `gap-sign` | gap Wheel_FL-Chassis -z, lift's cab-seat gap |
| `mirror-plane` | front-pair worst; broken sets of lift and widen (front-pair expected) |
| `lift-ignored` | lift broken/held/gap; the both-script's broken set |
| `contact-crosses` | overlap Cab-Chassis crossing |

- Not checked: the scenario run through the queue (`cairn test`), only `run-scenario.ps1 measure` here.
