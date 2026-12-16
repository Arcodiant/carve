---
description: >-
  A part holds named sockets (a point and a rotation) and a pivot (an axis with optional limits), kept through edits and undo and saved in the next free Carve file version
---
# T-320 — Sockets and pivots in the Core and the Carve file

**Status:** Open

**Pri:** P1

**Milestone:** M-13

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit, server-unit

## Goal

A part in `Carve.Core` holds named sockets and a pivot, and the Carve file holds them. Every later member of M-13
builds on the types and the format this task lands.

## Scope

- **Types, in `Carve.Core`** (a new `Socket.cs` beside `Part.cs`):
  - `Socket(string Name)`: `Translation` (metres) and `Rotation` (a unit quaternion, under the same rule as
    `Part.Rotation`), both in the owning part's local space.
  - `Pivot`: `Axis`, a non-zero finite vector in the part's local space, stored normalised. `Min` and `Max` are
    degrees, both or neither, `Min <= Max`, each within -360..360.
  - `Part.Sockets` (an ordered list, empty by default) and `Part.Pivot` (null by default). `IsPlain` stays false when
    either is set.
- **Rules.** Each problem is reported by field, as `Part.Problems` and `Model.PartProblems` already do:
  - A socket's name follows the part-name rule (`Model.NameProblem`). It is unique across every part name and every
    socket name in the model, because the engine finds a node by its exact, unique name.
  - A pivot needs the part marked `moves`. Without it the refusal names `moves`.
  - A socket may sit on an owner, an instance or an empty. An instance does not inherit its source's sockets or pivot.
  - Removing or renaming a part takes its sockets with it. Say in `### As built` which edits can do that.
- **A helper for export and render:** `Model.SocketTransform(socket)` or the equivalent. It gives the socket's matrix
  in model space, composed as `Model.WorldTransform` composes a part's. Name it in `### As built`.
- **The Carve file:**
  - `sockets` and `pivot` are written on a part only when present. Every existing file therefore saves byte for byte
    as before.
  - The version is the next free one **at dispatch**. Read `CarveFile.cs` on `main` and on the live branches of every
    Active milestone (M-30's `milestone/M-30` and `task/T-265` at planning) before choosing it. It holds everything
    the version below it holds, plus sockets and pivots.
  - Update `CarveFile.ReadableVersions`, `HoldsParts`, the class remarks and `CLAUDE.md`'s *Carve file* rule.
  - The reader holds the file to the same rules as the types. An unknown key under a socket or pivot is refused.
- **Tests (`core-unit`):**
  - round trip bit-exact, with and without limits;
  - every refusal by field, on the type and on the file reader;
  - name clashes (socket against part, socket against socket);
  - pivot without `moves`;
  - undo keeps them (on `ModelStore`, in `server-unit`);
  - every committed `samples/**/*.carve` rewrites byte for byte;
  - a hand-written file of the new version with a bad socket is refused, naming the field.

## Notes

- **Design-heavy: this task decides the format and the Core API that T-321, T-322 and T-323 build on.** Plan it on
  Opus, as two agents: the types and rules, then the file.
- **Write down for the dependants**, in `### As built`:
  - the version number taken, and why;
  - the exact JSON shape, with an example;
  - the transform helper's name;
  - which edits drop or carry sockets.
- **Decided at planning** (the person, 2026-12-15):
  - a pivot is an axis plus optional limits in degrees;
  - a pivot needs `moves`;
  - sockets belong to one part and are not inherited by its instances;
  - socket names are unique across parts and sockets;
  - the version is the next free one at dispatch.
- **Pins this task will meet. Ask before re-taking any of them:** the sample guards that compare committed `.carve`
  files by content (`PartsLoad`, `RoomLoad`, `MaterialsLoad` and the rest), and any test that pins
  `ReadableVersions`. A rule the spec does not settle, such as a socket on a part with kept levels, goes back to the
  person rather than landing.
- No tool, render or export change here. Those are T-321, T-322 and T-323, which run side by side after this one.
