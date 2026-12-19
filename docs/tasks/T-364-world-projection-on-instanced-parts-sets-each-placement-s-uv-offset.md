---
description: >-
  project_uvs world on a mesh with instances projects it once and sets each placement's uv_offset from the anchor, and the stone room's floor tiles lose their hand-worked offsets
---
# T-364 — World projection on instanced parts sets each placement's uv_offset

**Status:** Open

**Pri:** P1

**Milestone:** M-37

**Batch:** — (standalone)

**Depends on:** T-362

**Verify:** core-unit, server-unit, scenario-room, scenario-replay

## Goal

D-8 settled that instances share one mesh and one set of UVs and that each placement's `uv_offset` lines it up, computed
by M-37's anchor. This task computes them: a world projection on an owner with instances maps the shared mesh once and
sets every placement's offset, so the stone room's floor tiles show one continuous floor with no offset worked by hand.

## Scope

- **The rule (Core).** On a mesh that has instances (or on an instance, meaning its owner): project the owner's mesh in
  the owner's own world frame, as T-362 does, then set each placement's (the owner's and every instance's) `uv_offset` so
  its UVs equal what a world projection of that placement alone would give. For a placement whose world transform differs
  from the owner's by a **translation only**, that offset is exact in u and v. For one that also turns or scales, the
  offset is set from its translation alone; v then lines up on the faces whose grain the turn keeps (with the default
  grain, every vertical face under a turn about y: courses stay at their heights), u does not, and the result lists the
  placement by name under `turned`. Replace T-362's refusal.
- **One undo step,** and journalled as one statement: the offsets are a result of the projection, not separate calls.
  Check that a script run from `clear` reproduces the offsets (replay).
- **The stone room.** In `samples/stone-room.carvescript`, give the floor tile owner `project_uvs world` and drop the
  hand-worked `uv_offset: [i * 0.5, j * 0.5]` from the tiles' `place` lines. `RoomSpec.cs`'s UV offsets are the check:
  they must come out equal (up to sign and the v-down convention; if the computed offsets differ from the hand ones by a
  whole convention, not a bug, ask before changing `RoomSpec` or the sample). If `samples/stone-room.carve` changes by a
  byte (it will gain the tiling mark on the tile owner, at least), the change is shown in the review with the reason, and
  scenario-room's frames are compared before and after; a changed frame goes to the person.
- **Tests.** Translation-only instances exact; a 90° turn about y (v exact on vertical faces, listed under `turned`);
  a turn about x (listed);
  owner and instance both offset; undo; replay; the stone room's offsets equal `RoomSpec`'s.
- **Description and docs.** One sentence in project_uvs's description (T-362 left at least 150 characters) and the
  detail in its `Reference`; `guide/uvs.md` and `guide/parts.md` (offsets now computed); D-8's *Shared UVs against
  anchored UVs* gains the rule and its `Enforced by` tests.

## Notes

- Decided at planning (the person, 2026-12-18): the anchor is a world point, each placement's offset set from it; v
  always lines up, u only for placements with no turn, and the result lists the rest.
- Runs in wave 3 beside T-363 and T-365: this task owns the instance path in `UvProjection` and `ProjectUvsTool` and the
  stone room; it does not touch `MaterialTools` or the repeat lookup (T-363's) or the corner sample.
- Stop and ask: `RoomSpec`'s offsets would have to change; a room frame changes; the engine-need-9 export interim (an
  instance whose offset differs gets its own shifted mesh) behaves differently with computed offsets.
- Decided by the orchestrator, a stop if wrong: a turned placement's offset comes from its translation alone, and the
  key is `turned`.
- Write down in As built: the result keys and what a turned placement shows.
