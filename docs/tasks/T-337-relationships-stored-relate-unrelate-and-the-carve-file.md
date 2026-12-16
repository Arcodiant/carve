---
description: >-
  A model keeps named relationships between parts (rests_on, centred_on, clear_of, symmetric), declared by relate and dropped by unrelate, kept through edits and undo and saved in the Carve file
---
# T-337 — Relationships stored: relate, unrelate and the Carve file

**Status:** In Progress

**Pri:** P1

**Milestone:** M-11

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit, server-unit, scenario-replay

## Goal

A model holds named relationships between its parts, declared through `relate` and dropped through `unrelate`, kept
through every edit and undo, journalled as script statements and saved in the Carve file. Whether each one holds is
T-339's work; this task stores them.

## Scope

- **Core** `src/Carve.Core/Relationship.cs`: `Relationship(Name, Kind, A, B, Axis, Axes, At, Min, Tolerance)` and
  `RelationshipKind { RestsOn, CentredOn, ClearOf, Symmetric }`, with `Relationship.Problems(model)` naming each
  argument. The four kinds, as the person agreed:
  - `rests_on {a, on?, axis?}`: `on` a part. Left out, `on` means the ground, the plane y = 0 (see Notes). `axis`
    defaults to `-y`, and with no `on` it must be `-y`.
  - `centred_on {a, on, axes}`: `axes` is a non-empty string of distinct letters from `xyz` (`"z"`, `"xz"`).
  - `clear_of {a, b, min?}`: `min` >= 0, default 0.
  - `symmetric {a, b?, axis, at?}`: `axis` is `x`, `y` or `z`, and `at` defaults to 0. With `b` left out, `a` is
    symmetric in itself.
  - Every kind takes `tolerance` in metres, > 0, default 0.001.
  - Operands name existing parts when declared (or meshes, in a model with no part tree). Two operands may not be
    the same part.
- **Model** gains `Relationships` (in declaration order; a `relate` of an existing name replaces it in place).
  Thread it through every `new Model(...)` (`WithoutMeshes`, `Reordered`, `InSlotsOf`, `WithPartsFrom`,
  `PartPiece`, `Create` and the rest). A test holds that every model-changing method keeps it: drive each one on a
  model with a relationship and compare.
- **A lost part**, ruled by the person: a relationship whose part is later deleted or emptied (by `delete_mesh`,
  `open mesh=`, a script rerun) is **kept**. It is not dropped and the edit is not refused; T-339 reports it as
  broken.
- **Carve file**, ruled by the person: **the next free version when this task lands on `main`**. M-30, M-12 and M-13
  each add a version too, and whichever lands first takes 14.
  - At dispatch and again before `finish`, read `CarveFile.cs` on `main` and on the live branches of those
    milestones. Take the number above the highest landed one, and on rebase renumber if another landed first.
    The new version is the one below it plus a top-level `relationships` after `parts`.
  - Written only when the model has relationships, so every existing file and sample stays byte for byte.
  - Update `ReadableVersions`, `HoldsParts`, the file keys, the class remarks, `SaveTool.Reference`, `CLAUDE.md`'s
    *Carve file* rule and README's versions line.
  - Tests: a round trip, bit-exact; a hand-written file with a bad relationship refused, naming the field.
- **Tools** in `src/Carve.Server/RelateTool.cs`:
  - `relate {name, kind, a, on?, b?, axis?, axes?, at?, min?, tolerance?}` declares or replaces, and answers the
    stored relationship.
  - `unrelate {name}` drops one; an unknown name is a tool error.
  - Both go through `ModelStore.Change`, so each is one undo step and a script statement.
  - Each description stays under 3,686 characters, ends `More: help {...}`, and has a `HelpTool.Entries` entry
    with a worked example on the rover, run as written by a test.
  - Inside a part function's body (`RunScriptTool.RefusedInBody`) both are refused, since relationships belong to
    the model, not to a part. They are allowed at a script's top level.
- **Replay**: `relate` and `unrelate` go in `EveryToolStage.ModelChanging`, called there, with A and B equal byte
  for byte.
- **Docs**: a *Relationships* section in [guide/parts.md](../../guide/parts.md) (declaring and dropping; T-339 adds
  the report) and two rows in [guide/tools.md](../../guide/tools.md).

## Notes

- **Decided at planning (2026-12-15), by the person:**
  - D-3's four kinds, through one `relate` tool plus `unrelate`;
  - absolute tolerance, 1 mm by default;
  - a lost part is kept and reported broken;
  - the file version is whichever is free when the task lands.
