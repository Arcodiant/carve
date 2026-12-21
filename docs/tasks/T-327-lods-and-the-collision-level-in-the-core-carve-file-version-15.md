---
description: >-
  A model holds LODs as cuts through its part tree (a part or a depth to a kept level, or a part dropped), each with a triangle budget, and the level its collision mesh comes from, saved in the next free Carve file version
---
# T-327 — LODs and the collision level in the Core and the Carve file

**Status:** In Progress

**Pri:** P1

**Milestone:** M-12

**Batch:** — (standalone)

**Depends on:** T-265

**Verify:** core-unit, server-unit

## Goal

A model in `Carve.Core` holds its LODs, each a list of cuts through the part tree with a triangle budget, and the
kept level its collision mesh comes from, and the Carve file keeps both. Every later member of M-12 builds on the
types, the resolution rule and the format this task lands.

## Scope

- **Types, in `Carve.Core`** (a new `Lod.cs` beside `Part.cs`):
  - `LodCut`: exactly one of `Part` (a part name) or `Depth` (0 or more; a top-level part is depth 0), and exactly
    one of `Level` (0 or more) or `Drop` (true).
  - `Lod(int Number)`: `Budget` (triangles, > 0, or null) and `Cuts` (ordered). LOD 0 is the live model: it has no
    cuts and may carry a budget.
  - `Model.Lods` (by ascending number) and `Model.CollisionLevel` (null, or a level 0 or more).
- **The rule that draws an LOD**, `Model.LodMesh(part, n)` / `Model.CombinedAtLod(n)` (or names of the same shape as
  `LevelMesh` / `CombinedAt`; name them in `### As built`):
  - A cut `{part: P, level: L}` covers P and every part under it. `{depth: d, level: L}` covers every part at depth d
    or deeper. A covered part draws its newest kept level ≤ L (an instance shows its source's, as `LevelMesh` does).
    A covered part with no level ≤ L is not drawn, as the level rule already has it.
  - `{part: P, drop: true}` leaves P and its subtree out of the LOD.
  - A part no cut covers draws live.
  - Where cuts overlap, the coarsest wins: a drop beats any level, and a lower level beats a higher one.
  - `Model.LodTriangles(n)`: the triangles the LOD draws, instances counted, as export's limits count what is drawn.
- **Rules**, each a problem by field, as `Part.Problems` and `Model.PartProblems` report them:
  - LOD numbers are contiguous from 1 (LOD 0 may be absent or carry a budget only), because Empyrean refuses a group
    with a gap (geometry docs, *Mesh LOD groups*). Defining LOD n needs LOD n-1 (or n is 1), and only the highest
    LOD can be removed.
  - A cut naming a part the model lacks is refused where it is defined. A part removed or renamed after it is
    defined is not refused: the LOD keeps the name, and `T-328`'s `check` warns of it. Say in `### As built` which
    edits can do that.
- **The collision mesh**, `Model.CollisionParts()` or the equivalent: each part with a kept level ≤ `CollisionLevel`,
  that level's mesh placed in model space at rest, instances each their own entry. Parts with none are left out.
- **The Carve file**:
  - top-level `lods` and `collision` keys, written only when present, so every existing file saves byte for byte
    as before;
  - the version is the next free one **at dispatch**: read `CarveFile.cs` on `main` and on the live branches of every
    Active milestone first. At planning M-30's `task/T-265` held version 14 uncommitted, so this would be 15. M-13's
    T-320 chooses its version the same way, so whichever lands second takes the next number;
  - update `CarveFile.ReadableVersions`, `HoldsParts`, the class remarks and `CLAUDE.md`'s *Carve file* rule;
  - the reader holds the file to the same rules as the types, and refuses an unknown key under `lods` or `collision`.
- **Tests (`core-unit`)**:
  - the rule worked by hand on a small tree: a part cut, a depth cut, a drop, overlapping cuts (coarsest wins), an
    instance under a cut and one outside it, and a part with no level ≤ L;
  - `LodTriangles` on `RoverSpec.Model` with a cut, counted by hand;
  - every refusal by field, on the types and on the file reader;
  - a round trip that is bit-exact;
  - undo keeps them (on `ModelStore`, in `server-unit`);
  - every committed `samples/**/*.carve` rewrites byte for byte;
  - a hand-written file of the new version with a bad cut is refused, naming the field.

## Notes

- **Design-heavy: this task decides the format and the Core API that T-328, T-329 and T-330 build on.** Plan it on
  Opus, as two agents: the types and the rule, then the file.
- **It waits for M-30's T-265 to land on `main`.** M-12 as a whole starts after M-30 has landed (the person,
  2026-12-15).
- **Write down for the dependants**, in `### As built`:
  - the version number taken, and why;
  - the exact JSON shape, with an example;
  - the names of the LOD and collision helpers;
  - which edits leave a cut naming a missing part.
- **Decided at planning** (the person, 2026-12-15):
  - LODs and the collision level live in the model, saved in the file;
  - a cut is a part or a depth, to a kept level or dropped;
  - LOD 0 is the live model;
  - nothing automatic at seams.
