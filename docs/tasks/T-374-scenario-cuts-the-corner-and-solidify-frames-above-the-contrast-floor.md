---
description: >-
  scenario-cuts: the corner and solidify frames above the contrast floor
---
# T-374 — scenario-cuts: the corner and solidify frames above the contrast floor

**Status:** In Progress

**Pri:** P1

**Milestone:** M-14

**Batch:** — (standalone)

**Depends on:** T-316

**Verify:** core-unit, scenario-cuts

## Goal

Every shaded frame T-316 added to scenario-cuts reads clearly and holds the contrast floor of 25, enforced as a failing check, so that the corner and solidify frames show what they are for.

## Scope

- Recolour, or re-aim, the frames under the floor so that each reaches a luma spread of 25 or more: `corner-seg1` (22), `corner-seg2` (23), and `solidify-before`, `solidify-after` and `solidify-smooth` (5, 14, 14). Faces may be given colours that contrast through the tools (`set_colour`), and view directions may change. Keep away from grazing faces.
- Make `mouth-bevel` (26) read clearly too: the mouth's bevel strips must be told apart from the faces round them.
- Turn the floor from measured-and-printed into a failing check on every shaded frame of the three stages and `BevelStage`, the way scenario-room's `RoomLook.ContrastFloor` does. Show it failing on a planted break.
- Every pixel check stays worked from the geometry. Update the predictions for any colour or direction changed; loosen no tolerance.
- Keep T-316's other rules as they landed, now ruled by the person (2026-12-20): the wireframe presence rule (the brightest pixel within 1 px nearer the line colour than either fill), inner-shell faces held to 5 levels, and the crease check (hard rim steps at least as much as soft). Record the ruling in `### As built`.
- The 45 frames from before T-316 stay byte-identical.

## Notes

Added 2026-12-20, mid-milestone. T-316 landed the contrast floor measured but not enforced, its own wireframe rule and a 5-level tolerance without asking. The person was shown the weak frames (`G:\My Drive\artifacts\carve\M-14\T-316\round-1\`) and approved this fix-up: lift the weak frames over the floor and enforce it, keep the other three rules as measured needs.

### As built

Run on Sonnet 5.5 (`claude-sonnet-5-5`), one agent.

**What changed.** `CutsLook.Contrast` now fails a shaded frame under 25 (it was printed only); `BevelStage` checks its shaded frames too (55 to 130, all pass). `AnyVertexStage`: the cube's frame faces are coloured by side (six colours), recess walls dark blue, panels plum, so the bevel's uncoloured grey strips and corner faces stand out; the predictions use the same per-face colours. The mouth frame is seen at zoom 8 (the tool's limit) with the probe grid scaled to it. `SolidifyStage`: the strip alternates a light and a dark colour (`#E8D878`, `#5E8A3A`) instead of one dark olive; copy and rim colours are read back from `get_mesh` and the pixels checked against them. Break `solidify-flat` (T-316's single olive) shown failing: 3 contrast failures (5, 14, 14). CLAUDE.md Cuts row updated.

**Contrast, before to after** (luma spread, floor 25): corner-seg1 22 to 145, corner-seg2 23 to 148, mouth-bevel 26 to 138, solidify-before 5 to 93, solidify-after 14 to 101, solidify-smooth 14 to 107. Rounds (110 to 130) and bevel frames unchanged.

**Ruling recorded (the person, 2026-12-20).** T-316's other three rules stay as measured needs: the wireframe presence rule (brightest pixel within 1 px nearer the line colour than either fill), inner-shell faces held to 5 levels, the crease check (hard rim steps at least as much as soft). No tolerance loosened.

**Frames.** Compared by hash with the run before the change on the same machine: only corner-seg1, corner-seg2, mouth-bevel, solidify-before, -after, -smooth and -undone changed (undone equals before, byte-checked by the scenario); the 45 frames from before T-316 and the other frames are byte-identical. The verify run's own frames were not left where I could find them, so frames come from one full `run-scenario Cuts` run of the same code.

**Frame review** (two rounds, sonnet subagents, frames opened once per round). Round 1 found the corner strips pale against pale panels and the mouth bevel a hairline; fixed by plum panels and zoom 8. Round 2: corner-seg1 and -seg2 read well, grey strips distinct from the saturated faces (the two strips of an edge in seg2 are close in tone, the corner triangles small at this zoom). Solidify-before/after/undone read well; solidify-smooth looks like after to the eye (the lip crease is measured, 0.36, not visible), the right end cap is near grazing. mouth-bevel remains a thin line (3 to 4 px, the 0.01 bevel at the tool's maximum zoom 8): distinguishable from plum and yellow but narrow. Not changed: widening the bevel would depart from T-315's crate. Engine need: the render's zoom stops at 8.

Not checked: the person has not seen the frames.
