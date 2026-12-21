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

### Hand-off (agent 1 of 2, Claude Opus 5.5, 2026-12-20)

**Done:** the Core half, with its tests: `src/Carve.Core/Lod.cs`, the *LODs and the collision mesh* section of `Model.cs`,
`LodTests`, and undo in `ModelStoreTests`. **Left for agent 2:** the whole Carve file half of the Scope, `CLAUDE.md`'s
*Carve file* rule, `### As built`, `finish`. Until then `CarveFile.Write` drops the LODs and the collision level silently.

**The API** (for `### As built`):

- `LodCut { Part, Depth, Level, Drop }` and `Lod(Number) { Budget, Cuts }`, set by initialiser. `Drop` is a plain bool, so a
  file's `drop: false` is for the reader to refuse.
- `Lod.Problems(lod)`: the LOD on its own. Fields `lod`, `budget`, `cuts`, `cuts[i]`, `cuts[i].part|depth|level|drop`.
- `Lod.ListProblems(lods)`: a file's list, as `lods[1].cuts[0].level`; the number's field is `lods[i].lod`. It does not look
  parts up.
- `Model.Lods`, `FindLod(n)`, `LodProblems(lod)` (adds the LOD before it and the part names), `WithLod(lod)` (throws),
  `WithLod(lod, out problem)`, `WithoutLod(n, out problem)`, `WithLods(list)` (the file's; throws, no part look-up).
- `Model.LodOccurrences(n)` is the rule: part, mesh and world matrix, in pre-order. On it: `LodMesh(part, n)`,
  `CombinedAtLod(n, part?)` and `LodTriangles(n)`. LOD 0 is always the live model; any other undefined LOD throws
  `ArgumentOutOfRangeException`, so a tool checks `FindLod` first.
- `Model.CollisionLevel`, `WithCollisionLevel(level?, out problem)` (field `level`), and `CollisionParts()`: the part and its
  mesh, already placed in model space.
- Every `Model` change keeps the LODs and the level (`RelationshipTests`' reflection test now holds all three). `PartPiece`
  (`save mesh=`) takes neither, as it takes no relationships.

**Edits that leave a cut naming a missing part:** `delete_mesh`; `run_script`, when a rerun removes a mesh or a placed part it
did not make again. Both go through `Model.WithoutMeshes`. No tool renames a part. `clear` and `open` of a whole file replace
the model with its LODs; undo brings part and LOD back together.

**The file, already found:**

- **Version 16 is free** as of 2026-12-20: not on `main`, nor in the worktrees or branches of M-14, M-44 and M-45, and M-14 and
  M-44 say in their milestone files that they take none. 15 is M-30's layer stacks. Check again before taking it.
- **A pin to ask about:** `SaveOpenToolTests`, line 184, opens a file of version 16 and expects it refused with the list
  "1 ... 15". It pins `ReadableVersions`, so ask before changing it.
- A saved LOD may name a part that is gone, so the reader must accept that. Use `Lod.ListProblems` for the errors, then
  `WithLods` after `Model.Create`, as the reader does for relationships.
- The precedent for a new version: `RelationshipsVersion` and `LayersVersion` in `CarveFile.cs` (the version choice in `Write`,
  `HoldsParts`, the `FileKeysV..` arrays, the class remarks).

**Read literally, for the person if they want otherwise:** an LOD 0 with no budget and an LOD 1+ with no cuts are accepted and
kept as given; LOD 0 can be removed only when no higher LOD is defined, though its budget can be cleared by defining it again.

**Checked:** `cairn task T-327 verify` ran all 10 suites and passed them, core-unit and server-unit among them, before the
commit (its only failure was the clean tree). Three breaks of the rule (finest wins, depth off by one, drop only when first)
each fail `LodTests`. **Not checked:** anything through the file or a tool.
