---
description: >-
  use_entry points a part instance at an atlas entry, so instances of one keycap carry different legends; each such instance exports as its own mesh
---
# T-403 — use_entry on part instances

**Status:** In Progress

**Pri:** P1

**Milestone:** M-49

**Batch:** — (standalone)

**Depends on:** T-402

**Verify:** core-unit, server-unit, parts-functions-unit, scenario-replay, server-regression

## Goal

A keycap written once and placed many times carries a different legend on each instance. `use_entry {part, entry}`
points an instance at an atlas entry. Its source mesh's atlas faces show that entry, and everything else about the
instance stays the source's.

## Scope

- **`use_entry` gains `part`**: `{part, entry}` (`mesh` and `faces` are then refused). `entry` is a name or `null`.
  - It applies to every face of the instance's source mesh whose material has an atlas-fed slot, and it overrides
    any entry stored on those faces (T-402).
  - It may name the source part itself as well as an instance.
  - Journalled; `undo` reverses it. A script's `use_entry {part: ...}` after a `place` works as any tool statement
    does: check it in a part-function script, including on a rerun.
- **Refused at the call, nothing changes:**
  - T-402's refusals, against the source mesh's atlas faces;
  - a part whose source mesh has no atlas face;
  - an instance with a **fractional `uv_offset`**, which would shift the legend out of its cell. `define_part`
    setting a fractional `uv_offset` on a part with an entry is refused the same way. A whole-unit offset is
    allowed, as M-44 ruled for `pack_uvs`.
- **Storage:** `Part`'s `entry`, written after `uv_offset` in the part record. It is in T-402's version 18, and
  written only when set. A file without it is byte for byte as before.
- **Drawn and exported:**
  - `Model.Combine` applies T-402's remap with the instance's override.
  - Export (`GlbParts`) gives an instance whose entry differs from its source's its own glTF mesh, as an offset
    instance gets today.
  - Instances with no entry still share one mesh.
- **Reports:** `get_parts` gives `entry` on a part that has one. `check` and `open` warn of an entry that has left
  its atlas, naming the part, as T-402 does for faces.
- **Tests:**
  - core-unit: round trip, byte-identical without, and the override against a stored face entry;
  - server-unit:
    - three instances of one keycap at `A`, `B` and `A`;
    - every refusal;
    - `undo`;
    - `get_parts`;
    - the warning;
    - the export's mesh count: one per instance with an entry differing from its source, and one shared by the
      rest;
  - parts-functions-unit: a part function placed three times, then `use_entry` on each, rerun;
  - server-regression: the exported `.glb` read back through the engine's loader, each instance's node keeping its
    own UVs;
  - **breaks**, each failing a named test: the override ignored in export, and instances with entries sharing one
    glTF mesh.
- **Frames:** render the three-key row close and three-quarter, and look at both (`artifacts/`): `A`, `B` and `A`,
  upright, on one source mesh.
- **Docs:** the `use_entry` row and `help` entry gain `part`. `guide/parts.md` gets a paragraph with the three-key
  example, linked from the T-402 section.

## Notes

- **Ruled by the person at planning (2026-12-23):** the entry is named on an instance through `use_entry`, stored by
  name, and resolved when drawn. Refusals are made at the call.
- **The fractional `uv_offset` refusal is the planner's default**, following M-44's ruling for `pack_uvs`. It was not
  put to the person. If it turns out to block the keyboard, stop and ask.
- **It shares T-402's mechanism, so it runs after it.** Use the remap function T-402 names under `### As built`, and
  do not write a second one.
- Sonnet should do. Its format is T-402's, extended by one key.
- **Write under `### As built`, for T-404:** how a part-function script names an instance for `use_entry`, and the
  export's mesh count for N instances.
- **Byte-comparing checks:** `GetMeshPartsTests`' digests and the parts samples (`samples/terminal-parts.carve` and
  the room's) must not move. If one does, stop and ask.
- Show the landing with `git log origin/milestone/M-49`.
