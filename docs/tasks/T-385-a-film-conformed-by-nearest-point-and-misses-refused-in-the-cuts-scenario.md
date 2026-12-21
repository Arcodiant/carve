---
description: >-
  scenario-cuts conforms a film to the CRT glass by nearest point, shows an overhanging strip refused with the model unchanged and then conformed with allow_misses, in three frames worked from the geometry
---
# T-385 — A film conformed by nearest point, and misses refused, in the Cuts scenario

**Status:** Open

**Pri:** P1

**Milestone:** M-50

**Batch:** — (standalone)

**Depends on:** T-384

**Verify:** scenario-cuts

## Goal

On the real `carve`, a thin film is laid over the CRT glass by nearest point at a 0.1 mm gap. A strip that
overhangs the glass is refused, its missed vertices named, and the model is unchanged. With `allow_misses`, the
same strip lands where it can and its misses stay where they were. Three frames show it, each pixel worked from the
geometry.

## Scope

- **`ConformNearestStage.cs`** in `scenarios/Carve.Scenario.Cuts/`, with one line in `CutsStages.cs` after
  `ConformStage`. It reuses T-384's `ConformScene.cs`; read its `### As built` first. It starts from its own `open`
  of `samples/crt-face.carve`.
- **The film.**
  - `define_mesh` `film`: a flat grid 0.26 × 0.19 m at 10 mm spacing (27 × 20 vertices), at z = 0.02, centred on
    the origin.
  - It is pale blue (0.55, 0.75, 0.95), with one corner quad at +x+y yellow so a mirrored view is caught.
  - `conform` `vertices {"where":"all"}`, `nearest: true`, max 0.02, offset 0.0001.
  - **Checks:**
    - every film vertex is 0.0001 from the glass within 1e-6 m, by the scenario's own distance;
    - each moved from its start along the glass's shading normal at its nearest point, within 1e-6 m, worked in the
      scenario from `get_mesh`'s corner normals;
    - the glass is unchanged bit for bit;
    - `sag` is under 0.00001 and there is no warning.
- **The overhang.**
  - `define_mesh` `overhang`: a strip 0.35 × 0.012 × 0.003 m.
    - Its x runs from −0.175 to 0.175 in 35 segments, so no vertex is within 1 mm of the glass's rim at |x| = 0.15.
    - y is −0.06, z from 0.03 to 0.033.
    - It is orange with a dark-orange −y side.
    - Its −z faces are group `overhang_bottom`.
  - Save the model's bytes and take frame 8's "before" view.
  - `conform` `overhang_bottom`'s vertices along [0, 0, −1], max 0.05, offset 0.0002.
    - It is refused.
    - The error names every vertex with |x| > 0.15, ascending, the count worked in the scenario.
    - The model saves byte-equal to before. `undo`'s depth is unchanged.
  - The same call with `allow_misses: true`:
    - the vertices over the glass land at 0.0002, within 1e-6 m;
    - the misses are unchanged bit for bit, and `misses` lists exactly them;
    - one `undo` restores the model byte for byte.
- **Frames** (held to pixels worked by the cuts' ray test; shaded frames to the 25-luma contrast floor; a check in
  each view that a mirrored camera fails):
  6. `conform-film-shaded`: three-quarter. The film on the glass, its yellow corner where predicted.
  7. `conform-film-wireframe`: grazing. The film's lattice following the dome, on M-41's 3/4-coverage allowance for
     lattice edges. The glass's edges under the film are not demanded (see T-384's note on the wireframe rule).
  8. `conform-overhang-refused`: the view taken before the refused call, taken again after it, byte-identical.
- **Breaks.** Add rows to `CARVE_CUTS_BREAK`, on the scenario side only, each shown failing the stage. Give the
  table under `### As built`:
  - `conform-nearest-as-down`: the prediction projects straight down, not to the nearest point. Say whether it
    fails at 1e-6 near the film's edge, where the dome's slope is largest. If it does not, replace it and say so;
  - `conform-miss-count`: one miss left out of the expected list;
  - `conform-partial-moves-misses`: the misses predicted at the offset;
  - `conform-film-mirror`: the yellow corner predicted at −x.
- **Time.** Measure the stage's time and add it to T-384's figure under `### As built`.

## Notes

- **Ruled by the person at planning (2026-12-20):**
  - the scene and frames as sketched in M-50;
  - partial projection only by `allow_misses`;
  - the nearest hit along the line both ways.
- After the stage passes, a fresh agent opens frames 6 to 8 itself and reports what it sees (the frame review as a
  second agent).
- **A tolerance looser than above, a probe moved off the planned feature, or a wireframe rule bent goes back to the
  person.**
- This is concrete work: use Sonnet.
- **Shared files.** One line in `CutsStages.cs`, after T-384's. It uses `ConformScene.cs` and extends it only by
  adding.
- **Write under `### As built`:** the break table and the two stages' times together. If scenario-cuts is now past
  half its guard, say so for the person.
