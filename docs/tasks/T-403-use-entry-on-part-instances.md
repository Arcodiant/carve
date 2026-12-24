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

### As built

One agent, Sonnet 5.5.

- **Storage.** `Part.Entry` (string?), after `uv_offset` in the part record as `"entry": "<name>"`, written only when set; any model with a part entry is version 18 (`CarveFile.FaceEntriesVersion`), earlier versions refuse the key; empty names refused on read. `Part.IsPlain` needs no entry. `Model.PartProblems` refuses an entry on an empty part and a fractional `uv_offset` on a part with an entry (so `define_part`, `use_entry` and the file reader all refuse it; whole units allowed).
- **Drawn.** No second remap. `AtlasEntries.Shown(drawn, source)` (the end of `GraphBakes.Resolve`) gives each part with an entry `Part.DrawnMesh`: its source's stored UVs with `FaceEntries.WithEntryOnMaterialFaces(mesh, entry)` (the entry on every material face, so it overrides stored entries; the resolver returns no cell for non-atlas materials, so only atlas faces move) fed to T-402's `FaceEntries.Remapped(PolygonMesh, resolver)`. `Model.Shown(part)` returns `DrawnMesh` first, so `Combined`, `Occurrences`, LODs and `GlbParts` all see it. `DrawnMesh` is never stored. Kept levels are not affected by a part's entry.
- **Export mesh count.** A part (or instance) whose entry differs from its source part's gets its own `DrawnMesh`, so its own glTF mesh; a part with the same entry as its source shares the source's. Parts with none share one, as before. The test's three kept instances A, B, A of a static source: 4 meshes (the root's, which holds the source, and one per instance); with k1 at A and three no-entry instances, 3 meshes (the root's, k1's, and one shared by the other three).
- **For T-404, naming an instance.** In a part-function script, after the `place` that names it: `use_entry(part: "k1", entry: "A")` (the placement's `name`, `parent/child` for a body's children). `place` itself takes no entry; a rerun replaces the placement, so the statement must stay in the script (tested, `UseEntryOnPlacedParts`). `use_entry {part}` refuses `mesh`/`faces`/`group` alongside; the source part may be named; `entry: null` clears.
- **Reports.** `get_parts` gives `entry` (after `uv_offset`) only on a part that has one; `check` and `open` warn `part '<p>': faces[ids] of mesh '<m>' show entry '<e>', which their material's atlas no longer holds...`.
- **Tests.** core-unit `PartEntryFileTests`; server-unit `UseEntryPartTests` (three instances A/B/A, shared mesh, override against a stored face entry, undo, every refusal, warning, save/open); parts-functions-unit `UseEntryOnPlacedParts`; server-regression `UseEntryPartExportTests` (engine split loader, per-node UVs). Breaks run by hand: sharing one mesh across instances fails `Three_instances...`; no `DrawnMesh` fails three server-unit tests.
- **Frames** (`artifacts/T-403-frames/`, `drive.py`, from this worktree's `carve.exe`; `samples/key-top.carve` x3 at 22 mm, ESC, F1, ESC, close from +y and three-quarter): checked by a Sonnet subagent: right legends, upright, not mirrored, centred, plain sides, no bleed, no overlap. Not checked: centring to the pixel; the sides were the default look, not the `plastic` the script meant (my rest-of-faces step did not run).
- **Docs.** `guide/tools.md` row (`part`), `guide/parts.md` "One key, many legends" (linked from `guide/materials.md`), the tool description and `help` entry, `get_parts` text, `CLAUDE.md` (file rule and *Layout*).
