---
description: >-
  bulge {faces|group, depth|rim_angle, profile, axis} bends or dishes a selection with its rim fixed, in one undo step, with its help entry, guide section and the CRT face and key top samples
---
# T-357 — The bulge tool

**Status:** In Progress

**Pri:** P1

**Milestone:** M-45

**Batch:** — (standalone)

**Depends on:** T-356

**Verify:** core-unit, server-unit, scenario-replay

## Goal

An agent can bend a convex CRT face or dish a key top in one call, by a depth or rim angle it states, with the rim
unmoved. That call, its help, its guide section and two committed samples are reachable from a plain launch of
`carve`.

## Scope

- **Tool** `bulge {faces | group, depth | rim_angle, profile?, axis?, mesh?, verbosity?}` in
  `src/Carve.Server/BulgeTool.cs`, on T-356's `Bulge.Apply`, registered beside `displace`.
  - `profile` is `dome` (the default) or `smooth`.
  - One of `faces` or `group` is required (`MeshToolSupport.FacesOrGroup`).
  - It answers as `displace` does: the usual edit fields, and `moved` as `{count, first}` at `summary` and the whole
    list at `full`.
  - It adds `patches`: each patch's `depth`, `rim_angle` (degrees), `axis` and `vertices`. At `summary`, past 10
    patches, it gives `{count, first}` (the M-41 and M-42 lesson: keep id lists short at summary).
  - Every refusal is a tool error naming the argument, and changes nothing. It is one undo step.
- **Description** at most 3,686 characters (`HelpToolTests`). It says:
  - the rim stays fixed;
  - everything moves along one axis (by default the patch's normal);
  - depth is exact at the deepest vertex;
  - dome is a spherical cap on a round outline, and smooth meets the rim flat;
  - `rim_angle` is read on the ideal surface and is refused with smooth;
  - each patch is bulged on its own;
  - tessellate first, with a coarse warning otherwise.
  - Its worked example, on a unit cube (one call to `tessellate` its top, then this one): `{"faces":[3],"depth":0.1}`
    or similar. `BulgeToolTests` runs it as written, as for every example.
  - The rest (the formulas, every error, the result fields) goes in a `public const string Reference`, served by
    `help {"tool":"bulge"}` (a `HelpTool.Entries` row). The description ends `More: help {...} gives ...`.
  - Measure the description and record its length under `### As built`.
- **Docs** (Working rules):
  - a `bulge` section after `displace`'s in
    [guide/meshes-colours-and-surfaces.md](../../guide/meshes-colours-and-surfaces.md), worked through the CRT face
    and the key top (define_group, tessellate, bulge);
  - a row after `displace`'s in [guide/tools.md](../../guide/tools.md), with its `help {...}` pointer
    (`QuickReferenceTests`);
  - `README.md` is unchanged.
- **Replay**: add `bulge` to `EveryToolStage.ModelChanging` and call it there on a tessellated mesh of its own
  (scenario-replay). That is also its script-statement coverage.
- **Pins this task will hit; update them, do not loosen them:**
  - the tool count in `ToolHarnessTests`;
  - `VerbosityToolTests` (a row);
  - `HelpToolTests` and `QuickReferenceTests`;
  - any tools/list digest.
  - If any other pin or byte baseline moves, ask before you re-take it.
- **Samples (content, in this task).** Build both through Core, step for step as the scenario will through the
  tools, in `tests/Carve.Core.Tests/BulgeSamplesTests.cs`. `CARVE_WRITE_BULGE_SAMPLES=1` rewrites them, as
  `ShapeSamplesTests` does. The test holds the committed files equal to what it builds, by content.
  - `samples/crt-face.carve`: a 0.30 × 0.225 × 0.02 m box centred on the origin, dark grey (0.18, 0.19, 0.20), with
    its +x side orange.
    - Its +z face is in group `glass`, with planar UVs projected along z.
    - Steps: `tessellate` `glass` at max_edge 0.01; `bulge` `glass` at depth 0.004, profile dome; `set_shading`
      smooth, with every edge between two of the box's original sides (the glass rim among them) marked hard by
      `mark_edges`, so the glass shades smooth and the slab's sides stay flat.
  - `samples/key-top.carve`: a 0.018 × 0.008 × 0.018 m box from y = 0 to 0.008, centred in x and z, light grey
    (0.70, 0.70, 0.72), with its −z side blue.
    - Its +y face is in group `top`, with planar UVs projected along y.
    - Steps: `tessellate` `top` at max_edge 0.001; `bulge` `top` at depth −0.0007, profile dome.
  - In the test, for each sample:
    - the deepest vertex's offset along the axis is the depth within 1e-6 m;
    - every vertex outside the group and every rim vertex is unmoved bit for bit;
    - the UVs and colours are as before the bulge;
    - `check` is silent;
    - after `CarveFile.Write` and read back, the same holds.
  - Add both to `CLAUDE.md`'s `samples/` row.

## Notes

- **Ruled by the person at planning (2026-12-18):**
  - a new tool named `bulge`;
  - its shape, profiles and rim angle as in T-356;
  - samples committed, with no fresh-agent acceptance round;
  - the content sizes and colours as sketched in M-45.
- **The tool's argument names and result fields are a public API.** Keep them as above. A change goes back to the
  person.
- **No word of the content in help text or examples** (CRT, key, glass, terminal): the M-35 and M-43 lesson, kept
  even without a round. The guide section may use the samples by name.
- **Shared files** with T-358 and T-359: none. They run after this task.
- This is concrete work on a settled Core: Sonnet. A Done-when test may not be replaced by a proxy without asking.
- **Write under `### As built`, for T-358 and T-359:**
  - the exact call sequence that builds each sample (face ids, edge ids for `mark_edges`), so the scenario can make
    the same calls and compare by content;
  - the description's length.
