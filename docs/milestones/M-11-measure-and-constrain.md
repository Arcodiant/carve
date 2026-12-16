---
description: >-
  An agent measures distances, gaps and overlaps, and declares relationships between parts that are re-checked after every edit
---
# M-11 — Measure and constrain

**Status:** Planned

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
