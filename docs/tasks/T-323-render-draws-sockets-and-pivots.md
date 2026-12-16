---
description: >-
  render's sockets argument draws each socket as a named RGB tripod and each pivot as a cyan axis with its limits arc, through the model
---
# T-323 — render draws sockets and pivots

**Status:** Open

**Pri:** P1

**Milestone:** M-13

**Batch:** — (standalone)

**Depends on:** T-320

**Verify:** server-unit, server-regression, scenario-parts, scenario-rig, scenario-crate

## Goal

An agent sees where its sockets sit and which way its parts turn, drawn over the model in the look it already asked for.

## Scope

- **`render` gains `sockets: true`.** It is drawn on the engine's screen primitives after the frame, depth-free, as
  `BoneOverlay` draws bones (T-39), so a socket inside the cab still shows. This is the agreed look (the person,
  2026-12-15; the sketch is in M-13's file).
  - **A socket** is a tripod of three lines from its model-space origin along its local +x (red), +y (green) and +z
    (blue), with its name beside it on the label path `bone_labels` uses.
  - **A pivot** is:
    - a cyan line through the part's origin along its axis, both ways;
    - a cyan dot at the origin;
    - with limits, a cyan arc about the axis from `min` to `max`, starting from the part's local direction
      perpendicular to the axis. Name that direction in the description's `Reference`.
  - Arm and axis length is a fixed fraction of the frame's framed width, so the markers read at every zoom. Choose the
    fraction, line width and dot radius from a measured frame. Write them as constants beside `BoneOverlay`'s.
- **Works with every view, `views` sheet, `part`, `target`, zoom and pose.** A posed model draws its sockets where the
  posed parts are, as `bones` does.
- **On a model with no sockets or pivots, the frame is byte-identical** to the same call without the argument. Say so
  in the result.
- **The description** gains one sentence, at most about 70 characters (`render` was 3,609 of 3,686 at planning), that
  points to `help`. Everything else goes in `RenderTool.Reference`.
- **User docs:** the `guide/` page on looks, and `render`'s row in `guide/tools.md`.
- **Tests:**
  - `server-unit`: the plan, `SocketOverlay.Plan` (pure CPU, like `BoneOverlay.Plan`), worked by hand: the tripod
    ends, the axis ends, the arc's points at min, mid and max, and the label positions, for a known camera.
  - `server-regression`: frames of a small model built through the Core (no tool needed, since T-321 runs alongside)
    with two sockets and a limited pivot. Check every tripod arm's colour near its projected end and the cyan at the
    arc's middle, using the precedent of `ChainBones.Magenta` and `RigScenario.MagentaNear`. Take them from the corner
    view, from `+y`, and from a `views` sheet.
  - Each check is shown failing on a broken plan: arms swapped, the arc mirrored, the overlay drawn in part space.
- **Byte-identity:** every existing frame in every frame suite hashes the same, by job id from `cairn test artifacts`.

## Notes

- **Placeholder content stands in here.** The test model is this task's own. The rover's frames are T-324's.
- **Colours:** the checker look uses cyan, red, green and blue among its column hues, so the overlay's checks are on
  the shaded look only. Say so in the `Reference`, and don't bend the colours.
- **Pins:** every existing frame's hash, and `PartToolsListTests`' digest (only `render`'s description may move). Ask
  before re-taking either.
- **File ownership in its wave:** `RenderTool.cs`, `RenderComposition.cs`, `RenderSystem.cs` and a new
  `SocketOverlay.cs`. M-30's T-269 also edits `RenderTool.cs` (a layer or mask alone). Rebase onto `main` before
  `finish` and keep both sides.
- **Work:** the line and arc rules are drawn and checked at three sizes, so plan two agents (Opus 5.5): the plan and
  overlay, then a frame-review agent that opens the frames itself.