- **Derived by the planner:** contiguous numbers follow from the engine's no-gaps rule, and "coarsest wins" follows
  from cuts that only ever coarsen. A case these leave unsettled goes back to the person rather than landing.
- **Pins this task will meet. Ask before re-taking any of them:** the sample guards that compare committed `.carve`
  files by content (`PartsLoad`, `RoomLoad`, `MaterialsLoad` and the rest), and any test that pins
  `ReadableVersions`.
- No tool, render or export change here. Those are T-328, T-329 and T-330, which run side by side after this one.

### As built

Agent 1 (the types, the rule) and agent 2 (the file) both ran on Claude Opus 5.5, 2026-12-20.

**The version is 16** (`CarveFile.LodsVersion`). 15 is M-30's layer stacks, the last on `main`; no branch or worktree of M-14,
M-44 or M-45 takes 16. A model is written as 16 only when it has an LOD or a collision level, and otherwise byte for byte as before.

**The JSON.** Version 15 with two top-level keys after `relationships`, each written only when the model has it:

```
  "lods": [
    {"lod": 0, "budget": 1500},
    {"lod": 1, "budget": 700, "cuts": [{"part": "Axle_F", "level": 1}, {"part": "Axle_R", "level": 1}]},
    {"lod": 2, "budget": 200, "cuts": [{"depth": 0, "level": 0}, {"part": "Lamp", "drop": true}]}
  ],
  "collision": {"level": 0},
```

- One LOD per line, by ascending number. `lod` is required; `budget` and `cuts` are left out when there is none.
- A cut has `part` or `depth`, then `level` or `"drop": true`. `"drop": false` is refused, as is any key not shown.
- Refusals name the field: `lods[1].cuts[0].level`, `collision.level`. The rules on values and numbers (`Lod.ListProblems`) are
  reported once every LOD has the right shape. An unknown part name is accepted.
- `relationships` and `generated` are always in a version 16 file, empty or not, as in version 15.
- `open mesh=` and `save mesh=` take one part, with no LODs and no collision level.

**The types** (`src/Carve.Core/Lod.cs`): `LodCut { Part, Depth, Level, Drop }`; `Lod(Number) { Budget, Cuts }`;
`Lod.Problems(lod)` (the LOD alone: `lod`, `budget`, `cuts`, `cuts[i]`, `cuts[i].part|depth|level|drop`);
`Lod.ListProblems(lods)` (a file's list, as `lods[1].cuts[0].level`; no part look-up).

**On `Model`:**

- `Lods`, `FindLod(n)`, `LodProblems(lod)` (adds a missing LOD before it, and unknown part names), `WithLod(lod)` (throws),
  `WithLod(lod, out problem)`, `WithoutLod(n, out problem)` (the highest only), `WithLods(list)` (the file's; no part look-up).
- `LodOccurrences(n)` is the rule: part, mesh and world matrix, in pre-order. `LodMesh(part, n)`, `CombinedAtLod(n, part?)` and
  `LodTriangles(n)` (instances counted) stand on it. LOD 0 is always the live model, defined or not. Any other undefined LOD
  throws `ArgumentOutOfRangeException`, so check `FindLod` first.
- `CollisionLevel`, `WithCollisionLevel(level?, out problem)` (field `level`; null clears it) and `CollisionParts()`: each part with
  a kept level at or below it and that mesh, already placed in model space at rest, instances each their own entry.
- Every change to a model keeps its LODs and collision level, and undo restores them.

**Edits that leave a cut naming a missing part:** `delete_mesh`, and `run_script` when a rerun drops a mesh or a placed part it
made before. Both go through `Model.WithoutMeshes`. No tool renames a part. `clear`, and `open` of a whole file, replace the
model with its LODs. A file may also hold such a cut. It covers nothing.

**Answered by Waystone's filter, not the person, who may confirm or overturn each:**

- An LOD 1 or higher with no cuts is accepted and draws the live model (`LodTests.A_part_no_cut_covers_draws_live`). T-328
  should say so in `define_lod`'s description or help.
- Tests that pin the readable versions were re-pinned, numbers only: the list now runs to 16 and the first too-new version is 17.
  They are `SaveOpenToolTests.A_file_that_cannot_be_opened_changes_nothing`, and in `CarveFileTests`
  `AMissingVersionIsRefused`, `ANonIntegerVersionIsRefused`, `AnotherVersionIsRefused` and
  `AnotherVersionIsRefusedBeforeItsKeys`.

**Read literally from the Scope, asked of nobody:** an LOD 0 with no budget is kept as given, and LOD 0 can be removed only when
no higher LOD is defined (its budget is cleared by defining it again).

**Left for T-328:** `save`'s and `relate`'s descriptions and `guide/parts.md` name versions 14 and 15 only, since no tool text
changes here. No tool sets an LOD yet, so nothing has gone through `save` and `open` as tools; the file is tested in the Core.
