---
description: >-
  Project selected vertices onto another mesh along a direction or to the nearest point, at a signed offset, refused with the model unchanged when vertices miss
---
# M-50 — Conform to a surface

**Status:** Planned

**Depends on:** M-45 (its `samples/crt-face.carve` is the glass every stage and the sample stand on; ruled 2026-12-20)

**One-liner:** *Project selected vertices onto another mesh along a direction or to the nearest point, at a signed offset, refused with the model unchanged when vertices miss*

## What this milestone delivers

A raised trim strip or a separate film over curved glass has to follow another surface.
[M-31](M-31-strokes-volumes-and-decals.md) projects artwork; this projects geometry.

- Selected vertices projected onto a target mesh along a direction, or to the nearest surface point, within a maximum
  distance, at a signed offset along the target's normal.
- Vertices that miss are named, and by default a projection with any miss changes nothing.
- The strip's UVs are kept, and the target is untouched.

Content: a strip conformed to convex glass with a 0.2 mm gap, the offset checked at every projected vertex. Until
M-45 lands, any existing curved panel serves.

## Why

From the VT-82 terminal build's revised requests (2026-12-20, draft 6).

## Open at planning

- Which normal the offset follows where the target is smooth-shaded: the face's or the interpolated corner normal.
- Whether a partial projection is ever allowed, and how it is asked for.
- Whether the strip's edges between projected vertices are subdivided to follow the curve.

**Decided at planning (2026-12-20).** The person ruled on each of these.

- **The offset normal** is the target's shading normal at the hit.
  - Smooth: the corner normals from `Shading`, interpolated across the triangle hit, hard edges respected.
  - Flat: the face normal.
  - If M-51 changes how corner normals are made, conform follows it.
  - Planning probe: on the CRT dome (R ≈ 2.81 m, 10 mm tessellation), a 0.2 mm offset along the interpolated
    normal is within 0.6 nm of a true 0.2 mm gap. The interpolated normal tilts at most 0.14° from the face's.
- **Partial projection is opt-in.** `allow_misses: true` moves the hits, leaves the misses bit for bit and names
  them. By default any miss refuses the call, names every miss, and changes nothing. A call where every vertex
  misses is always refused.
- **No subdivision.** `conform` moves vertices only. It reports `sag`, the deepest dip of the conformed edges'
  midpoints and faces' centroids below the offset surface. It warns, naming `tessellate` and `loop_cut`, when one
  sinks past the target.
  - Planning probe on the dome: a straight edge sags 0.004 mm at 10 mm spacing, 0.11 mm at 50 mm and 0.44 mm at
    100 mm.
