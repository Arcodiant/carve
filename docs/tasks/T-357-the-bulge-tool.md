---
description: >-
  bulge {faces|group, depth|rim_angle, profile, axis} bends or dishes a selection with its rim fixed, in one undo step, with its help entry, guide section and the CRT face and key top samples
---
# T-357 — The bulge tool

**Status:** Done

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

### As built

Built by Sonnet 5.5 (2026-12-20). Files: `src/Carve.Server/BulgeTool.cs` (tool, `Text`, `Reference`, `Example`), registered
beside `displace` in `CarveServer.cs`; a `("bulge", ...)` row in `HelpTool.Entries`; `scenarios/Carve.Scenario.Replay/EveryToolStage.cs`
(`bulge` in `ModelChanging`, called on its own `domed` cube: `define_group top [3]`, `tessellate 0.25 faces [3]`, `bulge {group top, depth 0.1}`);
`tests/Carve.Server.Tests/BulgeToolTests.cs` (19 cases) and `tests/Carve.Core.Tests/BulgeSamplesTests.cs` (4 cases);
`samples/crt-face.carve`, `samples/key-top.carve`. Core untouched.

**The tool.** `bulge {faces | group, depth | rim_angle, profile?, axis?, mesh?, verbosity?}`; `Bulge.Apply` is called as T-356 built it.
`depth` and `rim_angle` are read as doubles (a float read would make 0.004 land 2e-10 off). Result: the usual edit fields (mesh report,
`warnings` = the mesh's own lines then the bulge's, `created` with count 0, `deleted`), `moved` as `{count, first}` or the whole list at
`full`, and `patches: [{depth, rim_angle, axis:[x,y,z], vertices}]` (depth 6 places, angle 4), as `{count, first}` past 10 patches at
summary. Refusals are `Failed(...)` with the Core's `element: message`; the tool's own: `faces: give faces or group`,
`group: give group or faces, not both`, `depth`/`rim_angle: expected a number`, `profile: "x" is not dome or smooth`, and the shared
argument checks. Description 2,523 characters (cap 3,686). Its example is `{"group":"top","depth":0.1}` after `define_group top [3]` and
`tessellate max_edge 0.25 faces [3]`, not `faces:[3]` as the spec sketched: after tessellating, face 3 is one triangle with no vertex
off its rim, so the patch is the group (a group follows a face's pieces).

**Docs changed.** `guide/meshes-colours-and-surfaces.md`: a `bulge` entry after `displace`'s (that page is a bullet list, not
sections), worked through the CRT face and the key top; `guide/tools.md`: a row; `guide/README.md`: the page's line names `bulge`;
`guide/dense-meshes.md`: `bulge` in the verbosity lists (`moved` at full); `CLAUDE.md`: the `samples/` row. `README.md` unchanged.
Pins moved: tool count 60 to 61 (`ToolHarnessTests`; after the rebase onto main, 68 to 69), `bulge` in `PartToolsListTests`' part-space list (its description carries
`PartSpaceText`), a `VerbosityToolTests` row. No loosened check, no baseline re-taken.

**The samples, step by step** (what `BulgeSamplesTests` builds through the Core; the scenario makes the same calls through the tools).
Box ids (`primitive` box / `Primitives.Box`): face 0 = -z, 1 = +z, 2 = -y, 3 = +y, 4 = -x, 5 = +x.

- crt-face: the box is Core's `Primitives.Box` (0.30 x 0.225 x 0.02 at the origin; 8 vertices, 6 faces), not the `primitive` tool: a call sequence makes it with `define_mesh` on those 8 vertices and 6 faces, since `primitive`'s box tessellates to 1,296 vertices against 1,414 for `Primitives.Box`, and writes seams the sample lacks; `set_colour` all faces `#2e3033` (0.18,0.19,0.20), then face 5 `#ff8c1a`;
  `define_group glass [1]`; `project_uvs {method planar, view +z, faces [1], into [0,0,0.5,1]}` then `project_uvs {method box,
  faces [0,2,3,4,5], into [0.5,0,1,1]}`; `tessellate {group glass, max_edge 0.01}`; `bulge {group glass, depth 0.004, profile dome}`;
  `set_shading smooth`; `mark_edges {hard true}` on every edge whose two faces are different original sides (a glass piece, id 6
  or over, counts as face 1): 116 edges, taken from the mesh's topology after the bulge (the 4 z-edges, the 4 -z rim edges and
  every piece of the 4 glass rim edges).
- key-top: the box is Core's `Primitives.Box` (0.018 x 0.008 x 0.018 centred at [0,0.004,0]), by `define_mesh` the same way, not `primitive`; `set_colour` all `#b3b3b8` (0.70,0.70,0.72), then face 0 (-z) `#2a5fd6`;
  `define_group top [3]`; `project_uvs {method planar, view +y, faces [3], into [0,0,0.5,1]}` then `project_uvs {method box,
  faces [0,1,2,4,5], into [0.5,0,1,1]}`; `tessellate {group top, max_edge 0.001}`; `bulge {group top, depth -0.0007, profile dome}`.
  No shading change.
- **Spec choice (UVs).** The spec says planar UVs on the glass face only. A box's own unwrap fills the unit square, so planar glass UVs
  overlap it and `check` warns (overlap), and UVs on one face only warn (no UVs on the others). So the other five faces are box-projected
  into the right half, the glass planar into the left half; `check` is then silent. Colours: the spec gave RGB; they are written as
  hex, and the orange `#ff8c1a` and blue `#2a5fd6` are my pick.
- Checked in the test, on both samples built and read back from the files: deepest offset along the axis = depth within 1e-6;
  every vertex outside the group and every rim vertex bit for bit; UVs and colours per face equal to before the bulge; `MeshHealth` ok
  and no warnings; file text equal to what is built.

**Not checked.** No render or capture of either sample (the scenario is T-358 and T-359). Full-suite scenario-replay was run by `verify`
only as far as its listed suites go.

**RV-180, round 1 (Opus 5.5, 2026-12-21).** The description says every patch gets the same depth (each its own only with
`rim_angle`), that `depth` is along a given axis as given (`[0,-1,0]` with 0.004 moves as `[0,1,0]` with -0.004), and that
`rim_angle` is refused on an outline with an inward corner or a hole; 2,801 characters (cap 3,686). The Reference adds how
the axis reads, the convex-outline rule and its 1 degree threshold, says the angle holds across tessellations on a convex
outline only, and lists the errors it left out (`faces` empty, `rim_angle` with no rim edge to leave by) and the new one.
`patches` reports depth and rim_angle to 6 significant digits and the axis components to 6 decimals (were 6 and 4 decimal places). Tests: the empty
`faces` refusal, an axis against the top, the depth's digits, and help naming every error. `guide/meshes-colours-and-surfaces.md`
says the same of the axis, the depth and `rim_angle`'s refusal.