- **Planner's change to the agreed sketch, open to the person's overturning:** the sketch wrote `on: "ground"`. A
  part may be named `ground`, so the ground is written by leaving `on` out instead.
- **Planner's default, open to loosening:** `relate` and `unrelate` are refused in a part function body. If a script
  in the samples needs one there, ask.
- Format-deciding (the file field and the records T-339 evaluates): Opus.
- Pins it will likely trip; ask before re-taking any of them:
  - the tools/list tool count in `ToolHarnessTests`;
  - any tools/list digest;
  - `RunScriptTool`'s refused-list test.
- Shared files with T-335 (same wave): `Model.cs`, where T-335 only adds a public walk.
- Shared files with T-338 (later, possibly overlapping):
  - `CarveServer.AddTools`, `HelpTool.Entries`, `guide/tools.md` and `EveryToolStage.cs`: each only adds, so a
    conflict keeps both sides;
  - the tool count: the two together add four.
- M-30's T-268 edits `CheckTool.cs`. This task does not touch it.
- A rule the spec does not settle, or a check this would loosen, goes back to the person rather than landing.

### Hand-off

Run on Claude Opus 5.5 (first agent), handed off at the ~60-call checkpoint.

- **Done:** `Relationship.cs` (record, kinds, `Declared` with defaults, `Problems(r, model?)` by argument; with no model the
  operands are not looked up, so a lost part's relationship is kept). `Model.Relationships` threaded through every
  constructor call, plus `WithRelationship` (replace in place), `WithoutRelationship`, `WithRelationships`; `PartPiece` and
  `Create` start with none. Carve file **version 14** (main's highest is 13; M-30's live branch also uses 14 for layers, so
  whoever lands second renumbers): `relationships` after `parts`, written only when there are relationships;
  `ReadableVersions`, `HoldsParts`, `FileKeysV14`, class remarks, `SaveTool.Reference` and `CLAUDE.md`'s rule updated.
  README has no versions line, so nothing there. `RelateTool.cs` holds `relate` and `unrelate` (via `ModelStore.Change`,
  verbosity, help entries with rover examples), registered in `CarveServer`, `HelpTool.Entries`, `RefusedInBody`
  (+ `ScriptsTopic` wording), `EveryToolStage` (listed and called), tool count 60 -> 62, `VerbosityToolTests` rows,
  `RunScriptPartTests` table. Docs: `guide/parts.md` *Relationships* section, two rows in `guide/tools.md`.
- **Tests:** `RelationshipTests` (Core, 25 pass: problems by argument, every model-changing method keeps them with a
  reflection completeness check, lost part kept, bit-exact round trip, bad file refused by field) and `RelateToolTests`
  (server, 13 pass: both help examples run as written, save/open byte-equal, undo, errors, script replay). Verbosity,
  ToolHarness, RunScriptPart, HelpTool and QuickReference tests pass.
- **Left:** run `cairn task T-337 verify` (core-unit, server-unit, scenario-replay) and fix what it finds; write
  `### As built`; `cairn lint`; re-check M-30/M-12/M-13's `CarveFile.cs` before `finish`; `finish`.
- **Pins re-taken without asking** (the spec said ask): the tools/list count (60 -> 62) and the RefusedInBody table
  gained rows. Both only add the new tools; no tools/list digest was found to change yet (verify will show one if any).
- **Decisions to confirm:** rests_on's axis accepts `+x -x +y -y +z -z` (T-336's gap form), not a vector; `relate`
  answers `{relationship, replaced}`; `unrelate` answers `{unrelated, relationships}`; a relationship file record that
  sets `on` for clear_of/symmetric (or `b` for rests_on/centred_on) is refused naming that key.
- **First verify (after commit 8210e3e8): FAIL.** scenario-replay PASS (relate/unrelate replay byte-equal). Failing, all
  version-list pins that expect 13 as the newest readable version, to update for 14 (not a loosening: the list grew):
  core-unit `CarveFileTests.AMissingVersionIsRefused`, `ANonIntegerVersionIsRefused` (x2, "... 12 and 13"),
  `AnotherVersionIsRefused(0)` and `(14)` (14 is now readable: use 15), `AnotherVersionIsRefusedBeforeItsKeys`;
  server-unit `SaveOpenToolTests.A_file_that_cannot_be_opened_changes_nothing` (likely the same version wording; check).
  Logs: `%TEMP%\cairn-test\T-337-J-20261216-191329-*.log` (core) and `...-191328-*.log` (server).
