---
description: >-
  prism pushes a flat outline with holes out to a depth, wound outward or inward, with UVs in metres, as a tool and a script statement
---
# T-285 — The prism tool

**Status:** Done

**Pri:** P1

**Milestone:** M-43

**Batch:** — (standalone)

**Depends on:** T-283

**Verify:** core-unit, server-unit, scenario-shapes, scenario-replay

## Goal

One call pushes a flat outline, with holes, out to a depth: a beam, a slab, a door, a window pane, a frame. It winds
outward, or inward with an `interior` mesh where asked, and its UVs are in metres.

## Scope

- **Core** `src/Carve.Core/Prism.cs`: `Prism.Build(outline, holes, depth, inward)`.
  - The outline is points `[x, y]` in the z = 0 plane, in either winding, which the build normalises. It is pushed
    from z = 0 to z = `depth`.
  - The caps are single faces with holes (file version 4's). The sides are one quad per outline and hole edge.
  - Outward: every face is wound outward, the mesh is closed, and `check` is silent.
  - `inward: true`: every loop is reversed, and the mesh is marked `interior` (T-283), so `check` is silent on it too.
- **Refusals**, each naming its argument: fewer than 3 points; repeated or collinear-only points; a self-crossing
  outline or hole; a hole not strictly inside the outline; holes that overlap or touch; `depth` not > 0; more than
  1,024 points in all.
- **UVs in metres**, never mirrored:
  - caps: u = x, v = y on the z = depth cap; u = -x, v = y on the z = 0 cap, so each reads unmirrored from outside;
  - sides: u = distance along the loop, v = z.
  - With `inward`, the same layout as seen from inside. Every face's UV area has its winding's sign.
- **Tool** `prism {name, outline, holes?, depth, inward?, verbosity?}` in `src/Carve.Server/PrismTool.cs`,
  conventions as T-284's `wall`: description under 3,686, a `help` entry, a worked example run as written.
- **Docs**: a section in [guide/meshes-colours-and-surfaces.md](../../guide/meshes-colours-and-surfaces.md) beside
  `primitive` and `wall`, and a row in [guide/tools.md](../../guide/tools.md).
- **Replay**: `EveryToolStage` calls `prism` once outward and once with `inward`.
- **Content**: `scenarios/Carve.Scenario.Shapes/PrismStage.cs`, one line in `ShapesStages.cs`.
  - An L-shaped outline with two holes of different sizes (no symmetry), depth 0.4, shaded from the front, the back
    left and above, in the wireframe and in the checker look.
  - A 0.8 x 1.0 x 0.4 box made with `inward: true`, shaded from the front and from the back left. Its near faces are
    culled, so each view shows its inside walls. `check` answers no problems on it.
  - Every probe is worked from the geometry with the Cuts ray test. Breaks: `prism-cap-mirror` and
    `prism-inward-unflagged` (no `interior` flag, so `check` must report `inside-out`).

## Notes

- Ruled by the person (2026-12-02): inward where asked, with the mesh's `interior` flag; UVs in metres, part-local.
- M-36's room uses `prism` for beams, slabs, the door, the glass, the tiles and the inward niche box, and the window's
  mullions. Keep the argument names stable: M-36's tasks are written against them.
- Shared files with T-284 and T-286 are add-only, so a conflict is settled by keeping both sides.
- Defaults open to loosening: either winding of the outline is accepted, and the 1,024-point cap. Anything the spec
  does not settle goes back to the person.

### As built

Built by Claude Sonnet 5.5 (claude-sonnet-5-5), one agent.

- `src/Carve.Core/Prism.cs` (`Prism.Problems`, `Prism.Build(outline, holes, depth, inward)`), `src/Carve.Server/PrismTool.cs` (registered after `wall`; description with a worked example `PrismToolTests` runs; `help` entry with the vertex, face and UV layout), `PrismTests`, `PrismToolTests`, a row in `VerbosityToolTests`, the tool count in `ToolHarnessTests` (56 to 57; T-286 adds its own, so the sum on merge).
- Layout (public format, in the `help` entry): outline normalised counter-clockwise from +z, holes clockwise; vertices: each loop's points at z = 0 then z = depth; faces: z = depth cap, z = 0 cap, then one side per edge (outline, then each hole), wound a0, b0, b1, a1. `inward` reverses every loop and the tool sets the mesh's `interior` flag as given (a replace with `inward` false clears it).
- UVs: v = -y and v = -z (glTF v down, T-284's convention; the spec's "v = y" is read as that convention), z = depth cap (x, -y), z = 0 cap (-x, -y), sides (distance along the loop, -z); inward mirrors u (caps negate, a side's u is loop length minus the outward u). Every face's UV area has one sign. This is the cap UV layout T-286's sweep copies.
- Docs: `HelpTool.Entries` row, `guide/tools.md` row, a bullet in `guide/meshes-colours-and-surfaces.md`; `EveryToolStage` calls `prism` outward (L with a hole) and inward.
- Scenario `PrismStage.cs` (one line in `ShapesStages.cs`): counts, normals and every corner's metre UV (including hole corners) worked from the description; L shaded front/back-left/top, wireframe, checker (z = depth cap from the front, z = 0 cap from the back left, cell hues read against UV); inward box shaded front/back-left, `check` with no problems. Breaks `prism-cap-mirror` and `prism-inward-unflagged` each fail the scenario (checked locally; the second reports `inside-out`). A subagent reviewed the eight frames: no defects.
- Decisions to confirm: (1) "check is silent": `check` reports UV overlap on a prism (caps and sides share metre ranges), as T-284 ruled for the wall (T-298 is the follow-up); no problem and no winding/flip/mirror warning. (2) The wireframe is taken head-on (0, 0, 1), not from the front used elsewhere: with the usual front direction the shapes' wireframe rule (every edge of a facing face is drawn) demands the right-hand edge of each hole's floor, which the cap in front genuinely hides, so those stretches failed. The rule was not changed. (3) A touching loop is refused as crossing (collinear spikes included).
- Not checked: `export` or bake of a prism; the 1,024-point limit only as a refusal.
- RV-136 round 1 (Sonnet 5.5): `Prism.Problems` returns as soon as the points (outline plus holes) are over 1,024, before the quadratic scans (a 30,000-point outline took 3.2 s); a point within a millionth of the loop's size of an earlier one counts as repeated and a depth under a millionth of the outline's size is refused, naming the argument. A seams test was added (`PrismTests`).
