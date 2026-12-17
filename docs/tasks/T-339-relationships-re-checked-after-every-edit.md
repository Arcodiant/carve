---
description: >-
  Every model change reports which declared relationships are broken, which it broke and which it fixed; check and get_parts report them too, with the rover sample that declares six
---
# T-339 — Relationships re-checked after every edit

**Status:** In Progress

**Pri:** P1

**Milestone:** M-11

**Batch:** — (standalone)

**Depends on:** T-335, T-336, T-337

**Verify:** core-unit, core-regression, server-unit, scenario-replay

## Goal

Carve re-checks every declared relationship after every change to the model and reports what is broken in that
call's result, as the person agreed in the sketch. `check` and `get_parts` say the same. The rover with six
relationships is the sample it is shown on.

## Scope

- **Core** `src/Carve.Core/Measuring/Relations.cs`: `Relations.Evaluate(model)`, giving one state per relationship
  `(Name, Holds, Measured, Message)`, on each part's live geometry (never a kept level). The rules:
  - `rests_on` holds when `Measure.Gap(a, on, axis)` is within ±tolerance, or with no `on`,
    `Measure.GapToGround(a)` is. When the gap is null, the message says `a` is not over `on`. Measured
    `{gap}`; message `"Cab is 0.05 m above Chassis along -y"` or `"... 0.01 m into ..."`.
  - `centred_on` holds when, on each listed axis, the centres of the two parts' world bounds differ by at most the
    tolerance. Measured `{offset:{z:...}}`.
  - `clear_of` holds when the surfaces do not cross, neither part is inside the other, and, with `min`, the distance
    is at least `min` - tolerance. Measured `{distance}`. Containment not tested (an open container) is a `note` on
    the state, not a break.
  - `symmetric` holds when every placed vertex of `b` lies within the tolerance of the mirror of some vertex of `a`
    across `axis = at`, and the reverse; `b` left out means `a` against itself. Measured `{worst}`, the largest such
    distance. Use a spatial hash, not `Symmetry.Close`'s O(n·m) search (its `shortcut:` comment says so).
  - A part that no longer exists or has no geometry: broken, with the message `"part Cab does not exist"` or
    `"... has no geometry"` (the person's ruling).
- **After every model change**, as ruled: every call that changes the model carries a `relations` block when the
  model has any relationship, and none otherwise, so every existing result is unchanged. Fields:
  - `held`: a count;
  - `broken:[{name, kind, new, measured, tolerance, message}]`;
  - `fixed:[names]`.

  `new` marks a relationship broken now that held before the call, and `fixed` lists those that held now but not
  before. Which calls:
  - every tool that pushes an undo step, `relate` and `unrelate` included, through one hook in
    `JournalledTool.InvokeAsync` (no tool edited one by one);
  - `undo` and `open`;
  - a `run_script` carries one block for the whole run, never one per statement, so the hook is skipped inside a
    batch;
  - at verbosity `silent`, no block.

  Cache the last states against the model instance, so "before" costs nothing.
- **`check`**: each broken relationship is a warning `"relation cab-seat: Cab is 0.05 m above Chassis along -y"`,
  making `ok` false, beside `EnvelopeWarnings`.
- **`get_parts`**: a top-level `relationships:[{...declared fields, holds, measured, message, note?}]` beside
  `parts`.
- **Budget**, ruled 100 ms: a `regression`-tier Core test times `Evaluate` on `samples/stone-room.carve` with 20
  relationships declared over its parts, in the style of `RefineTimingTests`. If it is past 100 ms per edit, ask
  the person before caching or narrowing what is re-checked; do not raise the number.
- **Content: `samples/rover-related.carve`**, the rover with these six (names as given), written through Core by a
  test (`CARVE_WRITE_RELATED_SAMPLE=1` rewrites it, as `ShapeSamplesTests` does) and kept by content:
  1. `cab-seat`: rests_on Cab on Chassis;
  2. `mast-seat`: rests_on Mast on Chassis;
  3. `wheel-down`: rests_on Wheel_FL on the ground;
  4. `cab-centre`: centred_on Cab on Chassis, axes `z`;
  5. `wheel-clear`: clear_of Wheel_FL and Chassis, min 0.01;
  6. `front-pair`: symmetric Wheel_FL and Wheel_FR, axis `z`.

  All six hold as built. `samples/rover.carve` stays byte for byte.
- **Worked example** in `relate`'s `help` entry: the six declared, then `define_part` moving Cab's translation
  to [0.5, 0.85, 0]. The result's block shows `cab-seat` broken and `new`, with gap 0.05, and the rest held. It is
  run as written by a test.
- **Docs**: the report, `check` and `get_parts` added to [guide/parts.md](../../guide/parts.md)'s *Relationships*
  section; the `get_parts` and `check` rows in [guide/tools.md](../../guide/tools.md) if their `help` pointers
  change.
- **Tests**:
  - every rule held and broken on hand-made parts;
  - the lost part;
  - `new` and `fixed` across a break and its `undo`;
  - one block for a `run_script` of three breaking statements;
  - no block on a model without relationships (an existing result compared byte for byte);
  - the six on the rover;
  - a break table in the milestone's evidence folder, each check shown failing against a wrong rule.

## Notes

- **Decided at planning (2026-12-15), by the person:**
  - warn, never refuse;
  - every model change carries the block, `run_script` once;
  - live geometry only;
  - absolute tolerance, 1 mm by default;
  - a lost part is broken, not dropped;
  - a 100 ms re-check budget on the stone room with 20 relationships.
- **Checked at planning on the rover's world bounds only** (get_parts, 2026-12-15):
  - Cab and Mast bottoms are at y = 0.8, the Chassis top is at 0.8;
  - Wheel_FL's bottom is at y = 0;
  - Cab z -0.5..0.5 inside Chassis z -0.6..0.6, centred;
  - Wheel_FL's inner side is at z = 0.62, against the Chassis side at 0.6;
  - Wheel_FR's bounds mirror Wheel_FL's across z = 0.

  `front-pair` also needs the wheel's own vertices to be symmetric in local x, since Wheel_FR is Wheel_FL turned
  half a turn about y. Check that by vertices before anything is built on it, and if it fails, ask the person
  rather than change the sample's relationship.
- Design-heavy (the after-edit hook and what `new` means), on decided records: Opus, planned as two agents (Core
  rules and the sample, then the hook, `check` and `get_parts`).
- Pins it will likely trip; ask before re-taking any of them:
  - `check`'s and `get_parts`' worked examples;
  - any byte-compared result in `server-unit` (none should move, since a model without relationships gets no
    block);
  - `PartToolsListTests`' digest if a description changes.
- M-30's T-268 edits `CheckTool.cs`. A conflict there only adds, so keep both sides.
- A rule the spec does not settle, or a check this would loosen, goes back to the person rather than landing.

### Hand-off

Written by the first agent (Claude Opus 5.5) at the ~60-call checkpoint. No subagents, no images, no captures (none needed:
no frame changes).

- **Done and committed:**
  - The person's Overlap ruling (2026-12-17): `PartOverlap` gains `Crosses` (a crossing face pair, or a vertex or triangle
    centre of one strictly inside the other where that one is closed, as `Gap` counts it; not run against an open part).
    `measure`'s `crossing` now reads `Crosses`; its description and `guide/asking-the-mesh.md` say so. The sunk cube of the
    same footprint is asserted in `MeasuringGapOverlapTests` (0 pairs, `Crosses` true), plus wholly-inside (true) and the
    open container (false, not run).
  - `src/Carve.Core/Measuring/Relations.cs`: `Relations.Evaluate(model)` -> `RelationState(Name, Holds, Measured, Message, Note?)`,
    cached per model instance (`ConditionalWeakTable`); symmetric by a spatial hash (cells the tolerance wide). `Measure` gained
    internal `Placed` overloads (`Gap`, `Overlap`, `Between`, `Placement`, `Points`); public behaviour unchanged.
  - Hook in `JournalledTool.InvokeAsync` (`Journal.cs`): after a call that pushed a step, or `undo`, not inside a batch, not an
    error, not at `silent`, `RelationsReport.Add` splices `,"relations":{...}` before the result's closing brace (so the rest is
    byte for byte). `ModelStore.InBatch` added. `RelationsReport.cs` is linked into `Carve.Server.Tests.csproj` (it compiles
    `Journal.cs` directly).
  - `check` warnings `relation <name>: <message>` (one additive `.Concat` in `CheckTool.cs`); `get_parts` adds `relationships`
    only when the model has some. Descriptions of check and get_parts gained one sentence each; relate's `Reference` gained
    step 8 (define_part Cab to [0.5, 0.85, 0]), `RelationsText` and `Step8Relations`.
  - `samples/rover-related.carve` written through Core by `RelationsTests` (`CARVE_WRITE_RELATED_SAMPLE=1`); all six hold,
    `front-pair` checked by vertices. `GeneratedFileTests`' v2-10 sample theory excludes it (a v14 file, like stone-room).
  - Docs: `guide/parts.md` *Whether they hold*; `CLAUDE.md` `samples/` row. `guide/tools.md` unchanged (no help pointer changed).
  - Tests: `RelationsTests` (Core unit, 8), `RelationsTimingTests` (Core regression), `RelationsReportTests` (server unit, 5).
