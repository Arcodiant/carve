---
description: >-
  scenario-shapes: a new scenario whose first stage shows the four primitives from several sides and in the wireframe and UV looks, every pixel worked from the geometry
---
# T-213 — The shapes scenario and the primitives stage

**Status:** Done

**Pri:** P1

**Milestone:** M-10

**Batch:** — (standalone)

**Depends on:** T-209

**Verify:** core-unit, server-unit, scenario-shapes

## Goal

The primitives, seen: a box, a cylinder, a cone and a sphere built through `primitive`, rendered from several sides and
in the wireframe, checker and UV-layout looks. Every frame is checked pixel by pixel against the geometry, in a new
scenario that later stages join.

## Scope

- **A new scenario project, `scenarios/Carve.Scenario.Shapes`**, in `Carve.slnx`, with suite `scenario-shapes`
  (`regression`, run by `scripts/run-scenario.ps1 shapes -NoBuild`) in `tests.json`.
  - Its stages go one class to a file, in the order of `ShapesStages.cs`. A later task adds its file and one line
    there, as `CutsStages.cs` does.
  - It links rather than copies: the Cuts scenario's ray test (`CutsGeometry.cs`, `CutsChecks.cs`), the shed's camera
    and checks, the Crate's `ColourRule.cs`, `CameraPixels.cs`, `CrateChecker.cs`, `CheckerColours.cs`,
    `CrateUvLayout.cs` and `UvLayoutPixels.cs`, and the Uvs scenario's `UvsChecker.cs`.
  - Add `scenario-shapes` to this file's `**Verify:**` line in the commit that creates it.
- **`PrimitivesStage.cs`**:
  - The four kinds in a row along +X, 1.5 m apart, each with its own `centre` and name: Box size `[1, 0.6, 0.8]`,
    Cylinder segments 12 rings 2, Cone segments 10, Sphere segments 16 rings 8. Each has **one face coloured** (with
    `set_colour`) at a known +X+Z place, so a mirrored or upside-down camera fails.
  - The frames are front, back-left three-quarter, top and the six-view sheet, the wireframe from the front with
    labels on the cylinder, the checker look zoomed on the cylinder and on the sphere, and the `uvs` layout look of
    the cylinder and the box.
  - Each frame has a positive pixel check and guard points worked from the framing's bounds. The shaded pixels are
    worked by the ray test and `ColourRule`, and the checker and layout pixels by the linked rules.
  - The stage also checks `get_mesh` counts and the id order T-209 wrote down, `check` clean, and the islands per kind
    (6, 3, 2, 1).
