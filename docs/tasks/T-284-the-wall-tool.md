---
description: >-
  wall builds a wall with rectangular openings at the origin, wound outward, with UVs in metres, as a tool and a script statement
---
# T-284 — The wall tool

**Status:** Done

**Pri:** P1

**Milestone:** M-43

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit, server-unit, scenario-shapes, scenario-replay

## Goal

One call makes a wall with a window and a door in it: closed, wound outward, its UVs in metres and never mirrored.
It is a tool, so it is also a script statement.

## Scope

- **Core** `src/Carve.Core/Wall.cs`, beside `Primitives.cs`, engine-free: `Wall.Build(length, height, thickness,
  openings)`. The wall runs from x = 0 to `length` and from y = 0 to `height`, with z from -thickness/2 to
  +thickness/2. Each opening `{x, y, width, height}` is measured from the wall's left end and its floor, and cuts
  through the whole thickness.
  - An opening with y > 0 is a hole in the front and back faces (faces with holes, file version 4's). An opening at
    y = 0 (a door) is a notch in their outline, and the bottom face is split around it.
  - Each opening gets its reveals (4 faces, or 3 for a door). Every face is wound outward. The mesh is closed, and
    `check` is silent on it.
- **Refusals**, each naming the argument (`openings[1]: ...`): a size that is not > 0; an opening that leaves the
  wall or reaches its top; two openings that overlap or touch; more than 64 openings.
- **UVs in metres**, part-local:
  - front (+z) face: u = x, v = y;
  - back face: u = length - x, v = y, so it is not mirrored seen from behind;
  - top and bottom: u = x, v across the thickness;
  - ends and reveals: u along their horizontal edge, v = y.
  - Every face's UV area has the sign of its own winding (`UvArea`), so no UV is mirrored. Seams are marked at the
    wall's edges, as `primitive` marks its own.
- **Tool** `wall {name, length, height, thickness, openings?, verbosity?}` in `src/Carve.Server/WallTool.cs`,
  registered beside `primitive`. It answers as `primitive` does, and replaces a mesh or fills a part named `name` as
  `primitive` does. Its description stays under 3,686 characters, with a `help` entry (`HelpTool.Entries`) and a
  worked example run as written by a test.
- **Docs**: a section beside `primitive`'s in
  [guide/meshes-colours-and-surfaces.md](../../guide/meshes-colours-and-surfaces.md), and a row in
  [guide/tools.md](../../guide/tools.md).
- **Replay**: add `wall` to `EveryToolStage.ModelChanging` and call it there (scenario-replay).
- **Content**: `scenarios/Carve.Scenario.Shapes/WallStage.cs`, one line in `ShapesStages.cs`. The wall is
  4 x 2.5 x 0.3, with a window off-centre (x 0.6, y 1.0, 1.0 x 1.2) and a door at x 2.6 (0.9 x 2.1), so no view
  is symmetric.
  - Frames: shaded from the front, from the back left and from above; the wireframe; the checker look from the front
    and from the back left. The checker cells are the same size on the front, a reveal and the top, because the UVs
    are metres.
  - Every probe is worked from the geometry with the Cuts ray test (`CutsGeometry.cs`, which knows holes), as
    `PrimitivesStage.cs` does, with a check that a mirrored camera fails.
  - Breaks under `CARVE_SHAPES_BREAK`: `wall-uv-mirror` (the back face's u not flipped) and `wall-winding` (a reveal
    reversed). Each must fail.

## Notes

- Ruled by the person at M-36's planning (2026-12-02): UVs are part-local in metres, never mirrored, with a UV
  offset per instance coming in M-36. That makes this layout the base M-36's `uv_offset` and M-37's physical size
  scale.
- The wall has no `inward` argument: a wall is a solid. `inward` belongs to prism and sweep.
- Shared files with T-285 and T-286 (`ShapesStages.cs`, `EveryToolStage.cs`, the tool registration, `HelpTool.Entries`,
  `guide/tools.md`, the guide section): each task only adds, so a conflict is settled by keeping both sides.
- Measure scenario-shapes' run time after adding the stage. If it is past two thirds of the suite's timeout, ask the
  person before splitting the suite or raising the timeout.
- Defaults open to loosening: openings may not reach the top or touch each other, and z is centred on the thickness.
  A rule the spec does not settle goes back to the person.

### As built

Built by Claude Sonnet 5.5 (two agents, both on that model).

- `src/Carve.Core/Wall.cs` (`Wall.Problems`, `Wall.Build`, `WallOpening`) and `src/Carve.Server/WallTool.cs` (registered after `primitive`; description with a worked example that `WallToolTests` runs); `WallTests`, `WallToolTests`, rows in `VerbosityToolTests`, the tool count in `ToolHarnessTests` (55 to 56).
- Docs: `HelpTool.Entries` row, `guide/tools.md` row, the guide section; `wall` in `EveryToolStage`.
- Scenario: `WallStage.cs` (one line in `ShapesStages.cs`): counts, outward normals and metre UVs of all 14 faces worked from the description, `check` saying nothing (since T-298 the wall is marked tiling, so the front and back sharing the metre range is not warned of), shaded front/back-left/top, wireframe, checker front (front face) and back-left (back face) with each sampled cell's hue read against its UV. `TurnMirrorChecks.Shaded`/`Wireframe` gained an optional probes argument. Breaks `wall-winding` and `wall-uv-mirror` under `CARVE_SHAPES_BREAK` each fail the scenario (14 and 58 checks). scenario-shapes runs in about 22 s (script timeout 300 s). A subagent reviewed the six frames: no defects.
- Decisions (the filter's answer, Waystone, for the person to confirm): metre UVs as specified; "check silent" means no geometry, winding, flip or mirror warning, and `check` on the example gives one grouped UV-overlap warning (front and back share the metre range), so a wall's metre UVs cannot be baked as they stand (`bake` refuses overlap). v = -y. An opening touching either end is refused as "leaves the wall".
- Follow-up (T-298, pulled into M-43 and built there): whether `check` should treat UV overlap differently on metre (repeating) UVs.
- RV-136 round 1 (Sonnet 5.5): `wall` sets the mesh's `interior` false when it replaces a name (Waystone's filter's ruling of 2026-12-03, for the person to confirm or overturn; it replaces T-283's rule that only `define_mesh`, `prism` and `sweep` set the flag), so a wall over an interior mesh is not reported inside-out. `wall` refuses a length, height or thickness, an opening's width, height or sill, or a gap, under a millionth of the wall's longest side (it would otherwise throw in `Build`), and any `Build` throw is a refusal saying the input is degenerate. Tests: `WallTests` (near-degenerate refusals, seams on every edge incl. openings), `InteriorMeshToolTests`. The wall is marked tiling (T-298): `check` is silent and `bake` refuses until `unwrap`, as the guide and help now say for `prism` too.
