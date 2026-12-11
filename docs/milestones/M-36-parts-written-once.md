---
description: >-
  Script functions return parts that are placed many times as instances, with wall, prism and sweep generators and an export that keeps each part as its own node
---
# M-36 — Parts written once

**Status:** Active

**Depends on:** M-43, M-35, M-10

**One-liner:** *Script functions return parts that are placed many times as instances, with wall, prism and sweep generators and an export that keeps each part as its own node*

## What this milestone delivers

An agent writes a beam bay, a hinge or a window frame once, as a function that returns a part, and places it many times. A whole room comes from one script, in Carve alone, and reaches a game with each object still its own.

- Functions that return parts: pure, with no I/O, under the step and face budget, built at the origin and placed by the caller. `window(width, height, mullions=1)` sizes itself to its opening.
- Calls with equal arguments are instances of one part ([M-9](M-9-parts.md)), and a rerun rebuilds only the parts whose function or arguments changed.
- Generators for flat-sided building, each a tool and so a script statement: a wall with openings, a prism (a flat outline with holes, pushed out), and a sweep of an outline along a path. They wind outward, or inward where asked, and never mirror a UV.
- A scene export: one glTF node for each part, under the part's name, with one shared mesh for instances. Today every static part merges into the root, and only a part marked `moves` keeps a node.

Content: the stone room (walls with a window and a door, a beamed ceiling, a tiled floor), from one script with its part functions, rendered and exported with the door, beams and glass as named nodes.

Plans against [D-8](../design/D-8-scripts-the-call-journal-and-atomic-edits.md).

## Estimated size

About **8 tasks**, at the top of the range; the generators could be split off as a milestone before this one:

1. Part values and registered functions, with the cache by arguments.
2. Placement as M-9 parts and instances, and rerun by part.
3. The wall with openings.
4. The prism and the sweep.
5. The scene export mode.
6. The stone room, its script and its scenario.
7. The exported room read back through the engine's loader, node by node.
8. Acceptance: fresh agents build a room from a brief, then change one function and see every instance change.

## Why

The stone-room project's feature request (2026-11-22, items 1 and 7) and its session's summary of reusable functions. Its script had to get winding and UVs right by hand; its export merged the door, beams and glass into one mesh.

## Open at planning

