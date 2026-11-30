---
description: >-
  An agent rotates, scales and mirrors about a pivot, edits symmetrically, and starts from primitive generators
---
# M-10 — Shape tools

**Status:** Active

**One-liner:** *An agent rotates, scales and mirrors about a pivot, edits symmetrically, and starts from primitive generators*

## What this milestone delivers

An agent shapes geometry with more than translation: it rotates and scales a set of vertices, edges or faces about a pivot, mirrors across a plane, and edits symmetrically so that one side follows the other. It starts shapes from primitive generators (box, cylinder, cone, sphere, with a segment count) instead of typing every coordinate. Ids are kept the way `move` keeps them, and a generated primitive returns the same report as `define_mesh`.

Content: a sample built mostly from primitives and these edits (a wheel, a barrel), and tool descriptions with a worked example each.

No design doc: nothing raised in the discussion of 2026-11-04 needed one.

**Depends on:** M-2 (the edit tools). If M-9 has landed, a primitive becomes a part.

## Open at planning

- Rotation given as an axis and an angle, Euler angles or a quaternion; degrees or radians.
- Whether symmetry is a mode the server holds, or a mirror the agent calls after each edit.
- Whether a mirror welds the vertices on the plane, and how it orders the new ids.
- Which primitives, and whether a cylinder's caps are n-gons or fans.

**Decided at planning (2026-11-25).**

By the person, each put with a recommendation:

- **Rotation is an axis and an angle, in degrees.** The axis is `x`, `y`, `z` or a vector, and the angle follows the
  right hand. The pivot defaults to the selection's bounds centre (my recommendation, not asked separately). A multiple
  of 90° about an axis is exact. Declined: radians, a quaternion (that stays `define_part`'s) and Euler angles.
- **Symmetry is a per-call argument**, `symmetric: x | y | z` on `move`, `rotate` and `scale`, through the mesh's own
  origin. Partners are found by position within 1e-5 m, vertices on the plane stay on it, and an unpaired vertex is
  refused by id. `extrude` is not covered. Declined: a mode the server holds, and mirror alone.
- **A mirror is a welded copy.** It copies the given faces (default all) across an axis plane (`axis`, `at`) and welds
  the vertices on the plane, which keep their ids. New vertices are appended in source-id order, and new faces in
  source order with their loops reversed. UVs, colours, groups and seams are copied. A face lying in the plane is
  refused. A mesh with weights or morph targets is refused. Declined: a copy with no weld, and a flip in place.
- **Primitives are one tool, `primitive`, of four kinds:** box, cylinder, cone and UV sphere, with segments and rings,
  axis +Y, centred on `centre`. Caps are n-gons. Each kind comes **with seams marked and UVs unwrapped**, which the
  person chose over my recommendation of none. `name` works as in `define_mesh`, so a primitive can fill an empty part,
  and the report is `define_mesh`'s.
- **scale takes factors > 0 only.** A factor ≤ 0 is refused, naming `mirror`.
- **M-10 starts after M-29 lands.** It is planned against M-29's live branch: the `help` tool, the 3,686-character
  description budget (T-207) and `get_mesh`'s `include` (B-10). They touch the same descriptions and the same
  registration line.
- **An acceptance run with fresh agents ends the milestone** (T-216).
- **The samples and scenario as sketched below.**

By me (each written into its task as open to the person):

- The defaults and ranges (radius 0.5, segments 16 from 3 to 256, sphere rings 8), and the ring and id order of each
  primitive (`BarrelSpec`'s for the cylinder; the unit cube's for the box).
- In symmetric editing, the + side of the plane leads, and a − side vertex listed counts as its partner listed.

Still open, to ask before T-210 is dispatched: whether `rotate` and `scale` turn a morph target's deltas. I recommend
keeping them as `move` does.

The agreed sketch:

```
WHEEL (axis X, r 0.35, width 0.12, 16 sides)        BARREL (axis Y, r 0.36, h 1.0, 16 sides, 4 bands)
 1 primitive cylinder h 0.06, 16 seg  -> 32 v 18 f    1 primitive cylinder rings 4   -> 80 v 66 f
 2 rotate 90 deg about Z (pivot origin)                2 scale middle ring x,z by 1.17 (bulge)
 3 move +0.03 X  (half wheel, x 0..0.06)              3 scale ring 1 x,z 1.06, symmetric y -> ring 3 follows
 4 delete inner cap (x=0)             -> 32 v 17 f    4 unwrap; check closed, no warnings
 5 extrude outer cap inset .22 d .04  -> 48 v 33 f
 6 mirror x at 0, weld                -> 80 v 66 f      side view          top view
 7 unwrap                                                 ___               .-''-.
                                                         /   \             /      \
   front (+Z) view      side (+X) view                  |     |           |  (  )  |
     ____ ____             .-""-.                       (     )  <- bulge  \      /
    |    |    |           /  __  \                      |     |             '-..-'
   =|hub |hub |=         |  (  )  |                      \___/
    |____|____|           \  ""  /
      ^ welded plane        '-..-'
```

Scenario `scenario-shapes` has one stage per file: the primitives (T-213), rotate and scale (T-214), mirror (T-214),
and the wheel and barrel with the symmetric frames (T-215). Every subject is asymmetric or has one face coloured, so a
mirrored camera fails, and every pixel is worked by the Cuts ray test.

**Order.**

- Wave 1: T-209, T-210 and T-211, side by side. Each adds new files and one entry to `CarveServer.AddTools`; keep both
  sides of that clash.
- Wave 2: T-212 (after T-210 and T-211) and T-213 (after T-209).
- Wave 3: T-214 (after T-210, T-211 and T-213) and T-215 (after T-212 and T-213).
- Wave 4: T-216.

The sample needs every mechanic, so it cannot sit in a mechanic's wave. Until it lands, each tool's worked examples,
run as written, are the content that tool arrives with.

## Required tasks

- [ ] [T-209](../tasks/T-209-primitive-generators.md) — primitive makes a box, cylinder, cone or UV sphere with segments and rings, seams marked and UVs unwrapped, under a name as define_mesh does, and answers define_mesh's report
- [ ] [T-210](../tasks/T-210-rotate-and-scale-about-a-pivot.md) — rotate turns vertices, edges or faces about an axis by an angle in degrees and scale scales them per axis, both about a pivot (default the selection's bounds centre), keeping every id as move does
- [ ] [T-211](../tasks/T-211-mirror-across-a-plane.md) — mirror copies faces across an axis plane, welds the vertices on the plane, appends the new ids in source order with loops reversed, and carries UVs, colours, groups and seams
- [ ] [T-212](../tasks/T-212-symmetric-editing.md) — move, rotate and scale take symmetric x, y or z: each vertex's mirror partner, found by position, follows mirrored, vertices on the plane stay on it, and an unpaired vertex is refused by id
- [ ] [T-213](../tasks/T-213-the-shapes-scenario-and-the-primitives-stage.md) — scenario-shapes: a new scenario whose first stage shows the four primitives from several sides and in the wireframe and UV looks, every pixel worked from the geometry
- [ ] [T-214](../tasks/T-214-rotate-scale-and-mirror-stages.md) — scenario-shapes gains a stage for rotate and scale on an L-block about a tilted axis and one for mirror with its new faces highlighted, every pixel worked from the geometry
- [ ] [T-215](../tasks/T-215-the-wheel-and-the-barrel-from-primitives.md) — samples/wheel.carve and samples/barrel-turned.carve built from a cylinder by rotate, delete, extrude, mirror and a symmetric scale, seen in scenario-shapes and kept equal by content to what it builds
- [ ] [T-216](../tasks/T-216-shape-tools-acceptance-run.md) — Fresh agents build a wheel and a barrel from primitives with carve's descriptions alone, and recover from a planted unpaired vertex

## Retrospective

Written 2026-11-29 by the orchestrator (Opus, claude-opus-5-5), before the rebase onto `main`, the refactor pass and
the review.

**What went as planned.**

- **Waves:** all eight members landed in the planned order. Wave 1 ran side by side and clashed only where planning
  said it would: `CarveServer.AddTools`, README, the tool-count pin. Every clash was resolved by keeping both sides,
  with no fix-up commit.
- **Scope:** every decision taken at planning was built as written. Every count in the agreed sketch came out exactly
  (wheel 80 v / 66 f after the mirror, barrel 80 / 66).
- **Morph targets under `rotate` and `scale`**, the question open at planning: the person chose an optional
  `transform_targets`, default off (2026-11-28).
- **Milestone verify:** every unit and regression suite passed, 28 run fresh, 5 carried, none failed. The only failing
  check was `review`, which comes after the person's go.
- **T-216 acceptance, both rounds:** fresh `claude-opus-5-5` agents, with carve's tools only, built both models from
  the brief. Each was refused on the planted unpaired vertex, moved it back, and passed all five checks by numbers.
  - Round 1's three description gaps (the symmetric pivot, `extrude` with inset and distance, single-precision
    positions) were fixed before round 2 and did not come back.

**What did not go as planned.**

- **Replay coverage was not in the plan.** M-34's `EveryToolStage` requires every model-changing tool to be journalled
  and called. No task file named it. Each mechanic member was told at dispatch to add its tool and run
  `scenario-replay`. A plan for new tools should name this.
- **The wireframe line rule took four rounds and three members.**
  - T-213 found that Shed's `Line` rule (within 10 of Edge 237) fails anti-aliased lines at a fixed sub-pixel offset
    (peaks 182 to 212).
  - The filter answered in turn with a 5-px axis skip (T-213), a per-fifth px skip, then an 11.8° angle skip (T-215).
    The per-fifth skip removed nearly every stretch, and the angle skip still left a 17.9° stretch at 212.
  - The person then chose a presence rule (2026-11-29): a stretch passes when its brightest pixel is nearer the line
    colour than Fill. It is now the line rule for edges in `scenario-shapes` (`ShapesChecks.Present`), and
    checks the box's axis-aligned edges, which the person had first chosen to leave unchecked.
  - The filter's answer, for the person to confirm (2026-11-29): each checked edge stretch, and each star arm, must hold a pixel nearest its own colour among Fill, Edge and Orange (`ShapesChecks.Holds`): Orange if highlighted, Edge if plain. The two-colour midpoint had failed because Fill is nearer Orange than Edge. It clears the 12 plain stretches the nearest-Orange rule failed, and the `highlight` break now fails 192 checks (152 in `wheel-wireframe`, 40 in `barrel-wireframe`). Details in T-215's As built.
  - Every break still fails, and a new `edge` break is caught by the rule. Settling such a rule at planning, from a
    measured frame, would have saved three agents.
- **Hand-offs:** T-215 took four agents, T-216 three, and T-210, T-213 and T-214 two each. T-210's, T-213's and
  T-214's first agents and T-216's second stopped at the checkpoint the brief sets. T-214's and T-215's stopped on
  rule questions.
- **Rounds 1 and 2 used two extrudes for the hub boss** (112 v / 98 f), not T-215's single sloped extrude. The person
  accepted both builds in the count check.
- **T-214's `turn-rotated-wireframe` view was moved twice** to dodge pixel luck: a 45° edge, then a 2.6-px star arm.
  The star check still depends on where pixels fall.

**Models.**

| Member | Model | Agents |
|---|---|---|
| T-209, T-211, T-212 | Sonnet | 1 each |
| T-213, T-214 | Sonnet | 2 each |
| T-215 | Sonnet | 4 |
| T-210 | Opus | 2 |
| T-216 | Opus | 3 |

No Sonnet member needed rework for a wrong build. Its stops were rule questions and checkpoints.

**Decided by Waystone's filter, not the person, for the person to confirm or overturn.**

- T-213's sheet uses 512-px tiles with the floor of 40 sure probes kept. At 256 px there were 28.
- T-214's twisted quads use the Cuts both-splits rule, keeping sure probes on the twisted sides.
- T-214's wireframe view was moved off 45°.
- The wireframe colour rule, three-way (`ShapesChecks.Holds`): each checked edge stretch and star arm holds a pixel nearest its own colour among Fill, Edge and Orange (T-215).

**Never verified.**

- No frame was opened by the orchestrator. Every frame was judged by a member's review subagent, and none went to
  the person.
- No tool was run through a real MCP client except in T-216's two rounds, which rendered nothing.
- Untested cases:
  - morph-target deltas under `symmetric` with `transform_targets`;
  - `mirror`'s refusal on a morph-targeted mesh (the weights refusal is tested).
- The `scale` refusal of a single number ≤ 0 names `by[0]`, `by[1]` and `by[2]`. This was the member's reading,
  kept by the orchestrator, not asked.

**Known and left.**

- **Bugs:**
  - B-17: `open` reports no health warnings until the first edit (the person chose to file it).
  - B-18: `clear` on an empty model logs a NullReferenceException.
- **Speed:** finding partners for `symmetric` is brute force (a `shortcut:` comment), slow on very large meshes.
- **Captions:** a sheet caption prints float noise (0.30000001192092896).
- **Feature requests from T-216's round 2, for the person, not filed:**
  - `primitive` has no axis argument;
  - `select` has no radial (distance-from-axis) filter.
- **Test report** (`cairn test report --since 2d`, a window that also covers M-35):
  - Filed T-259: one flaky run each in `patina-unit`, `scenario-patina-library-1` and `-2`.
  - Filed T-260: `patina-regression` cost the most slot time (21,489 slot-s) and caught nothing unique.
  - `scenario-shapes`'s 11 failures are its own development runs.

**For the next plan.**

- A milestone that adds a model-changing tool names the replay coverage (`EveryToolStage`, `scenario-replay`) in
  that tool's task.
- A milestone that adds wireframe frames names its line rule at planning. `scenario-shapes`' presence rule is the
  candidate to share.
- The turned barrel seen from straight above or below shows only its symmetric cap, so `barrel-top` and the sheet's top and bottom tiles cannot fail on a mirrored camera without a mesh change; the person accepted this (2026-11-29), and the front and three-quarter frames do catch it. A sample meant to be checked from every side needs a mark that is not symmetric about the view axis.
- Brief continuation agents on a rule that has failed twice by escalating to the person at once, not to a third
  derived threshold.
