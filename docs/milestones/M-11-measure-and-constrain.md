---
description: >-
  An agent measures distances, gaps and overlaps, and declares relationships between parts that are re-checked after every edit
---
# M-11 — Measure and constrain

**Status:** Active

**One-liner:** *An agent measures distances, gaps and overlaps, and declares relationships between parts that are re-checked after every edit*

## What this milestone delivers

An agent checks a model with numbers instead of judging pixels. It measures the distance and gap between parts, overlap and clearance, and casts a ray ("what is directly below this wheel?"). It declares relationships the model keeps ("rests on", "centred on", "does not pass through", "symmetric in X"), and Carve re-checks each one after every edit and reports any that broke.

Content: a sample model with its relationships declared, an edit that breaks one so the report shows it, and descriptions with worked examples.

Plans against [D-3](../design/D-3-constraints-and-measurement.md).

**Depends on:** M-4 (queries and selections) and M-9 (relationships are between parts).

## Open at planning

- Which relationships come first, and how each is written as tool arguments.
- Whether a broken relationship is a warning on the edit, or refuses it.
- Tolerances: absolute in metres, or relative to the parts' size.
- One measuring tool with a kind, or a tool per measure.
- What overlap and clearance mean for open or non-manifold parts.

**Decided at planning (2026-12-15).**

- **Ruled by the person** (each the recommended option unless said):
  - **Relationships first**: D-3's four, through one `relate {name, kind, ...}` plus `unrelate {name}`. The kinds
    are `rests_on {a, on?, axis?}`, `centred_on {a, on, axes}`, `clear_of {a, b, min?}` and
    `symmetric {a, b?, axis, at?}`. Operands are part names in world space, or a mesh's name in a model without
    parts.
  - **Broken is a warning; the edit lands.** Every call that changes the model (undo, open and relate included)
    carries a `relations` block when the model has relationships. A `run_script` carries one block for the
    whole run. `check` reports broken relationships as warnings (`ok` false), and `get_parts` lists them with
    their state.
  - **Tolerances** are absolute metres, 1 mm by default, per relationship.
  - **Measuring** is `measure {kind: distance|gap|overlap|clearance, ...}` plus a separate `cast_ray`, both
    read-only.
  - **Open parts**: crossing surfaces are found on any mesh. "Inside" is tested only where the container is closed;
    otherwise the result says it was not tested, and `clear_of` notes it rather than breaking.
  - **Gap** is negative when the parts already cross, by how far `a` must back off, and null when `a` would never
    meet `b`.
  - **A lost part** (deleted or emptied) leaves its relationship kept and reported broken.
  - **Live geometry** only, never a kept level.
  - **Re-check budget**: 100 ms per edit on the stone room with 20 relationships, held by a regression-tier test;
    past it, ask.
  - **Carve file version**: whichever is free when T-337 lands (not the recommended "M-30 14, M-11 15"). M-30, M-12
    and M-13 add versions too; the first to land takes 14 and the others renumber on rebase.
  - **Content**: `samples/rover-related.carve`, the rover with six relationships, in a numbers-only
    `scenario-measure`. No new render look; `samples/rover.carve` stays byte for byte.
  - **Acceptance**: a fresh-agent round, pinned to Sonnet 5.5, with a plant.
- **The agreed report sketch** (the warning on an edit):

  ```
  move {"mesh":"Cab", ...}  ->
  { ...move's usual report...,
    "relations": {
      "held": 5,
      "broken": [
        { "name": "cab-seat", "kind": "rests_on", "new": true,
          "measured": {"gap": 0.05}, "tolerance": 0.001,
          "message": "Cab is 0.05 m above Chassis along -y" } ],
      "fixed": [] } }

  (no relationships declared -> no block, so every existing result is unchanged)
  check -> warnings gain "relation cab-seat: Cab is 0.05 m above Chassis along -y", ok false
  ```

  And the measuring sketch:

  ```
  measure {kind, a, b?, axis?}
   distance  {a,b}       shortest surface-to-surface distance, 0 when touching or
                         crossing; the two nearest points
   gap       {a,b,axis}  how far a moves along axis before it touches b; negative =
                         already crossing, by how far it must back off; null = never meets
   overlap   {a,b}       crossing face pairs (ids), and whether one lies inside the other
   clearance {a}         the nearest other part to a, and its distance
  cast_ray {origin, direction, reach?, ignore?}
   -> hits:[{part, mesh, face, distance, point, normal}] nearest first
  ```

