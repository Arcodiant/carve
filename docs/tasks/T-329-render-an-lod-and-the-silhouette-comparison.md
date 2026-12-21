---
description: >-
  render draws an LOD, and with compare draws LOD0, the LOD and their silhouette difference side by side, with the share of pixels lost and gained in the caption
---
# T-329 — render an LOD and the silhouette comparison

**Status:** In Progress

**Pri:** P1

**Milestone:** M-12

**Batch:** — (standalone)

**Depends on:** T-327

**Verify:** server-unit, server-regression, scenario-parts, scenario-cube, scenario-replay, scenario-sky, scenario-rig, scenario-crate, scenario-uvs, scenario-shed, scenario-export, scenario-character, scenario-soft, scenario-materials, scenario-planks, scenario-weathered, scenario-weathered-sizes, scenario-layered, scenario-cuts, scenario-shapes, scenario-stairs, scenario-room, scenario-measure, scenario-morph, scenario-gatehouse, scenario-orcward, scenario-bakes, core-unit

## Goal

`render` draws any LOD of the model. With `compare` it measures whether the LOD still reads at the size it will be
seen at: LOD0, the LOD and a difference map side by side, with the silhouette difference counted in the caption.

## Scope

- **`render {lod: n}`** draws LOD n by T-327's rule, at rest. It cannot be combined with `level`, `pose`, `clip`,
  `targets` or `weights`, for the same reason `level` cannot. It works with `part`, `view`, `direction`, `size` and the
  looks. The caption names `lod n` before the counts, then `<t> triangles (budget <b>)`.
- **`render {lod: n, compare: true}`** (n ≥ 1) is the agreed triptych:

  ```
  +--------------+--------------+--------------+
  |   LOD0       |   LODn       |  difference  |
  |  (shaded)    |  (shaded)    | grey  both   |
  |              |              | red   LOD0   |
  |              |              |       only   |
  |              |              | cyan  LODn   |
  |              |              |       only   |
  +--------------+--------------+--------------+
  1536x512, view front, lod 1 against lod 0,
  silhouette 312 of 18,420 px differ (1.69%):
  280 lost, 32 gained; 608 triangles (budget 700)
  ```

  - Each panel is `size` square, from the same camera. The camera is framed on LOD0, so a dropped part does not
    reframe the LOD.
  - **The silhouettes come from a flat mask draw** of each LOD (covered or not), never from the shaded pixels, which
    the sky backdrop would confuse.
  - The difference panel is black where neither LOD covers, grey (128, 128, 128) where both do, red (230, 40, 40)
    where only LOD0 does (lost) and cyan (40, 200, 230) where only LODn does (gained).
  - The share is (lost + gained) / LOD0's covered pixels, at the panel size. The tool reports it and judges nothing.
  - Not with `views`/sheets, `labels`, `highlight`, or a look other than the default shaded one. Each of these is
    refused, naming the argument.
- **Docs**:
  - render's row in `guide/tools.md`;
  - the render paragraph in `guide/parts.md`'s *LODs and collision* section. T-328 writes that section, so add a
    paragraph and keep both sides on conflict;
  - render's description stays at 3,686 characters or less, with the new text in its `Reference` (T-207's rule;
    render is near the cap).
- **Tests**:
  - `server-unit`: argument refusals and the caption format;
  - `server-regression`: the device draws.
  - The mask and the counts are worked by hand on two boxes, one of them dropped at LOD1. The lost pixels must
    equal the dropped box's mask, and a gained case comes from a level that is wider than live.
  - A break must be caught: the panels swapped, and the mask taken from shaded pixels.

## Notes

- **Design-heavy in one place:** the mask draw is a new internal render path that other looks may reuse. Plan Opus,
  one agent for the code. The frames go to their own review agent, from the start (M-6, M-7, M-21).
- **Decided at planning** (the person, 2026-12-15):
  - a triptych;
  - the share is of LOD0's silhouette, split into lost and gained;
  - measured only, with no pass/fail threshold in the tool;
  - the size stands in for distance.
- The colours are the planner's, chosen to clash with no look drawn in the same frame. If a reviewer finds a clash,
  it goes back to the person.
- **Changing `RenderTool`/`RenderComposition` can move every scenario's frames.** Name in `**Verify:**` every suite
  whose frames a shared render change could touch (M-19), and say in `### As built` which suites you ran.
- Runs beside T-328 and T-330. It owns `RenderTool.cs` and the render files.

### As built

Built by one agent on Claude Opus 5.5, 2026-12-20; the frames were reviewed by a separate agent on Claude Sonnet.

- **`lod`** draws `Model.CombinedAtLod`, framed on what it draws, as `level` does. `Model.OffsetAtLod` is new, so labels and
  highlight take the ids of the mesh the LOD draws. An undefined LOD, or one that draws nothing (whole or under `part`), is refused.
- **`compare`** posts four frames of one version of the model: LOD 0 and the LOD, each shaded and in the new internal
  `Look.Mask` (flat white, unlit). `RenderSpec.FrameOnLive` gives all four LOD 0's camera. `Silhouettes.cs` makes the map, the
  counts and the caption; `SheetComposer` places the panels with no gutter, so the image is 3 x `size` wide.
- **The pump** puts a new mesh in once for every changed field (pose, targets, weights, part, level, LOD), before its fault,
  target and highlight checks. Before, a part or level deleted after it was drawn left every later plain render failing, and a
  highlight was checked against the mesh of the render before. Both would have met `lod` as soon as `delete_lod` was used.
- **Docs:** render's row in `guide/tools.md`, a paragraph in `guide/parts.md`'s *LODs and collision*, and `RenderTool.LodText` in
  render's `Reference`. `EditToolDefinitionTests`' list of render's arguments gained `lod` and `compare`.

**Settled by the implementer where the Scope is silent; the person may overturn any:**

- A pixel is covered when any of its four samples is, so an edge pixel counts whole.
- With `part`, the triangles read `96 of 608 triangles (budget 700)`: the budget is for the whole LOD, not the part.
- `bones` is allowed with `compare`: drawn on the two shaded panels, never in the masks. `layer` is refused, as a look.
- When LOD 0 covers no pixel the caption says there is no share.

**A limit:** what an LOD draws outside LOD 0's frame, or far enough in front of its bounds to be clipped, is not counted.

**Checked.** The two boxes' difference panel is held pixel by pixel to rectangles worked by hand: 11,500 of 43,500 px lost, and
16,000 gained from the wider level. Three breaks each failed the tests: the panels swapped, the mask taken from shaded pixels, the
LOD framed on itself. Every suite in `**Verify:**` ran before the rebase onto T-328, and passed. Its 911 PNGs are byte-identical to
the same files from jobs of other branches without this change; the 15 further PNGs in the `scenario-cuts` baseline are stages of a
branch this one does not hold, so they were not compared. The review found no defect in the frames.
