---
description: >-
  One unwrap-style pack of several meshes' islands into a shared UV tile, keeping seams, parts and deliberate sharing
---
# M-44 — UV islands packed across meshes

**Status:** Active

**Depends on:** M-6, M-9

**One-liner:** *One unwrap-style pack of several meshes' islands into a shared UV tile, keeping seams, parts and deliberate sharing*

## What this milestone delivers

[M-6](M-6-uvs.md)'s `unwrap` packs one mesh's islands. Parts that share one baked texture (a monitor housing, a
keyboard deck and a cassette door) need their islands packed together, while each stays its own mesh and can still be
edited on its own.

- Pack the existing islands of the selected meshes into one UV tile, at a chosen resolution and pixel gutter, with
  consistent texel density.
- Seams are kept as marked. A caller can name islands or instances that are meant to share UVs, and they stay
  shared.
- The result reports occupancy, accidental overlaps and any islands that do not fit. On a failure the previous UVs
  are left as they were.

Content: three parts packed into one tile, which keep their own meshes and show the same checker scale in `render`
and in the exported `.glb`.

## Why

From the VT-82 terminal build's feature request, filed as
[carve#2](https://github.com/Arcodiant/carve/issues/2) (2026-12-18). Without this, parts that share a texture are
packed by hand with `project_uvs` `into` rectangles.

## Open at planning

- How a caller names islands or instances that share UVs on purpose.
- Whether the pack keeps each mesh's existing island scale or evens out texel density across meshes, and which is
  the default.
- How this interacts with part instances (M-9) and `uv_offset` (M-36).

**Decided at planning (2026-12-18).** Each decision was put to the person with a recommendation, and the person chose
every recommended option:

- **A new tool, `pack_uvs`**, not a mode of `unwrap`. It moves existing islands and never re-flattens:
  `pack_uvs {meshes, size, gutter, into, density, rotate, share}`.
- **Naming a share.** `share` is a list of groups, each a list of `{mesh, face}`, one face per island. A group is moved,
  scaled and turned as one block, so its stack is kept and never reported as an overlap. Instances share by
  construction: a mesh is packed once.
- **Density.** `even` is the default: each island is scaled to its real 3D size, so there is one texels-per-metre
  across all meshes. `keep` keeps each island's current relative scale. A number fixes the density in texels per
  metre; islands that do not fit are then reported, and nothing changes.
- **`uv_offset` (M-36).** A part with a fractional offset on a packed mesh is refused by name. A whole-unit offset is
  allowed. `check` does not warn of a fractional offset set later.
- **Input.** A face with no UVs is refused by name ("unwrap or project_uvs first"). A tiling mesh (wall, prism, sweep)
  is accepted, and its tiling mark is cleared.
- **Islands** are UV-connected: faces joined across an edge whose two ends have the same UVs in both faces. Quarter
  turns are allowed by default, and `rotate: false` keeps every orientation. An island is never mirrored.
- **Defaults**: size 1024 texels, gutter 4 px, a skyline bottom-left packer, island rects snapped to whole texels, and
  `into` [0, 0, 1, 1].
- **Seeing the tile.** `render` mode `uvs` takes `meshes: [...]`. Each mesh is drawn in its own tint, with a legend,
  and overlaps between meshes are hatched. It is documented in the schema text and `help`, because `render`'s
  description had 77 characters left (3,609 of 3,686, measured at planning).
- **Intended overlap inside one mesh.** `check` warns of it as today. Shares are call arguments, not stored, so there
  is no new Carve file version.
- **The checker in the `.glb`** comes from a committed `samples/textures/checker.png`, equal to the checker look's
  texture, bound in a material. `render` and `render_glb` are compared under D-6's rule.
- **The door's density.** The 0.16 m door is under one checker cell (planning probe: about 1.21 m² of surface, a cell
  about 0.17 m), so cell size is measured in pixels on the housing and the deck, and the door's density by numbers.