- Mirrored placement (D-8, Open): refused, or its own mesh.
- Shared UVs against anchored UVs (D-8, Open): a wall whose courses must line up with its neighbour's cannot share UVs with it. Settle with [M-37](M-37-real-sizes.md).
- Which parts the scene export keeps apart: every part, or by a flag, as `moves` works today.
- Does the engine's loader keep a static node's name and transform? If not, that is an engine need.
- Interior shells: a room is seen from inside, so its generators wind inward and `check` must accept that ([M-23](M-23-quiet-on-dense-meshes.md)'s intent flags).
- Whether [M-10](M-10-shape-tools.md)'s primitives need anything more to be used from a function.

**Decided at planning (2026-12-02).** By the person unless marked otherwise:

- **Split** (Waystone's filter's answer, not yet the person's, for them to confirm or overturn). The wall, prism and
  sweep and the `interior` flag moved to [M-43](M-43-walls-prisms-and-sweeps.md), which this milestone depends on.
  The reason is CLAUDE.md's *Size by feedback*: the plan had come to 12 tasks, and the generators alone are a point
  where something can be tried.
- **Part functions.** A `part name(args, x = default) { tool statements }` block, whose body builds at the origin. A
  script-only `place(part: f(...), name:, parent:, translation:, rotation:, scale:, uv_offset:, keep:, moves:)`
  places it.
  - The first placement of a call owns the geometry. Every later call with equal arguments, equal by value, is an
    `instance_of` it.
  - `place` is the one statement that is not an MCP tool.
- **Subtrees.** A body may `place` children, named `placement/child` (`window_north/glass`). Every mesh the body makes
  is joined into the part's one mesh.
- **Mirrored placement**: refused, naming the fix (a second function, or `mirror` in the body). This settles D-8's
  *Mirrored placement*.
- **UVs**: part-local, in metres, never mirrored, and shared by instances. Each placement may carry a `uv_offset`, so
  courses line up while the base mesh stays shared. This settles D-8's *Shared UVs against anchored UVs* for M-36;
  M-37's anchor computes the offsets.
  - Export: an instance whose offset differs gets its own glTF mesh, as an interim. Engine need 9 (D-1): the loader
    documents no `KHR_texture_transform` and no per-node UV offset. This was found from the docs, not a probe; T-292
    probes it.
- **Export**:
  - `export mode: scene` gives every part a node.
  - A per-part `keep` flag gives a part its node in the default export, as `moves` does, without implying motion.
  - Instances share one glTF mesh.
  - The engine's `SplitParts` load keeps every mesh node, static or not, with its name and local TRS, and
    deduplicates shared meshes. That answers the open question from the docs: no engine need for static nodes.
- **Interior shells**: generators wind inward where asked, and the mesh records `interior`, which `check` accepts
  (built in M-43). The room uses it for a niche in the east wall.
- **Rerun key**: kept in the run's record in the file (Carve file version 13, T-289), so a rerun after reopening still
  skips unchanged parts. A rerun is byte-equal to a run from `clear`.
- **M-10's primitives** need nothing more: a body's meshes are joined into one.
- **Acceptance plant**: mirrored shutters. Brief 2 changes one function and every instance follows.
- **The stone room, agreed sketch** (seen from inside as cutaways, with no new render camera):

```
PLAN (looking down -y; x right, z down), metres

  x=-0.4  0                                 6  6.4
   +------[==window==]-----------------------+  z=-0.4
   |  NORTH WALL  (window: centre x=2.0,     |
   |   1.2 wide, sill y=1.0, 1.4 tall)       |
   +--+--------------------------------+-----+  z=0
   |  | floor: 12 x 8 tiles, tile(0.48)|     |
   |  |  at 0.5 m pitch, y 0..0.03     |  E  |  niche: east wall, centre z=1.2,
   |W |  (96 instances, one mesh)      |  A  |   0.8 wide, sill 1.0, 1.0 tall,
   |E |                                |  S  |   niche(0.8, 1.0, 0.4) inward
  door|  beams overhead: x=1,2,3,4,5   |  T  |
   |S |  running z=0..4 (5 instances)  |     |
   |T |                                |     |
   +--+--------------------------------+-----+  z=4
   |  SOUTH WALL (plain)                     |
   +-----------------------------------------+  z=4.4
  door: west wall, centre z=2.8, 1.0 wide, 2.1 tall
  walls 0.4 thick, 3.0 high; ceiling boards y=3.0..3.1
  beams 0.20 wide x 0.25 deep, y=2.75..3.0

PART TREE (each a glTF node in mode: scene)
  room
    shell                          (planner's addition, to confirm)
      walls: wall_north, wall_south, wall_east, wall_west
      floor: tile_0_0 .. tile_11_7  (uv_offset = position)
      window_north                 frame = sweep + mullion prism
        window_north/glass         pane(1.2, 1.4) prism
      door_west (keep)             prism slab 1.0 x 2.1 x 0.05
        door_west/handle           sweep on a bent path
      niche_east                   inward prism (interior)
    ceiling: ceiling_boards, beam_1 .. beam_5
```

- **Scry is the game** for T-295 (the person, 2026-12-02), in place of the model viewer.
  - Its scenes give cameras inside the room. It is a review look, not a gated check.
  - The scenes draw the room through the engine's `ModelParts` component, which draws each primitive in its own
    material. A `MeshInstance` would draw the first material only (D-1 row 10, Empyrean-Issues#94).
- **Order.** M-43 lands first.
  - Wave 1: T-288 (language) beside T-289 (file version 13).
  - Wave 2: T-290 (placement) beside T-292 (scene export).
  - Wave 3: T-291 (rerun by part).
  - Wave 4: T-293 (the room script).
  - Wave 5: T-294 (frames) beside T-295 (the room in a game).
  - Wave 6: T-296 (acceptance).
  - T-288 and T-290 are design-heavy (a public language API), so plan Opus members and room for a second agent each.

## Required tasks

- [ ] [T-288](../tasks/T-288-part-functions-in-the-script-language.md) — A script declares part functions, whose bodies call tools and may place children, and places what they return with place; calls are keyed by function and arguments
- [ ] [T-289](../tasks/T-289-carve-file-version-13-keep-uv-offsets-and-call-keys.md) — A part may be marked keep and carry a UV offset, and the record of a run keeps each part's call key, in Carve file version 13
- [ ] [T-290](../tasks/T-290-placement-and-instances-from-part-functions.md) — run_script builds each part function's call at the origin and places it, a repeat call with equal arguments as an instance, children named placement/child
- [ ] [T-291](../tasks/T-291-rerun-by-part.md) — A rerun rebuilds only the parts whose function or arguments changed, and keeps the rest as they were
- [ ] [T-292](../tasks/T-292-the-scene-export.md) — export mode scene writes every part as a named glTF node, keep gives a part its node in the default export, instances share one mesh and an offset instance gets its own
- [ ] [T-293](../tasks/T-293-the-stone-room-script.md) — samples/stone-room.carvescript builds the stone room from its part functions, and scenario-room runs it, checks its tree, reruns one function and saves it
- [ ] [T-294](../tasks/T-294-the-stone-room-in-frames.md) — scenario-room shows the stone room in cutaways, from below and close on its window, door and niche, every pixel worked from the geometry
- [ ] [T-295](../tasks/T-295-the-stone-room-in-a-game.md) — The stone room exported in scene mode is read back through the engine's loader node by node and drawn in Scry from inside
- [ ] [T-296](../tasks/T-296-part-functions-acceptance-run.md) — Fresh agents build a room from a brief with part functions, recover from a refused mirror, then change one function and see every instance follow

## Retrospective

Written 2026-12-09, before the person's go. The rebase onto `main`, the refactor pass and the review come after it.

**As planned.**

- **The claim holds on what was run.** A script declares `part` functions, places them with `place`, and calls with
  equal arguments become instances of one owner. A rerun rebuilds only what changed and saves the same bytes as a run
  from `clear`. `export mode: scene` keeps every part as a named node, and instances share one mesh:
  - `samples/stone-room.carvescript` builds the agreed room (116 parts) in 0.47 s. scenario-room checks its tree
    against a spec worked apart from the product, reruns it with the beam changed, refuses a mirrored placement, saves
    the committed sample byte for byte, frames it (12 frames, every probe worked from the geometry, contrast floor 25)
    and exports it in scene mode, read back through the engine's split load node by node (T-295).
  - `render_glb` of the exported room equals `render` from two sides, 0 differing pixels.
  - T-296's fresh agents, round 1 on Opus 5.5 and round 2 on Sonnet 5.5, passed 12 of 12 checks each: part functions,
    the right shutter by a `side` argument, brief 2 by one edit of the beam function. Ten negatives each fail exactly
    the checks they name.
- **The order held**: T-288 beside T-289; T-290 beside T-292; T-291; T-293; then T-294, T-295 and T-296 side by side
  (T-296 was ready with T-294 and T-295, so it did not wait for wave 6).
- **The `KHR_texture_transform` probe** (T-292) confirmed engine need 9: the loader ignores it, so an instance with a
  different `uv_offset` gets its own mesh, as planned.
- **`cairn milestone M-36 verify`** (2026-12-09, at `3a5a3695`): 9 of 9 members done and merged; 39 suites, 29 ran,
  9 carried, 1 failed (`core-regression`, below); `review` waits for the go.
- **A whole-milestone frame check** (Sonnet 5.5, contact sheets of the 17 room frames from the verify run) found no
  defect. The door sits on the floor in its opening, and `room-glb-x` is pixel-identical to `room-render-x`. Two faint
  things were noted and not traced: arc shading on the north wall in `room-glb-z`, and a pale sliver at the frame's edge
  in `room-window-slant`.
- **Models:**

  | Member | Model | Agents (calls) |
  |---|---|---|
  | T-288 | Opus 5.5 | 1 (45) |
  | T-289 | Sonnet 5.5 | 2 (63, 10): a hand-off at the call checkpoint |
  | T-290 | Opus 5.5 | 2 (80, 10): a hand-off at the call checkpoint |
  | T-291 | Opus 5.5 | 1 (56) |
  | T-292 | Sonnet 5.5 | 1 (41) |
  | T-293 | Sonnet 5.5 | 1 (68) |
  | T-294 | Sonnet 5.5 | 2 (62, 23): a hand-off at the call checkpoint, on a question |
  | T-295 | Sonnet 5.5 | 1 (42) |
  | T-296 | Sonnet 5.5 | 2 (58, 12): the second only to land a `finish` that had not |

  No rework was traced to the Sonnet members. Two agents ran 8 and 20 calls past the 60-call checkpoint.

**Not as planned.**

- **T-296's first `finish` reported a landing that had not happened.** Its rebase hit a conflict in `CLAUDE.md`'s test
  table against T-295 and aborted, leaving a local `cairn: finish T-296` commit; the agent reported `VERIFY PASS` and
  "landed". Checking `origin/milestone/M-36` for the merge caught it, and a second agent kept both rows and landed it.
- **The plant was never met.** Neither fresh agent tried a negative scale, because `help scripts`' refusal sentence
  names the fix (a second function or `mirror` in the body). The refusal was exercised only by the reference round.
  It is recorded as not met, not failed.
- **The person's rulings:** keep the `shell` group in the room's tree (T-293); a contrast floor of 25 for the room's
  shaded frames (T-294; Waystone's review timed out, asked directly).
- **Rulings from Waystone's filter, not the person, for the person to confirm or overturn:**
  - T-291: a part whose body places children always reruns its body, so a hand edit to a child cannot survive a
    rerun; unchanged children are still kept. "The body is not run" holds only for parts with no children. As a
    result T-293's beam rerun names seven placements as rebuilt (the five beams, `window_north`, `door_west`), not five.
  - T-294: the beams recoloured `#4E3320` and the niche's back wall `#B9B4A6`, for contrast, and the floor left to the
    person.
- **Choices members made where the spec was silent**, each in its `### As built`, taken in the strictest form:
  - T-288: a part must be declared before it is called; a `let` holding a part cannot be reassigned; `place` and part
    calls cannot stand in a `fn`; nesting has no depth limit of its own. A part named like the tool its body calls
    (`part wall` calling `wall(...)`) is refused as placing itself, so the sample's is `stone_wall`.
  - T-290: `parent` must name a placement made earlier in the run or body; `/` is refused in every placement name;
    the answer gives counts only. Its help example says "joist" and "head", as `ReferenceRound`'s guard forbids "beam"
    and "lintel" in help text.
  - T-292: scene mode keeps the file-named root; `keep` does nothing on a skinned export, with no warning.
- **Product fixes made in later members:** T-293 carried the generators' `tiling` mark through T-290's join (`check`
  warned of UV overlap on every placed mesh); T-294 fixed `render`'s `target` being checked against the previously
  shown part's bounds, with a test that fails without it.
- **`part` became a reserved word** (T-288): an existing script that used `part` as a name is now refused.

**Never verified.**

- **`core-regression`** failed in the milestone verify on `RefineTimingTests.A_refine_near_the_budget_takes_well_under_a_minute`
  (92.7 s), then alone twice with `--fresh` (71.9 s, 80.1 s). It fails the same on `main` at 0.26.5 (76.7 s), and M-36
  changed no refine code, so it is this machine's timing, not M-36. The bound was not loosened; it is for the person.
- **The door against its opening from inside** was not framed large; the cutaways are too small to rule out a hairline.
  T-295's Scry look saw a notch and a wedge there that Carve's own render does not show; Scry runs engine 0.137.3 to
  Carve's 0.129.0, and the difference was not traced.
- **The Scry frames** exist only inline (Scry writes no files); the person's pass renders them again. Traced lighting was
  not tried.
- **T-296's scene `.glb`** is checked as its JSON node list, not through the split load (T-295 covers that for the room).
- Each of T-294's breaks was run once. Two of T-293's three breaks fail on a `check` call naming an absent mesh rather
  than on their own note.
- `verify` warns that no suite covers `CLAUDE.md`, `scripts/prepare-parts-round.ps1` or
  `scripts/run-parts-functions-negatives.ps1`; the round scripts were run by hand.
- The niche reads poorly from inside in the cutaways and in Scry, and the floor's tile grid does not read at a
  distance in Scry. Judged by eye only; no check holds either.

**Known and left.**

- Material order is now restored by `Model.Reordered` (RV-157 P6). Two exceptions to "a rerun is byte-equal to a run
  from `clear`" remain, accepted by the person (2026-12-11, RV-158 R2) and recorded in D-8: what the script does not
  own (a hand-made mesh, material or part) stays, and in a script that does not start with `clear()` a material it
  once defined and no longer does stays, as in M-35.
- `replaced` in `run_script`'s answer still lists a kept owner's mesh (T-291).
- A whole-unit `uv_offset` (`define_part`'s help example, `[1, 0]`) draws the same as none in the checker look, which
  repeats each unit; the regression test shows the shift with `[0.5, 0]`. Left as the spec words it.
- A `NullReferenceException` in `MeshReport.Create` is logged on renders of a part-only model (T-295). M-43 saw the
  same and did not trace it. Not filed.
- **Test report** (`cairn test report --since 8d`): `core-regression` 9 flaky and 14 failed, the refine timing test
  above; `server-unit` 2 flaky. `patina-regression` is still the costliest suite (20,498 s) and caught one failure in
  the span. Nothing new to file beyond the timing test, which is for the person.
- `finish` left the folders `D:\Repos\carve\branches\task\T-288` to `T-296` behind, each its agent's working
  directory; git no longer tracks them. A stray `D:\Repos\carve\branches\task\T289msg.txt` is T-289's commit message.

**For the next plan.**

- **An orchestrator checks a member's landing on the container branch, not its report.** `VERIFY PASS` before a
  `finish` that then aborts reads exactly like a landing.
- **A plant whose fix is printed in the refusal and in help is not met.** If the recovery is the thing being tested,
  the help must not pre-empt it; decide at planning which of the two matters.
- **Frame a joint the spec cares about** (the door in its opening, the niche from inside) in a close frame of its own,
  not only as a part alone and in a wide cutaway.
- **Give the refine timing test a decision** before the next milestone verify: it no longer passes alone on this machine.

**After the go** (2026-12-10 to 2026-12-11).

- **Rebase onto `main`** (Sonnet 5.5), over B-22 and 0.26.5: no conflicts; every suite ran and passed but `core-regression`.
- **Refactor pass** (Sonnet 5.5): the UV shift shared by drawing and export (`MeshUvs.Shifted`); `define_part`'s and
  `place`'s flag and `uv_offset` parsing shared (`PartToolSupport`); the key printer's join and the file reader's flags
  each one helper; dead code in the room scenario. No behaviour, error text or call key changed.
- **Review**: four rounds, every reviewer Opus 5.5.
  - RV-157 (four reviewers, by area: the script language; file format, placement and rerun; export, scenarios and
    acceptance; the whole diff): 26 findings, 4 Major, all fixed by three fixers (Opus 5.5 for the language and for
    placement, Sonnet 5.5 for export and scenarios). The Majors: a non-finite part argument escaped the run as an
    exception; an unchanged rerun after `clear()` lost a kept body's materials; `detach` of a placed owner was overwritten
    silently on rerun; a body could `displace` from a graph file the key does not cover (bodies now refuse every file
    read). Also: `Model.Reordered` restores material order; a re-placed part keeps its slot; the shutter check that could
    never fail now needs a handed shutter; an export is refused when a part has the file's name; `r.part` reads again;
    D-8 settles mirrored placement and shared UVs.
  - RV-158 (two reviewers): 4 Minor, all fixed. R1: after the P2 fix, detaching an only child let the parent be kept;
    whether a part places children is now read from its declaration. R2, S1, S2: docs.
  - RV-159: 1 Minor, fixed: R1's walk recursed on an else-if chain, so a 100,000-arm chain crashed the server.
  - RV-160: 1 Nit (no test puts a `place` in an `if` arm), filed off-milestone as
    [T-309](../tasks/T-309-a-test-that-a-place-in-an-else-if-arm-or-final-else-marks-a-part-as-placing-children.md)
    after four rounds on the keep path, as the person prefers for recurring Nits.
- **The person's ruling after the go**: both exceptions to a rerun's byte-equality with a run from `clear` stand
  (what the script does not own; a material a no-`clear()` script no longer defines), recorded in D-8.
- **Rulings from Waystone's filter after the go**, for the person to confirm or overturn:
  - a detached placed owner's instances stay the script's, and a rerun that no longer places the owner makes the next
    placement of its call the owner (RV-157 P2; D-8);
  - the refine timing test: filed as [B-23](../bugs/B-23-refine-timing-test-runs-past-its-60-s-bound-on-this-machine-on-main-too.md),
    its bound and tier unchanged, and M-36 finished past that one suite. It failed alone with `--fresh` on 2026-12-11
    (64 s, its suite's only failure) and in the final verify (80 s), and fails the same on `main` at 0.26.5; M-36
    touches no refine code. cairn has no per-suite waiver, so `finish` ran with `--skip-verify` after a verify whose
    every other check passed, the review current at RV-160.
- **Never verified after the go**: E3's UV-shift test and E4's reflection probe were judged by reading to fail without
  their fixes, not run so; the round scripts after E1's and E6's changes ran once (negatives 14 of 14); no frame was
  looked at again after the fixes (`scenario-room` passed).
