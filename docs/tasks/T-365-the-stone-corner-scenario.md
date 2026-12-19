---
description: >-
  scenario-corner: the stone corner built through the tools and seen from outside, inside and close on the corner and the window reveal, every course worked from the geometry and the texels
---
# T-365 — The stone corner scenario

**Status:** Open

**Pri:** P1

**Milestone:** M-37

**Batch:** — (standalone)

**Depends on:** T-362

**Verify:** server-unit

## Goal

The stone corner is seen as the game would draw it, and the frames prove what the milestone promises: courses at the
same heights round the outside corner, along wall A's end face and into the window's reveals; boards running down the
door and along the beam. Every check is worked from the geometry and the texels, and every check is shown failing.

## Scope

- **Project.** `scenarios/Carve.Scenario.Corner` (the scenario rules in CLAUDE.md), stages in `CornerStages.cs`, each its
  own file. Suite `scenario-corner` (regression) in `tests.json`; join `Carve.slnx`; CLAUDE.md's Layout gains its row.
  Size it up front: if the frames run past about 300 s, split the stages into two suites as T-172 did. Add the new
  suite to this file's **Verify:** line once it is in `tests.json`.
- **Build stage.** Copy `samples/stone-corner.carvescript` and `samples/graphs/old-wall/` and `planks/` (PNGs and
  `material.json`) into the run folder, keeping their relative paths, so the script runs whether it names slots or uses
  `from` (T-363 switches it in this wave). `run_script` from `clear`; `check` silent on every mesh; the result's
  `repeats`; save and compare with `samples/stone-corner.carve` by content.
- **Frames** (the agreed sketch; outside is −x, −z; each shaded frame holds a luma spread of at least 25, as the room's):
  1. outside three-quarter from −x −z and above: both outer faces, the window and the door opening;
  2. straight on wall A's outside (`front`-like, from −z);
  3. close on the outside corner (zoom 4), both faces in sight at a slant;
  4. close on the window's reveals from outside at a slant (zoom 4), a side reveal and the sill in sight;
  5. inside three-quarter from +x +z: the beam along x and the door leaf's inner face;
  6. close on the beam (zoom 4) from below at a slant;
  7. the checker look of frame 3 (the checker reads the UVs themselves, so a course break shows as a step);
  8. a six-view sheet.
  Each frame gets a positive check: the window only in A and the door only in B, so a mirrored camera fails.
- **Checks, worked apart from the product.** Link the Room's ray test and look (`RoomLook.cs`, `RoomSolid.cs` or the Cuts'
  ray test) and the Crate's `ColourRule.cs` and M-7's `MaterialsSampler.cs` rather than writing new ones. From
  `get_mesh`'s positions and UVs and the committed PNGs: (a) on frames 1 to 4, sample pixels just above and below the
  predicted mortar lines (bricks' rows: 8 per repeat, so every 0.15 m at repeat 1.2) on both faces either side of the
  corner and of each reveal edge, and hold that the mortar is darker on the same world heights on both sides; (b) on the
  checker frame, the cell rule on both faces; (c) on frames 5 and 6, the board gaps (planks: 8 per repeat along u) run
  along the beam's length and down the door. Tolerances in texels, not metres (M-42).
- **Breaks** on the scenario side only, `CARVE_CORNER_BREAK`: `anchor` (wall B's v shifted by half a course before
  sampling), `repeat` (the expected texels at 1 m), `grain` (the beam's expected grain across), `mirror`; each must fail
  its check, written to `breaks.tsv` with a Caught column.
- **Review of frames.** A separate subagent opens every frame itself and reviews it against the sketch; the frames
  become the baseline on that review. No sound or motion is added, so no real-time pass is needed.
- **Docs.** CLAUDE.md's Layout row; `guide/uvs.md`'s World projection section may link a frame only if the guide
  already links frames (check; else nothing).

## Notes

- Decided at planning (the person, 2026-12-18): the layout as sketched in M-37's file, stone old-wall at 1.2 m, wood
  planks at 0.8 m.
- Work every probe through the geometry and the ray test **before** the frame list is fixed; put every miss (a probe
  out of sight, a face too narrow at a zoom) to the person in one question rather than moving a frame on your own.
- Reads the sample but never edits it or the script (T-363 owns the script in this wave; T-364 the stone room).
- Look-heavy: plan for the frame checks to take most of an agent; split the frame review out as its own agent.
- Stop and ask: a probe needs a tolerance loosened; the sample's bytes do not match.