- **The frames live in a new scenario, `scenario-pack`.**
- **An acceptance round** closes the milestone: a fresh agent on Sonnet 5.5, with a planted accidental overlap.

Agreed sketch (the content):

```
FRONT (+z toward you)              SIDE (from +x)
     +-----------------+                +--------+
     |                 |                |housing |
     |    housing      |                |        |
     |  0.40 x 0.35    |                |        |
     |          [door_b]  y.14          |        |+
     |          [door_a]  y.08     +----+--------+-+
  +--+-----------------+--+        |   deck        |
  |        deck  0.50     |        +---------------+
  +-----------------------+        z -0.30      +0.20
deck x+-0.25 y0..0.05 z-0.10..0.20
housing x+-0.20 y0.05..0.40 z-0.30..0.05
door 0.16x0.04x0.02 at x0.02..0.18; door_b = instance_of door_a (shares its UVs)
share: the deck's two end faces stacked
```

The frames, at 512:

1. Before: checker look, three-quarter front.
2. Before: uvs look with `meshes` all three, the overlaps hatched.
3. After: checker look, three-quarter front.
4. After: checker look, back left.
5. After: uvs look of the tile with its legend, also at 256 and 1024.
6. The doors, close.
7. `render`, shaded with the checker material, from the front.
8. `render_glb`, the same view, compared with frame 7 under D-6's rule.
9. `render_glb`, back left.
10. After the refused not-fitted call: byte-equal to frame 3.
11. After `undo`: byte-equal to frame 1.

Order:

| Wave | Tasks | Why |
|---|---|---|
| 1 | T-349 (Core pack), T-350 (checker PNG), T-351 (multi-mesh uvs look) | Side by side, in separate files. `guide/uvs.md` is only added to. |
| 2 | T-352 (`pack_uvs` tool) | Needs T-349's API and refusal texts. |
| 3 | T-353 (scenario-pack build), T-355 (acceptance round) | T-353 needs T-350 and T-352. T-355 needs T-351 and T-352. `tests.json` and `Carve.slnx` are only added to. |
| 4 | T-354 (scenario-pack frames) | Needs T-353's stages and T-351's look. |

No sound, motion or feel is added, so no listening or real-time pass is planned. The new frames land on the person's
approval of T-354's frame set. No engine need was found. `KHR_texture_transform` is already engine need 9, and a
fractional `uv_offset` is refused rather than exported.

## Required tasks

- [ ] [T-349](../tasks/T-349-uv-islands-packed-across-meshes-in-the-core.md) — Carve.Core packs the existing UV islands of several meshes into one tile at a size and pixel gutter, evening texel density, keeping share groups stacked, reporting occupancy, input overlaps and islands that do not fit
- [ ] [T-350](../tasks/T-350-a-checker-png-equal-to-the-checker-look.md) — samples/textures/checker.png is the checker look's own texture (256 px, 8 cells), made by the sample-texture tool and held equal to it by a test, so a material can show the checker in an exported .glb
- [ ] [T-351](../tasks/T-351-the-uvs-look-draws-several-meshes-in-one-tile.md) — render mode 'uvs' takes meshes: [...] and draws every listed mesh's islands in one tile, each mesh in its own tint with a legend, overlaps between meshes hatched
- [ ] [T-352](../tasks/T-352-the-pack-uvs-tool.md) — pack_uvs packs the islands of several meshes into one shared UV tile (size, gutter, density, share, rotate) in one undo step, refusing unmapped faces and fractional uv_offsets and changing nothing on a failure
- [ ] [T-353](../tasks/T-353-scenario-pack-the-terminal-packed-through-the-tools.md) — scenario-pack builds the terminal (housing, deck, two instanced cassette doors) through the tools, packs it into one tile with pack_uvs, checks density, shares, instances, refusals and undo by numbers, and saves and exports it
- [ ] [T-354](../tasks/T-354-scenario-pack-frames.md) — scenario-pack's eleven frames of the terminal before and after the pack, in the checker and uvs looks and through render_glb, each probe worked from the geometry, with breaks that fail them
- [ ] [T-355](../tasks/T-355-uv-packing-acceptance-run.md) — A fresh agent gives three separately unwrapped meshes one shared UV tile at even density with pack_uvs, keeping a named share and finding a planted accidental overlap

