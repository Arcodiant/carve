---
description: >-
  export writes each socket as an empty glTF node and each pivot as node extras, skipping both with a warning on skinned and piece exports, the interim for engine need 11
---
# T-322 — Sockets and pivots exported to the .glb

**Status:** Open

**Pri:** P1

**Milestone:** M-13

**Batch:** — (standalone)

**Depends on:** T-320

**Verify:** server-unit, server-regression, scenario-export, scenario-parts, scenario-room

## Goal

The exported `.glb` carries every socket as a named node and every pivot as data on its part's node, in the form a
game will read once the engine keeps them.

## Scope

- **A socket is an empty glTF node.**
  - Its name is exactly the socket's name, and its TRS is the socket's.
  - It is a child of its part's node when that part keeps a node (`moves`, `keep`, scene mode). Otherwise it goes
    under the nearest kept ancestor, or the root, with the static chain's transform composed in, as `GlbParts` folds
    geometry.
  - It carries `extras: {"carve": {"socket": true}}`.
  - A composed transform that shears is refused, as T-95 refuses a sheared fold.
- **A pivot is `extras: {"carve": {"pivot": {"axis": [x, y, z], "min": d, "max": d}}}` on its part's node.**
  - `min` and `max` are present only with limits.
  - The axis is in the node's local space, which is the part's own space, because a pivot needs `moves`.
- **Modes and cases:**
  - Default (`GlbExport` and `GlbParts`) and scene mode (`GlbScene`).
  - A model with sockets but nothing `moves` or `keep` writes its sockets under the root.
  - A skinned export and a piece export (`PieceExport`, `SkinnedExport`) write neither, and the result names what was
    left out (the person, 2026-12-15).
- **`export`'s result** names the socket and pivot counts only when there are some. Its description stays at 3,686
  characters or less (about 296 under at planning). The rest goes in its `Reference`.
- **Engine need 11** is already in D-1's *Engine needs* table, recorded at planning (2026-12-15) and filed by the person's
  go as [Empyrean-Issues#95](https://github.com/Arcodiant/Empyrean-Issues/issues/95): *the split load keeps empty leaf
  nodes and exposes node `extras`*. Don't file anything more.
  - If the export as built differs from the row's *Interim* column, update the row.
  - Cite it at the export site (`// Interim until engine need 11: ...`).
  - Add a regression test, `SocketNodeProbeTests`, that split-loads an exported file with a socket and asserts the
    socket node is absent. It fails, and so says the need is met, the day an engine keeps it.
- **Tests:**
  - `server-unit`: the glTF JSON read back (SharpGLTF's model, not the engine), with every socket's name, parent,
    translation and rotation and every pivot's axis and limits compared with the model by value.
  - A socket on a static part under a moving part, a socket under the root, scene mode, an instance with its own
    socket, and the skinned and piece warnings.
  - `server-regression`: the split load still reads every mesh node of a file with sockets, unchanged.
- **Byte-identity:** every existing export, `ExportHashTests`' pinned hashes and the suites in `**Verify:**`, hashes
  the same.
- **User docs:** the `guide/` page on export, and `export`'s row in `guide/tools.md`.

## Notes

- **This decides a public format, the `extras` shape a game will read.** Plan it on Opus. The shape above is decided
  (the person, 2026-12-15, *node plus extras*). A detail it does not settle, such as the key order or whether a pivot
  on an empty with no node is possible, goes back to the person.
- **Write down for T-324, T-325 and T-326** in `### As built`: the exact node and extras layout of an example, and the
  helper (if any) a test uses to read sockets from a `.glb`'s JSON. T-325's viewer reads the same shape.
- **Pins:** `ExportHashTests` must not be re-taken. Every existing `.glb` stays byte for byte. Ask before re-taking
  `PartToolsListTests`' digest; only `export`'s description may move.
- **File ownership in its wave:** `GlbExport.cs`, `GlbParts.cs`, `GlbScene.cs`, `PieceExport.cs`, `SkinnedExport.cs`,
  `ExportTool.cs`, and D-1's row 11 if its interim needs a correction. It runs beside T-321 and T-323.