- **Planner's changes and defaults, for the person to confirm or overturn:**
  - The sketch's `on: "ground"` becomes "`on` left out = the ground (y = 0)", because a part may be named `ground`
    (T-337).
  - The acceptance round uses a table with a leg 3 mm short instead of a cart with a floating wheel, because the
    rover's wheel and axle names are in the worked examples and would lead the agent (T-341). The plant is to be
    confirmed before round 1.
  - `relate` and `unrelate` are refused inside a part function's body (T-337).
  - "Contact is not crossing": surfaces cross only where one pierces the other by more than 1e-6 m (T-336), after
    M-9's ruling on coplanar contacts.
- **Checked at planning** on `samples/rover.carve` through carve's `get_parts` (world bounds only):
  - Cab and Mast sit on the Chassis top at y = 0.8;
  - the wheels' bottoms are at y = 0;
  - the Cab is centred on the Chassis in z;
  - Wheel_FL clears the Chassis by 0.02 in z;
  - Wheel_FR's bounds mirror Wheel_FL's across z = 0.

  So all six sample relationships hold as built. Not checked: the wheel's own vertices being symmetric in local x,
  which `front-pair` needs (T-339 checks it first).
- **Order:**

  | Wave | Task | Kind | Depends on | Files it owns |
  |---|---|---|---|---|
  | 1 | T-335 world-space parts, ray, distance, clearance | design-heavy (Opus) | — | `src/Carve.Core/Measuring/`, a public walk in `Model.cs`, `RayCaster.cs` |
  | 1 | T-337 relationships stored, relate/unrelate, file version | format (Opus) | — | `Relationship.cs`, `Model.cs` constructors, `CarveFile.cs`, `RelateTool.cs` |
  | 2 | T-336 gap and overlap | design-heavy (Opus) | T-335 | `src/Carve.Core/Measuring/` |
  | 3 | T-338 measure and cast_ray tools | concrete (Sonnet) | T-335, T-336 | `MeasureTool.cs`, `CastRayTool.cs`, `guide/asking-the-mesh.md` |
  | 3 | T-339 re-check after every edit, the related rover | design-heavy (Opus) | T-335, T-336, T-337 | `Measuring/Relations.cs`, `JournalledTool`, `CheckTool.cs`, `GetPartsTool`, `samples/rover-related.carve` |
  | 4 | T-340 scenario-measure | concrete (Sonnet) | T-338, T-339 | `scenarios/Carve.Scenario.Measure/` |
  | 5 | T-341 acceptance | round (Sonnet) | T-338, T-339, T-340 | its round folder, scripts and checks |

  Shared registration files (`CarveServer.AddTools`, `HelpTool.Entries`, `guide/tools.md`, `EveryToolStage.cs`,
  the tool count) only gain lines, so a conflict keeps both sides. `Model.cs` is touched by T-335 (a walk) and
  T-337 (a field), and also keeps both. M-30's T-268 edits `CheckTool.cs`, which T-339 also edits, only adding.

## Required tasks

- [ ] [T-335](../tasks/T-335-measuring-in-the-core-world-space-parts-rays-distance-and-clearance.md) — The Core measures between placed parts: a ray cast through the model, the shortest distance between two parts with its nearest points, and the clearance from a part to its nearest neighbour
- [ ] [T-336](../tasks/T-336-measuring-in-the-core-gap-along-an-axis-and-overlap.md) — The Core measures how far one part moves along an axis before it touches another (negative when they already cross) and whether two parts cross or one lies inside the other
- [ ] [T-337](../tasks/T-337-relationships-stored-relate-unrelate-and-the-carve-file.md) — A model keeps named relationships between parts (rests_on, centred_on, clear_of, symmetric), declared by relate and dropped by unrelate, kept through edits and undo and saved in the Carve file
- [ ] [T-338](../tasks/T-338-the-measure-and-cast-ray-tools.md) — measure gives the distance, gap, overlap or clearance between parts with the points they come from, and cast_ray lists what a ray through the model hits
- [ ] [T-339](../tasks/T-339-relationships-re-checked-after-every-edit.md) — Every model change reports which declared relationships are broken, which it broke and which it fixed; check and get_parts report them too, with the rover sample that declares six
- [ ] [T-340](../tasks/T-340-the-measure-scenario.md) — scenario-measure declares the rover's relationships through the tools, measures and casts rays worked from the geometry, breaks two relationships by edits and saves the related rover
- [ ] [T-341](../tasks/T-341-measure-and-constrain-acceptance-run.md) — A fresh agent declares a part tree's relationships from a brief with carve's tools alone, and finds and fixes a planted part that floats 3 mm

