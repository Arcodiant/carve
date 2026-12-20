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