- **Breaks on the scenario side only** (no switch in product code): `CARVE_SHAPES_BREAK` with `mirror` (the expected
  camera flipped), `segments` (the cone predicted at 9), `uv` (the cylinder's islands predicted turned) and `colour`
  (the coloured face moved one k). Each must fail at its own check. Report the table of breaks and the check that
  caught each.
- **Work the numbers first**, in a Core test (`tests/Carve.Core.Tests/ShapesGeometry.cs`, linking the scenario's plan
  file as `GatehouseGeometry` does): counts, every probe point and every guard. Bring any miss back to the person in
  one question before writing the frame checks.
- `CLAUDE.md` layout table: a `scenarios/Carve.Scenario.Shapes` row (its stages, linked files and suite).
- Size the stage against run-scenario's 300 s guard. If it nears that, split the suite.
- `README.md`: the new scenario and its suite in the run conditions, if the README lists suites; otherwise say in
  `### As built` that nothing needed changing.

## Notes

- **The project's owner:** this task creates the project, `ShapesStages.cs` and the suite. T-214 and T-215 each add a
  stage file and one line. A clash that only adds is settled by keeping both sides.
- Look work fills context fastest. Plan two agents, the second reading the frames (it opens every frame itself), as a
  separate review from the start.
- Name the shared check rules you use (`ColourRule`, `SeenNarrow`, anti-aliasing at edges) in `### As built`. T-214 and
  T-215 use the same ones and invent none. `ColourRule` reads dark albedo too dark (B-8), so pick mid-tone colours.
- Keep evidence at an absolute path outside the worktree's `artifacts/`. Fetch a queued run's frames by job id.
- Thresholds and margins are the person's: bring measured figures with a recommendation; do not set them.

### As built

*Model: Sonnet (claude-sonnet-5-5). Questions 1 and 2 below are answered by Waystone's filter, not the person; the person confirms or overturns them.*

- **Project:** `scenarios/Carve.Scenario.Shapes`, in `Carve.slnx`, suite `scenario-shapes` in `tests.json` (`ShapesPlan.cs` is also an input of core-unit), a row in `CLAUDE.md`'s layout table, `scenario-shapes` on the `Verify:` line. README lists no suites: nothing changed there. The run takes about 17 s, far under run-scenario's 300 s guard, so no split.
- **Stage-file layout (for T-214 and T-215):** `ShapesScenario.cs` runs `ShapesStages.All` in order; `ShapesStages.cs` holds `IShapesStage` and the list. Add one file (`<Name>Stage.cs`, a class implementing `IShapesStage`) and one line in `ShapesStages.All`. `ShapesPlan.cs` is the pure plan (kinds, cameras, probes, ids, islands, the `CARVE_SHAPES_BREAK` hooks, no I/O, linked into the Core test `ShapesGeometry`); `ShapesChecks.cs` holds the probe checks `Tile` and `Coloured`; `PrimitivesStage.cs` is the first stage. A failed check is noted and the run fails at its end, as in Cuts, except that a linked checker (`UvsChecker`, `CrateChecker`) fails hard at once and hides notes made before it.
- **Shared rules used (invent none):** the Cuts ray test (`Solid.Seen`, `SeenNarrow`, `CutsChecks.Look`: probes more than 4 px from a line are skipped, floor of 40 sure probes), `ColourRule` through `Checks.Colour` (mid-tone colours, B-8), Shed's `Line` (closest pixel of a stretch within 10/255 of `Edge`), the Crate's `CrateChecker`, `CrateUvLayout`, `UvLayoutPixels`, and `UvsChecker.Sweep` and `Need`.
- **Breaks (scenario side, `CARVE_SHAPES_BREAK`):**

  | break | caught by |
  |---|---|
  | `mirror` | `primitives-front` shaded probes (44 notes by the next frame, face shades wrong) and its "no coloured face faces the eye" note; the linked checker then fails hard at `primitives-checker-cylinder` (column 7's hue) |
  | `segments` | the four count checks (`primitive Cone` vertices and faces, `Cone` vertices and faces in `get_mesh`) |
  | `uv` | `primitives-uvs-cylinder`, texel at (-0.745, -0.423) wrong (linked layout checker, hard fail) |
  | `colour` | `primitives-front` "no coloured face faces the eye", `primitives-top` face 41 and `primitives-sheet` tile 2 face 105 colour checks (19 notes) |

- **Filter's answer 1, wireframe lines:** plain anti-aliasing, not a fault. A line is about two pixels wide and its peak is 237 (`Edge`) only when its centre lands on a pixel centre; measured peaks are 182 to 237 (cross-sections 141/237/177, 210/137, 182/182). A line that keeps one sub-pixel offset along its length never has a whole pixel: the axis-aligned box edges peaked at 210 or 212 (and the near-vertical edge 5-6 at 212), 25 to 27 below `Edge`, 14 stretch failures. The slanted edges of the cylinder, cone and sphere pass Shed's `Line` rule unchanged. So the stage applies that shared rule to facing edges at least 24 px long, clear of the cylinder's labels, and not within 5 px of axis-aligned on screen. **Not checked:** the lines' own pixels on the box's axis-aligned edges and the cylinder's verticals; no shared rule fits them. Measured figures for the person: peak 182 at worst (line centred on a pixel boundary), 210 to 212 here; a margin of 55 under `Edge` would cover every case, but I set none, and recommend leaving them unchecked unless the person wants one.
- **Filter's answer 2, sheet tiles:** 512 px, probe floor kept at 40. At 256 px the ray test was sure of only 28 face probes in the front tile.
- **Checker columns against `UvsChecker.Need` (asks 2):** cylinder 4 of 12 columns sampled (352 samples), sphere 3 (419 samples).
- **Frame review (a subagent opened all 9):** each frame shows what was meant, with no clipping and the coloured faces at +X+Z in front, the sheet's +Z tile and the +Y tile. Observations only, none a defect of this member: `primitives-back-left` and `-Y` show no coloured face (they face away; the front frame carries the orientation proof); the +X and -X sheet tiles overlap shapes in depth; shapes are small in the front, back-left and top frames; wireframe face labels crowd; the sheet label prints `0.30000001192092896`; checker frames are tight at the poles. A coloured-face-must-be-seen note was added for the front frame because a mirrored camera otherwise predicted no coloured face and checked none.
- **No frame goes to the person:** no choice passes the three tests; new goldens approved on the review alone.

- 2026-11-29: this task's wireframe line rule (Shed's `Line` per fifth with the axis/45 degree skips) was replaced in `scenario-shapes` by the presence rule `ShapesChecks.Present` (brightest pixel nearer the line colour than Fill) in T-215, by the person's decision; the skips are gone. An own-colour test (a pixel nearest its own colour among Fill, Edge and Orange, `ShapesChecks.Holds`) was added the same day (T-215's As built).