## Retrospective

Written 2026-12-19 by the orchestrator (Opus 5.5, claude-opus-5-5), before the person's go. The rebase onto `main`,
the refactor pass and the review come after it.

**As planned.**

- **Measuring is reachable.** `measure {kind: distance|gap|overlap|clearance}` and `cast_ray` (T-338) are read-only
  tools on the Core's `Measure` (T-335, T-336). They have `help` entries with worked rover examples, a *Measuring*
  section in `guide/asking-the-mesh.md` and rows in `guide/tools.md`.
- **Relationships are kept and re-checked.** `relate`/`unrelate` (T-337) store the four kinds in Carve file version 14,
  written only when a model has relationships. Every model change carries the agreed `relations` block (T-339), one
  per `run_script`; `check` warns and `get_parts` lists them. The re-check costs 5.9–6.3 ms per edit on the stone
  room with 20 relationships, against the 100 ms budget, held by `RelationsTimingTests` (regression tier).
- **Content:** `samples/rover-related.carve` (six relationships, all held, `front-pair` checked on the wheels'
  vertices), the numbers-only `scenario-measure` (T-340, five stages, every number worked from the geometry, four
  breaks each failing it), and `samples/rover.carve` unchanged.
- **Acceptance** (T-341, a fresh agent pinned to Sonnet 5.5): the person confirmed the table plant (Leg_BR 3 mm short)
  before round 1. Round 1 passed all 18 checks and was not led (the guard fact is shown able to fail; it caught
  `align`'s and `render`'s wording, now neutral). The agent declared 10 relationships, read `br-ground` and
  `back-mirror` broken from `relate`'s own `relations` block, moved only Leg_BR's foot vertices, and saw 10 held. It
  never called `measure`. Two `relate` description gaps it showed were fixed.
