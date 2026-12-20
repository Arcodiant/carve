---
description: >-
  bevel takes segments and works at any vertex, with samples/crate-bevelled.carve, samples/rover-finished.carve and the smoothing-by-angle recipe in the guide
---
# T-315 — bevel takes segments, and the bevelled crate and finished rover

**Status:** In Progress

**Pri:** P1

**Milestone:** M-14

**Batch:** — (standalone)

**Depends on:** T-312, T-314

**Verify:** core-unit, server-unit, scenario-replay

## Goal

An agent rounds edges with `bevel segments` at any vertex, and the milestone's content exists as two committed samples: M-1's crate and M-9's rover, finished.

## Scope

- **Server, `src/Carve.Server/BevelTool.cs`** (M-39's, T-256): add `segments` (integer 1 to 8, default 1). It passes through to `MeshBevel.Bevel` (T-312). The answer adds each edge's strip faces in order and the corner patch or ring faces (T-312's `### As built`).
- **Description**, re-measured at 3,686 characters or less (`HelpToolTests`):
  - the vertex rule changes from "a vertex with 3 edges only" to any vertex (T-311);
  - `segments` and what more than one makes;
  - the rim rule as ruled: the rims inherit the edge's hard or soft mark at every segment count, so mark an edge hard before rounding it on a smooth mesh to keep its neighbours flat (the person's ruling, 2026-12-15, in those terms and no more).

  The worked example stays M-39's block, with `segments` 3 added (keep `bevelled-block.carve` at segments 1 as it is). The corner cases at segments > 1 (the patch, the n-gon rings) go in `BevelTool.Reference`.
- **Smoothing by angle, as a recipe only** (the person, 2026-12-15: no new argument): `select {"kind":"edges","where":"angle > 30"}`, then `mark_edges` hard with that list. Run it as written in a test. It goes in:
  - the shading section of the guide (the page `set_shading` and `mark_edges` are on);
  - `BevelTool.Reference`;
  - `set_shading`'s `Reference`, only if one exists (do not add to its description).
- **Sample, `samples/crate-bevelled.carve`** (the agreed sketch, 2026-12-15): the crate as `CrateBuild` makes it (72 vertices, 70 faces: its twelve calls, made again on `ToolHarness`), then:
  - the 12 outer box edges marked hard and bevelled at width 0.02, segments 2 (corners: 6 edges, 3 bevelled);
  - the 6 panel-mouth loops (where each rim meets its recess wall) marked hard and bevelled at width 0.01, segments 1 (4-edge vertices, the bevel passing through);
  - `set_shading smooth`.

  Edges found by `select`, not by hand-typed ids, so the calls read as an agent's would.
- **Sample, `samples/rover-finished.carve`** (the agreed sketch): `samples/rover.carve` opened (left unchanged on disk), then:
  - `Chassis`'s 12 edges at width 0.04, segments 3;
  - `Cab`'s outer edges at 0.03, segments 2;
  - `Wheel_FL`'s two tread rims at 0.03, segments 3 (the instances follow);
  - a part `Mudguard_FL` under `Axle_F`, at translation [0, 0, 0.72], not `moves`, its geometry `samples/mudguard.carve`'s (T-314), its lip (the edges where its rims meet the two shells) bevelled at 0.008, segments 2;
  - instances `Mudguard_FR` (under `Axle_F`, [0, 0, -0.72], turned half a turn about +Y as `Wheel_FR` is), `Mudguard_RL` and `Mudguard_RR` under `Axle_R` likewise;
  - each bevelled edge marked hard first, and every mesh `set_shading smooth`;
  - each kept level left as `rover.carve` has it (the finished geometry is the live one; whether to keep it as a level is not ruled, so ask before adding one).

  Each mudguard's world bounds clear its wheel and the chassis (z 0.61 to 0.90 and -0.90 to -0.61; check this in the test).
- Both samples are written by `CarveFile.Write` from the calls made in `tests/Carve.Server.Tests/FinishSamplesTests.cs` (`unit`, `ToolHarness`) and kept equal by content to them. Each has `check` with no problem. Its warnings are listed in the test and must be only what the source file already gave. A chamfer left unmapped on a mapped source is mapped with `project_uvs box` on that mesh, said in the test. Add their lines to CLAUDE.md's `samples/` row.
- **D-5** (`docs/design/D-5-bevel-and-the-modifier-question.md`): record M-14's rulings under *Decision*, each with its certainty and strictness ([design-firmness](../design/)): segments with no profile; any vertex; inherit always; solidify by thickness and offset with *copy + hard lip*; array not built (instances and scripts cover it); smoothing by angle a recipe. Move the answered *Open questions* out. Leave T-258's destructive decision as it landed.
- **User docs**: `bevel`'s row in `guide/tools.md` if its `help` pointer or summary changes, and the edit-tools guide page's bevel section (segments, any vertex, the recipe).
- **Replay**: `EveryToolStage`'s `bevel` call gains `segments: 2`.
- **Tests, `tests/Carve.Server.Tests/BevelToolTests.cs`**: the new worked example as written, `segments` refused outside 1 to 8 through the tool, the recipe as written, and the description's length.

## Notes

- **Bound by:** the rulings of 2026-12-15 and the agreed sketch, which is in M-14's file. A new number (a width, a segment count) not in the sketch goes back to the person.
- Files owned: `BevelTool.cs`, `BevelToolTests.cs`, `FinishSamplesTests.cs`, the two samples, D-5, the bevel sections of `guide/`, and additions to CLAUDE.md and `EveryToolStage.cs`. A conflict that only adds keeps both sides.
- The samples are the content; T-317 draws them. **Write down for T-316 and T-317**: the edge lists as ids for each mesh, each mesh's counts after each step, and the mudguards' world bounds.
- If a pinned tools/list digest trips, name it and ask before re-taking it.
- Not design-heavy, but long. If the samples push past about 60 tool calls, hand off after the tool and description, with the samples to a continuation.
- Run `finish` from outside the worktree.

### As built

Run on Sonnet 5.5 (`claude-sonnet-5-5`), one agent.

**Tool.** `BevelTool` takes `segments` (integer 1 to 8, default 1; a non-integer is the tool's refusal, out of range the Core's). The answer's `chamfers` is `[{edge, faces}]` (each edge's strip faces in order, rim to rim) and `corners` `[{vertex, faces}]`. The T-311 fault is fixed in the Core, not guessed in the tool: `EditResult.CornerVertices` (new, set only by `MeshBevel`) names the vertex of each corner face after the strips, so a corner made where fewer than 3 listed edges meet (a pyramid apex with 2 edges) names its own vertex; test `A_corner_made_where_fewer_than_3_listed_edges_meet_is_named_by_its_own_vertex`. The description drops the 3-edge rule, says any vertex, `segments`, the inherit rule (the person's, 2026-12-15) and carries a second worked example (`Example3`, segments 3); it fits in 3,686 characters. `BevelTool.Reference` has the corner cases, the answer's ids, the angle recipe, the M-39 crease limit and the refusals. `bevelled-block.carve` is unchanged (segments 1). `EveryToolStage`'s `bevel` has `segments: 2`.

**Tests.** `BevelToolTests` (+ segments 3 example, 4 refusals, the corner vertex, the recipe run as written: `select edges where angle > 30` then `mark_edges` hard); `FinishSamplesTests` (both samples made through `ToolHarness`, saved and compared byte for byte, `CARVE_WRITE_FINISH=1` rewrites; `check` ok with no warnings; the mudguard's geometry equals `mudguard.carve`'s within 1e-4). Not shown failing by mutation.

**User docs.** `guide/cutting.md` (bevel bullet: segments, any vertex, inherit), `guide/tools.md` (bevel row), `guide/meshes-colours-and-surfaces.md` (the angle recipe, and that a hard edge creases only where two meet), CLAUDE.md `samples/` row, D-5 (M-14's rulings under Decision, answered open questions removed).

**For T-316 and T-317** (ids are those at the time of each call; `select` gives them, no hand-typed ids):

- `crate-bevelled.carve`, mesh `mesh`: built crate 72 vertices, 70 faces. Step 1: `b < 8` (12 edges, the box edges between vertices 0..7) hard, bevel 0.02 segments 2: corners at vertices 0..7 (4 faces each: faces 94..125). Step 2: `a >= 8 and b < 32 and angle > 30` (24 edges, the six mouth loops 8..31) hard, bevel 0.01 segments 1. Smooth. Final check: 136 vertices, 150 faces, closed, 1 shell, no problems, no warnings, bounds -0.02..1.02 x 0..0.8 x 0..1.
- `rover-finished.carve`: `Chassis` `all` (12 edges) 0.04 x3: 96 v, 98 f. `Cab` `b < 8 and angle > 30` (12 edges) 0.03 x2: 60 v, 66 f. `Wheel_FL` `b < 32 and angle > 30` (32 edges: rim rings 0..15 and 16..31) 0.03 x3: 160 v, 146 f. `Mudguard_FL`: strip (mudguard.carve's vertices 18..35, faces 0..7) `solidify` 0.03 offset 1, olive `#4B5320`, lip `(b < 18 or a >= 18) and angle > 30` (36 edges) 0.008 x2: 108 v, 106 f; part under `Axle_F` at [0,0,0.72]; instances `Mudguard_FR` ([0,0,-0.72], [0,1,0,0]) under `Axle_F`, `Mudguard_RL` ([0,0,0.72]) and `Mudguard_RR` ([0,0,-0.72], [0,1,0,0]) under `Axle_R`. World bounds: FL x 0.231..1.169, y 0.522..0.890, z 0.61..0.90; FR z -0.90..-0.61; RL and RR the same with x -1.169..-0.231. Wheels' z 0.62..0.87; chassis z +-0.6. All six meshes smooth. Levels left as in `rover.carve`; none added.

**Departures to confirm.** (1) `Mast` and `Lamp`, not bevelled, take the angle recipe (hard on `angle > 30`) before `set_shading smooth`, so their corners do not melt; the sketch said every mesh smooth and marked only bevelled edges. (2) The lip leaves out the 4 edges where two rims meet at the strip's corners (a 40-edge `angle > 30` would include them). (3) The crate has no UVs, so no `project_uvs` was needed and `check` has no warnings on either sample.

Not checked: no frames (T-316 and T-317); the published carve MCP; the mutation checks.