- **Measured:** `Evaluate` on the stone room with 20 relationships (5 of each kind) on a fresh model instance: median 5.9 to
  6.3 ms (Debug, this machine). No caching of placed parts needed.
- **Checked:** the last `cairn task T-339 verify` (before the commit) passed server-unit, scenario-replay and the other suites;
  core-unit failed only on `GeneratedFileTests` for the new sample (fixed since, passes locally); core-regression failed only
  on `RefineTimingTests` (72.8 s under load, the known flake: rerun with `--fresh`, do not loosen).
- **Left:**
  - the break table in `D:\Repos\carve\branches\milestone\M-11\artifacts\T-339\` (each check shown failing against a wrong
    rule: plant e.g. rests_on ignoring tolerance, centred_on on one axis only, clear_of on face pairs only (the sunk cube),
    symmetric one way only, lost part dropped, `new` read as "broken now", block per statement in run_script, block at silent);
  - `cairn task T-339 verify` clean, then `### As built`, commit, `cairn lint`, `cairn task T-339 finish`.
- **For the person (spec did not settle; picked, not yet asked):** a relationship not declared before the call (just declared
  by `relate`, or arriving with `open`) is neither `new` nor `fixed`; `rests_on`'s message says "above" only for axis `-y`,
  "away from" for other axes; holding messages ("Wheel_FL is 0.02 m from Chassis") are this agent's wording.