- **The order held**, with no rebase conflict between members.
- **Every member wrote break tables**, and each found tests that needed adding (T-335's corner-on-face and
  rod-through-cube, T-339's one-way `symmetric` and `open`).
- **`cairn milestone M-11 verify`** (2026-12-19): every check passes but `review`, written after the go. 7 of 7
  members done and merged; 41 suites pass (21 ran, 20 carried) on the second run.
- **Models:**

  | Member | Model | Agents (calls) |
  |---|---|---|
  | T-335 | Opus 5.5 | 1 (39) |
  | T-337 | Opus 5.5 | 2 (70, 13): one hand-off at the call checkpoint |
  | T-336 | Opus 5.5 | 1 (36) |
  | T-338 | Sonnet 5.5 | 1 (28) |
  | T-339 | Opus 5.5 | 2 (64, 57): one hand-off at the checkpoint, then stopped on B-23 |
  | T-340 | Sonnet 5.5 | 1 (35) |
  | T-341 | Sonnet 5.5 | 1 (44) |

  Sonnet held on all three concrete members with no rework.

**Not as planned.**

- **The person ruled, mid-milestone:**
  - `overlap` also counts a vertex strictly inside a closed part as crossing (T-336 found a cube sunk into one of the
    same footprint read as clear); T-339 built it as `PartOverlap.Crosses`, which `measure`'s `crossing` reads.
  - A part wholly inside a closed part is crossing for `gap` (negative), as T-336 built it.
  - T-339 finished with `--skip-verify` (2026-12-17), its only failure `RefineTimingTests` (B-23), which failed
    alone on the milestone without T-339 too (82.4 s, then 64.0 s against 60 s).
  - Then `RefineTimingTests` was skipped (2026-12-18), citing B-23, on the milestone branch. It reaches `main` with
    this milestone; until B-23 is fixed nothing times refine near its budget.
- **Waystone's filter, not the person:** wait for a quiet machine and rerun once before asking about B-23. The machine
  never went below 25% CPU in 90 minutes; the rerun failed (64.0 s).
- **Choices members made that the spec did not settle, for the person to confirm or overturn:**
  - T-335: `cast_ray` refuses `reach` ≤ 0 and a non-finite `origin`.
  - T-337: `rests_on`'s `axis` is one of `+x -x +y -y +z -z`; `relate` answers `{relationship, replaced}`, `unrelate`
    `{unrelated, relationships}`; a file record with a key its kind does not take is refused. The tool-count pin and
    the refused-in-body list were raised for the new tools without asking first.
  - T-336: two touching parts have gap 0 in either direction; a closed mesh wound inconsistently counts as open.
  - T-338: `measure` and `cast_ray` take no `verbosity`, against the spec's `verbosity?`, by the project's rule for
    read tools (a test holds it).
  - T-339: a relationship that did not exist before the call is neither `new` nor `fixed`; `rests_on` says "above"
    only along `-y`, "away from" otherwise; the held messages' wording. `GeneratedFileTests` leaves the version-14
    sample out of its versions-2-to-10 theory, as stone-room already is; `RelationsTests` holds it.
  - T-340: the Chassis widened by one symmetric `move` (two moves would break `cab-centre` between them); the
    both-breaks script lifts the Cab and moves Wheel_FL instead, since a script may not move a hand-made mesh.
- **A duplicate bug:** the orchestrator filed B-24 for the refine timing before finding B-23; it was dropped and its
  times added to B-23.

**Never verified.**

- No frames: the milestone adds no render look, so nothing was looked at.
- One acceptance round only; the agent's behaviour was not repeated, and it never exercised `measure` or `cast_ray`.
- Measuring cost on dense meshes: the inside test is every point against every triangle (T-336), measured only on the
  stone room.
- A mesh with every face deleted gets "has no geometry", but no test builds one (T-335).
- No test covers `CLAUDE.md`, `scripts/measure-round/` or the round scripts (verify's `uncovered` warning).

**Known and left.**

- B-23: refine timing over its bound, now skipped; fixing it takes the skip out.
- B-13: `scenario-patina` crashed again in the driver under `BuildBrdfLut` in the first milestone verify (job
  J-20261219-033648-7b48b7) and passed alone; recorded there.
- Carve file version 14 is also M-30's: whichever lands on `main` second renumbers on rebase.
- `cast_ray` lists hits at equal distance in part-tree order (the Chassis top before the Cab's underside at 1.2); its
  description says only "by part". One sentence would settle it.

**Test report** (`cairn test report --since 3d`): `core-regression` failed 10 times, all B-23, now skipped;
`scenario-patina` one flaky run and two fails, B-13. Nothing new to file.

**For the next plan.**

- Settle the shape of results for edge cases (touching, sunk, inside, open) at planning, from a worked case: three of
  the person's rulings here were about what "crossing" means.
- Say at planning when a spec argument clashes with a standing project rule (`verbosity` on read tools).
- An acceptance brief whose fix shows in the edit's own report will not exercise a read tool; give the round a fault
  only a measure finds if the measure tools are what is being accepted.

**After the go** (2026-12-19).

- **Rebase onto `main`** (Sonnet 5.5): no conflicts, nothing broken. **Refactor pass** (Opus 5.5): one part lookup,
  one tree-split helper and one axis parse shared across `Measure`, `MeasureGap` and `Relations`; no result changed.
- **Review, three rounds, all Opus 5.5:**
  - RV-161 (two reviewers, the Core and the whole diff): two Major findings in the crossing test, both fixed. Edge
    contact between offset stacked boxes read as a deep crossing. The inside test was points × triangles: 21.5 s
    per edit for two 2,048-face parts, now about 66 ms. Also fixed: sliding gap 0 when touching, the acceptance
    check's tolerance (a `weakened` negative), `open` reporting nothing new or fixed, the round files as
    `measure-unit` inputs, duplicate relationship names refused. Float noise at 100 m from the origin was skipped.
  - RV-162: a tilt under `Contact` read as crossing (now both the intersection depth and the plane-piercing depth
    must pass); `rests_on` held for any contact (it now needs a face of `on` facing against the axis); the timing
    tests now run in Release in a new regression suite, `core-timing`, with the budget at 100 ms.
  - RV-163: two findings of the same kinds, filed off the milestone on the person's call: B-26 (crossed thin planks
    with a micro-tilt read as crossing) and B-27 (`clear_of` on a dense part in a hollow part's cavity, about 1.4 s).
- **Rulings by Waystone's filter, not the person, for the person to confirm or overturn:** fix both RV-161 Majors in
  M-11 without raising the budget; gap 0 when touching along any axis; the acceptance tolerance check; `open` has no
  "before"; the crossing depth needing both conditions; `rests_on` requiring resting on top; timing in Release.
- **Departures by the fix agents, for the person to confirm:** `relate` replacing a relationship by name counts it
  as newly declared; `clear_of`'s search is bounded at `min + tolerance` only when one part is inside the other, so
  `wheel-clear` keeps its exact distance (the cause of B-27).
- **Known and left:** `core-timing`'s contained case has a Release median of 59–79 ms and single runs up to 97 ms, so
  it may flake under load; T-336's As built still describes the winding-number inside test, since replaced by
  ray parity (left as history).
