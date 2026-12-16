---
description: >-
  measure gives the distance, gap, overlap or clearance between parts with the points they come from, and cast_ray lists what a ray through the model hits
---
# T-338 — The measure and cast_ray tools

**Status:** In Progress

**Pri:** P1

**Milestone:** M-11

**Batch:** — (standalone)

**Depends on:** T-335, T-336

**Verify:** core-unit, server-unit, scenario-replay

## Goal

An agent measures through two read-only MCP tools: `measure` (distance, gap, overlap, clearance) and `cast_ray`
("what is directly below this wheel?"). Both answer with numbers and the points they come from, worked by T-335's and
T-336's Core queries.

## Scope

- **`measure {kind, a, b?, axis?, verbosity?}`** in `src/Carve.Server/MeasureTool.cs`, as agreed:
  - `distance {a, b}`: `{distance, a_point, b_point, a_face, b_face}`, 0 when touching or crossing.
  - `gap {a, b, axis}`: `{gap, a_point, b_point}`. Negative when they already cross, by how far `a` must back off;
    `gap: null` with a sentence when `a` would never meet `b`.
  - `overlap {a, b}`: `{crossing, pairs:[{a_face, b_face}] (first 20), count, a_inside_b, b_inside_a}`, where a
    containment is `true`, `false` or `"not tested (open)"`.
  - `clearance {a}`: `{nearest, distance, a_point, b_point}`, or `nearest: null` for a lone part.
  - Numbers in metres, as get_parts' world bounds read (single precision noted).
- **`cast_ray {origin, direction, reach?, ignore?, verbosity?}`** in `src/Carve.Server/CastRayTool.cs`:
  `{hits:[{part, mesh, face, distance, point, normal, front}]}`, nearest first; reach defaults to unbounded.
- **Errors**: each a tool error naming the argument. An unknown or empty part. A missing `b` or `axis` for the
  kind. A zero direction. An argument the kind does not take: `measure {kind:"clearance", b:...}` is refused rather
  than ignored.
- **Read-only**: neither pushes a step. Both go in `EveryToolStage.NotModelChanging` and in `RunScriptTool.Refused`
  (as `select` is), and the refused-list test is updated.
- **Descriptions** under 3,686 characters, each with one worked example on `samples/rover.carve` run as written by a
  test that opens the sample. The rest goes in a `Reference` served by `help`, with `HelpTool.Entries` rows. The
  examples:
  - `measure {"kind":"distance","a":"Wheel_FL","b":"Chassis"}`, distance 0.02;
  - `cast_ray {"origin":[0.5,2,0],"direction":[0,-1,0]}`, Cab first at 0.6, then Chassis.

  Work each result against T-335's and T-336's tests before writing it.
- **Docs**: a *Measuring* section in [guide/asking-the-mesh.md](../../guide/asking-the-mesh.md) with every kind's
  example, and two rows in [guide/tools.md](../../guide/tools.md).
- **Tests** in `tests/Carve.Server.Tests/MeasureToolTests.cs` (`unit`, `ToolHarness`):
  - every kind on the rover;
  - every error;
  - the instance case: `Wheel_RR`, measured through its source placed;
  - the result shapes at each verbosity.

## Notes

- **Decided at planning (2026-12-15), by the person:**
  - `measure` with a kind, plus a separate `cast_ray`;
  - the result shapes in the agreed sketch (in M-11's file);
  - open containers say containment was not tested.
- Presentation only: if this task finds itself deciding what a measure means, that belongs in T-335 or T-336's Core
  code; ask rather than decide it here.
- Concrete, on decided records: Sonnet.
- Pins it will likely trip; ask before re-taking any of them:
  - the tool count in `ToolHarnessTests`;
  - any tools/list digest;
  - `RunScriptTool`'s refused-list test;
  - `QuickReferenceTests`.
- Shared files with T-337 and T-339 (`CarveServer.AddTools`, `HelpTool.Entries`, `guide/tools.md`,
  `EveryToolStage.cs`): each only adds, so a conflict keeps both sides.
- The acceptance round (T-341) must not be led by these texts: keep table, leg and tabletop out of every
  description and help text.
- A rule the spec does not settle, or a check this would loosen, goes back to the person rather than landing.

### As built

Built on Claude Sonnet 5.5, as one agent, no subagents, no captures (no images).

- **Tools:** `MeasureTool.cs` (`measure {kind, a, b?, axis?}`) and `CastRayTool.cs` (`cast_ray {origin, direction, reach?, ignore?}`)
  over T-335/T-336's `Measure.Distance/Gap/Overlap/Clearance/Ray`, results shaped as the agreed sketch. `Measure.GapToGround`
  is not exposed (the spec has no kind for it). A gap that never meets answers `{gap:null, note}`, a lone part's clearance
  `{nearest:null, note}`; a containment is `true`, `false` or `"not tested (open)"`. `crossing` is `count > 0`, exactly
  as `Overlap` gives it (the sunk-cube question is untouched; no description promises otherwise). Core's `ArgumentException`
  messages (which name the argument) come back as tool errors; the kind-specific ones (missing `b` or `axis`, `clearance`
  with `b`, `distance` with `axis`) are checked in the tool.
- **Registered** in `CarveServer.AddTools`, `HelpTool.Entries` (worked examples on the rover, run as written by a test),
  `RunScriptTool.Refused` and `EveryToolStage.NotModelChanging`. Tool count 62 to 64 in `ToolHarnessTests` (re-taken pin,
  only adds the two tools).
- **Deviation for the person:** the spec lists `verbosity?` on both tools, but the project's rule (ruling 3,
  `VerbosityToolTests.Readers`: a reader has no `verbosity`; its whole result is what was asked, and a test fails a read
  tool that has one) makes them readers, so neither takes `verbosity` and they are in `Readers`. "Result shapes at each
  verbosity" is therefore one shape each. Giving them `verbosity` would need the verbosity theory and journal test changed
  for read tools; not done.
- **Examples:** distance 0.02 prints as 0.01999998 (single precision, said in the description and guide). The gap example
  is `-z` (the wheel sits 0.02 outside the chassis in z), because along `+y` the wheel never meets the chassis (that is the
  `null` case). The ray example gives the Cab at 0.6, the Chassis top at 1.2 (with the Cab's underside at the same
  distance), then the Chassis underside at 1.6.
- **User docs:** a *Measuring* section in `guide/asking-the-mesh.md` (every kind's example) and two rows in `guide/tools.md`.
- **Tests:** `MeasureToolTests` (unit, 25 cases): help examples as written, every kind on the rover, the instance `Wheel_RR`
  through its source placed, a sunk Cab (crossing, negative gap, distance 0), open containment and a lone part, read-only
  (same model, no journal entry), `reach` and `ignore`, and every error. `JournalToolTests` gained a reader call for each.
- No engine need.