- **M-50 depends on M-45.** Its content stands on `samples/crt-face.carve`; there is no stand-in.
- **The tool** is `conform {vertices | edges | faces, target, direction | nearest, max_distance, offset,
  allow_misses?, mesh?, verbosity?}`.
  - It works where the parts sit in the world (`Measure`'s placement rule).
  - `direction` is in the moved mesh's local space, like every coordinate.
  - `max_distance` and `offset` are world metres.
  - The target is never changed and may be an instance. The moved mesh may not be an instance.
- **Along a direction,** the line through each vertex is used both ways. The nearest hit within `max_distance` wins,
  forward on a tie.
- **No fresh-agent acceptance round.** The scenario, the sample and the worked example carry it.

**The agreed sketch** (scenario-cuts, two stages):

```
Stage A: trim on the CRT glass (open samples/crt-face.carve:
  0.30 x 0.225 slab, +z glass domed 4 mm, smooth, 10 mm tess)

 front (from +z)
 +--------------------------------------------+
 |    ================================        | <- 'trim' 0.24 x 0.012
 |                                            |    x 0.003 m, orange,
 |              glass (dark grey)             |    10 mm segments, y=+0.06
 |                                            |    made flat at z=0.03
 +--------------------------------------------+

 section along the strip, from -y (exaggerated)
  before:  [==========================] z=0.03
                 .-''''''''''-.   glass
  after:     .-'''''''''''''''-.  top    offset 3.2 mm
            .-'''''''''''''''''-. bottom offset 0.2 mm
           .-'''''''''''''''''''-. glass (untouched)
  conform trim bottom along [0,0,-1] max 0.05 offset 0.0002
  conform trim top    along [0,0,-1] max 0.05 offset 0.0032

 frames: 0 before, 3/4 shaded | 1 after, 3/4 shaded
  2 grazing along the strip from -y, zoom 8 on its
    end, 1024 (gap ~4-5 px) | 3 wireframe, zoom on strip
  4 checker on the strip (UVs kept: same cells as before)
  5 after save + reopen, byte-identical to 1

Stage B: film by nearest + misses
  'film' 0.26 x 0.19 grid, 10 mm, flat at z=0.02
  conform film all nearest max 0.02 offset 0.0001
  frames: 6 3/4 shaded | 7 wireframe grazing
  'overhang' strip 0.36 long (ends past glass x=+-0.15)
  conform along -z -> refused, misses named, model
    saved byte-equal; frame 8 identical to before
  allow_misses:true -> middle lands, ends unmoved, named

numbers: every conformed vertex's distance to the glass
 = offset within 1e-6 m; glass vertices unchanged; sag
 reported matches a hand-worked value
```

- **Adjusted while the tasks were written,** within the sketch:
  - Frame 2's camera is raised at least 2° above level, or looks from +y. Exactly level from −y, the dome's ridge at
    y = 0 stands about 0.4 mm above the strip's lower edge, 60 mm nearer the camera, and hides the gap.
  - The overhang is 0.35 m in 35 segments, so no vertex lies on the glass's rim.
- **The sample** is `samples/crt-trim.carve`: the CRT face with the trim conformed as stage A conforms it.

**Order.** The tasks run one after another; none run side by side.

1. **T-381 (Opus).** Conform in the Core along a direction: placement, the shading normal, misses. It is
   design-heavy and sets the API.
2. **T-382 (Opus).** Nearest mode and the sag report. Design-heavy; its result fields are public.
3. **T-383 (Sonnet).** The tool, help, guide, replay and the `crt-trim` sample.
4. **T-384 (Sonnet).** Stage A, which owns the shared stage helpers.
5. **T-385 (Sonnet).** Stage B, on those helpers.

After each stage, a fresh agent opens its frames and reports what it sees. The milestone is reached from a plain
launch through `conform`, `help {"tool":"conform"}` and the guide. Carve makes no sound and no motion here, so
there is no listening or real-time pass.

## Required tasks

- [ ] [T-381](../tasks/T-381-conform-in-the-core-vertices-projected-along-a-direction-onto-another-mesh-at-a-signed-offset.md) — Conform.Apply in Carve.Core projects a mesh's selected vertices along a direction onto another placed mesh, at a signed offset along the target's shading normal within a maximum distance, refusing with the model unchanged when any vertex misses unless misses are allowed
- [ ] [T-382](../tasks/T-382-conform-to-the-nearest-surface-point-and-the-sag-between-conformed-vertices.md) — Conform.Apply also projects each vertex to the nearest point of the target's surface, and reports the deepest sag of the conformed edges and faces against the offset surface, warning when one sinks past the target
- [ ] [T-383](../tasks/T-383-the-conform-tool.md) — conform {vertices|edges|faces, target, direction|nearest, max_distance, offset, allow_misses} lays a selection onto another mesh in one undo step, with its help entry, guide section, script statement and the samples/crt-trim.carve sample
- [ ] [T-384](../tasks/T-384-the-trim-strip-conformed-to-the-crt-glass-in-the-cuts-scenario.md) — scenario-cuts conforms a trim strip to M-45's CRT glass along -z at a 0.2 mm gap, checks the gap at every conformed vertex after save and reopen, and shows it in six frames worked from the geometry
- [ ] [T-385](../tasks/T-385-a-film-conformed-by-nearest-point-and-misses-refused-in-the-cuts-scenario.md) — scenario-cuts conforms a film to the CRT glass by nearest point, shows an overhanging strip refused with the model unchanged and then conformed with allow_misses, in three frames worked from the geometry

## Retrospective