## Notes

### Refactor pass

Edited: `TextureSet.cs`'s checker divided by the barrel's `StaveWidth` (32), so a change to the barrel would have moved
`checker.png`; it now has its own `CheckerCell` (`Size / 8`, equal to `CheckerTexture.CellPixels`), no pixel changed (ffb6a74b).
`pack_uvs` parsed `into` with a copy of `unwrap`'s private reader, the same errors in the same order; the reader moved to
`MeshToolSupport.Into` beside `IntoNumber` and both tools call it (9a00c0e8). Left: `PackUvsTool.Whole` against `BakeTool.Whole`
(bake also takes `4.0`, so sharing it would change pack_uvs' refusals); `UvPackIslands.Area` against `PolygonMesh.FaceArea`
(Newell's sum and the triangles' sum differ in the last bits, which could move a packed UV and `terminal-parts.carve`); the
checker rule restated in `TextureSet.cs` (the tool is engine-free, `CheckerPngTests` holds the two equal) and the scenario's own
tints and probes (worked apart from the product on purpose). Re-run: `cairn milestone M-44 verify`, every suite the edits moved
(`server-unit`, `server-regression`, `core-unit`, `scenario-pack` and the rest) passing; only `review` fails, as expected.

## Retrospective

Written 2026-12-21 by the orchestrator (Claude Opus 5.5), before the person's go. The rebase onto `main`, the refactor
pass and the review come after it.

**As planned.**

- **The tool works end to end.** `UvPack` in the Core (T-349), `pack_uvs` (T-352), the uvs look with `meshes` (T-351) and
  the checker PNG (T-350) landed as decided at planning. scenario-pack (T-353, T-354) builds the terminal through the
  tools and packs it: density equal within a texel on every edge (875 texels per metre), no overlap but the deck's
  share, `check` warning of exactly that pair, every refusal changing nothing, `undo` restoring every UV, the sample
  held byte for byte, and the exported `TEXCOORD_0` read back through the engine's loader equal to the packed UVs, with
  both doors on one mesh.
- **The frames show it.** Checker cells after the pack measure 81.5 px on the housing and the deck from the front, and
  81.1 and 80.0 from the back left, against 81.5 worked from the density. Before the pack they were 77.8, 57.6 and
  11.5. `render` and `render_glb` differ in 0 pixels under D-6's rule. The person approved the frame set.
- **The acceptance round passed first time** (T-355): a fresh `claude -p` agent on Sonnet 5.5, carve tools only, packed
  18 islands at 778 texels per metre, kept the named share, and picked the planted strap overlap out of about 34
  reported pairs, naming it as accidental. 21 of 21 checks; four negatives each fail exactly the checks they name.
- **No existing frame moved.** Every frame of scenario-uvs, -shapes, -crate, -bakes, -layered, -materials and
  -weathered was hash-compared before T-351 (`0a01c466`) and at the tip (`28cb105e`): 53 uvs frames and 323 frames in
  all, every one byte-identical (Sonnet 5.5, one run per commit).
- **The order held.** Wave 1 ran three side by side; T-352 started as soon as T-349 landed; T-353 and T-355 ran side
  by side; T-354 last. No rebase conflict needed escalating (T-351's one, in `guide/uvs.md`, kept both sides).
- **`cairn milestone M-44 verify`** (2026-12-21, at `28cb105e`): 7 of 7 members done and merged; 46 suites, 35 ran,
  11 carried, none failed (`core-regression`'s refine timing passed this time); `review` waits for the go.
- **Models:**

  | Member | Model | Agents (calls) |
  |---|---|---|
  | T-349 | Opus 5.5 | 1 (20) |
  | T-350 | Sonnet 5.5 | 1 (11) |
  | T-351 | Opus 5.5, Sonnet 5.5 for the frame check | 1 (39) |
  | T-352 | Sonnet 5.5 | 1 (26) |
  | T-353 | Sonnet 5.5 | 1 (55) |
  | T-354 | Opus 5.5, Sonnet 5.5 for the frame checks | 1 (36) |
  | T-355 | Sonnet 5.5 | 2 (35, 8): a hand-off at the real-run checkpoint, as briefed |

  Sonnet held on every concrete member, with no rework. T-349 was planned for two agents and needed one.

**Not as planned.**

- **The round's "lid" clashed with its own guard.** `define_mesh`'s worked example and `project_uvs`'s description
  already say "lid". The piece was renamed **panel** and no served text changed.
- **`share` keeps a stack; it does not make one.** A group moves its islands as one block with their input layout, so
  faces not already stacked stay apart. T-355's first reference round failed on this; its brief now says the faces
  are stacked on purpose. `guide/uvs.md` says so too.
- **`input_overlaps` is noisy** when every mesh was unwrapped alone: each fills the tile, so dozens of cross-mesh pairs
  bury the few that matter. The fresh agent coped, and named it.
- **Occupancy came out at 0.87, not planning's 65 %**, so a checker cell is 0.146 m, not 0.17 m. T-354 worked from
  the measured numbers.
- **`get_mesh` refuses an instance**, so "door_b draws door_a's UVs" is held by `instance_of`, a zero offset and the
  split load's shared mesh, not by reading door_b's UVs.
- **T-354 added a twelfth view**, `after-checker-below`: after the pack the checker's white cell (uv 0, 0) lies under
  the housing's overhang, where no agreed frame looks. The person said to add the views needed. A Sonnet frame check
  failed it, taking the grey patch for the front face; T-354 judged it the white cell seen facing down, and its probes
  read it white. The person has not seen this frame.
- **`glb-uvs-dropped` departs from the letter of its break**: comparing frame 7 against frame 1 failed for lighting,
  not UVs, so the break draws an export made before the pack while the live model is packed.
- **scenario-pack runs `scripts/run-pack-scenario.ps1`** (the scenario, then `Carve.PackLoad.Tests`), not
  `run-scenario.ps1 pack` alone, and is a GPU suite since T-354.
- **The person's rulings:** the legend shrinks the tile and the image keeps its size; `image` with `meshes` shows the
  picture plain (T-351); the frame set approved, and extra views where needed (T-354).
- **Rulings from Waystone's filter, not the person, for the person to confirm or overturn:**
  - the round's piece renamed **panel** (T-355);
  - dark checker cells held within 3 under `ColourRule` (light within 2) because of B-8, back to 2 when B-8 is fixed;
    mean cell sizes equal within 2 px (T-354).
- **Rules stated to the person in a review with no answer back, for confirmation:** `highlight` is refused with
  `meshes`; with more than one mesh an `image` that is a layer, or a graph that reads the mesh, is refused (T-351).
- **Choices members made where the spec was silent**, each in its `### As built`: share density set by the island of
  largest 3D area; tiling meshes left out of `InputOverlaps`; a seam marked after mapping, with equal UVs both sides,
  does not cut an island; a turn always lays a block wider than tall (T-349); an unknown mesh or fractional offset is
  refused before the Core runs, so the Core's face errors come in a later call; error lists capped at 20 (T-352); every
  box edge seamed before `unwrap`, 6 islands a mesh (T-353).

**Never verified.**

- Occupancy for a share group of three or more partly overlapping islands is an estimate (exact for stacked or side by
  side copies); untested.
- No `render_glb` of the checker PNG on a skinned or multi-material export; the round's `.glb` had neither.
- The refusal of a layer `image` with several meshes has no test; a graph `image` that reads no mesh was never drawn
  with several meshes.
- The breaks of scenario-pack were each run by hand once, not by `verify`.
- `after-checker-below` was judged by T-354's own eye and probes against a failing Sonnet check; nobody else has looked.
- One acceptance round, one agent.

**Known and left.**

- Description gaps the fresh agent named, not acted on since no check failed: `input_overlaps` does not say it
  includes cross-mesh pairs; `pack_uvs` does not say an already mirrored island stays mirrored and unreported; in the
  multi-mesh uvs look, labels of stacked faces print over each other. Each is a sentence for the person's call.
- At 256 the tile's gutters vanish into the island outlines; the hatch is faint over a white picture; blue and purple
  tints are close for red-green colour-blind viewers.
- T-350's checker cell size reuses the barrel's `StaveWidth` (32) in `tools/Carve.SampleTextures/TextureSet.cs`, so a
  change to the barrel would move the checker; for the refactor pass.
- `scripts/run-pack-negatives.ps1` is an input of no suite (`verify` warns `uncovered`).
- Task folders `branches/task/T-350` to `T-355` are left on disk, unregistered from git: `finish` cannot remove the
  folder that is the shell's working directory.
- **The test report** (`cairn test report --since 3d`, all active milestones) showed nothing to file: `core-regression`'s
  failures are B-23's known timing; `patina-unit` re-runs on every `guide/tools.md` change, which is its declared input.

**For the next plan.**

- **Grep the served texts for a round's guard words at planning.** "lid" was in two descriptions before the round was
  written.
- **Say what a share does to an unstacked group** when a planning decision names a grouping: "kept stacked" read as
  "made stacked" to the first reference round.
- **Probe the pack's occupancy at planning**, not only the area: 0.87 against 0.65 moved every cell size.
- **Work every frame's sight lines at planning**, including where uv (0, 0) lands after a pack: the only white cell was
  under an overhang no agreed camera saw.
- **Have members' `finish` run from outside their worktree folder**, or have cairn leave it, as M-39 asked.

**After the go (2026-12-21 to 22).** A Sonnet 5.5 agent rebased the milestone onto `main` (one conflict, in
`guide/uvs.md`, both sides kept). The refactor pass (Opus 5.5) is under `## Notes`. Review took four rounds:

- **RV-185** (three Opus 5.5 reviewers, split by member range, with one pass over the whole diff): 18 findings. 16 were
  fixed, among them `pack_uvs`' miscounted refusal header, its `into` and `largest` wording, untested tool refusals,
  `render`'s advice on an instance (the person chose render's own words), a culture-dependent parse, a shared
  environment variable, and an acceptance round whose report and `TEXCOORD_0` checks could not fail. Two needed no
  change: the dark-cell tolerance of 3, which the person kept until B-8 is fixed, and M-12's start commit.
- **The acceptance round was rerun.** Round 1's start file mirrored one panel end and one strap face by accident. It
  was fixed and round 2 ran: its report listed the strap pair but never called it a mistake. Waystone's filter added a
  plain sentence to `input_overlaps` (it includes cross-mesh pairs) and round 3 ran: it set the strap pair against "the
  one you wanted kept". The person accepted round 3.
- **RV-188 and RV-190** found the report check, a regex over free text, letting wordings through or failing honest
  ones in each round. After three rounds the person ruled (2026-12-22) that the regex holds only that the pair is named
  and not denied. The verdict is read, and recorded in T-355: rounds 1 and 3 call the pair a mistake, round 2 does not.
  A structured report for later rounds is T-396. RV-188's other fixes: a `rotate: false` test that can fail, and the
  instance-refusal test moved to the regression tier.
- **RV-196** checked that last change: no findings.
- **An agent undid its own commit with a local `git reset`** and recommitted. verify flagged the dropped commit. Its
  content was all on the branch, and the person allowed the reflog entry to be deleted.

**For the next plan, added:** do not grade a fresh agent's free-text verdict by regex. Ask for a structured answer in
the brief, or plan for the verdict to be read.
