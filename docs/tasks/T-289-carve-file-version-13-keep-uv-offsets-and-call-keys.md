---
description: >-
  A part may be marked keep and carry a UV offset, and the record of a run keeps each part's call key, in Carve file version 13
---
# T-289 — Carve file version 13: keep, UV offsets and call keys

**Status:** In Progress

**Pri:** P1

**Milestone:** M-36

**Batch:** — (standalone)

**Depends on:** T-283

**Verify:** core-unit, server-unit, server-regression

## Goal

A part can be marked `keep`, so it keeps its own node in the default export, and can carry a UV offset that shifts the
UVs it shows. The record of a run keeps each placement's call key. All three are kept in Carve file version 13.

## Scope

- **`Part`** gains:
  - `Keep` (bool);
  - `UvOffset` (`Vector2`, default zero), which must be finite (`Part.Problems`, field `uv_offset`). It is allowed on
    an instance and on an owner, and an empty has none.
  - `IsPlain` stays false when either is set.
- **Drawing.** Where the Core places a part's geometry for drawing (the placed mesh that `render` and `check` read),
  that part's UVs are shifted by its `UvOffset`. The stored, shared mesh is unchanged. `render`'s checker and `uvs`
  looks show the shift, held by a `server-regression` render test of two instances with different offsets.
- **The run record** (`generated`, M-35) gains, per run, the placements it made. Each is held as the placement name,
  the part function's name, its arguments as JSON, the call key, and the owner it is an instance of, if any. M-36's
  T-290 writes it and T-291 reads it.
- **Carve file version 13**: version 12 (T-283) with `keep` and `uv_offset` on a part and the placements in a run's
  record. Each is written only when present, so every existing file and every version 12 file is written byte for
  byte as before. `CarveFileTests` round trips, and the earlier versions' refusal of a newer file.
- **Tools.**
  - `define_part` takes `keep` and `uv_offset` (absent keeps the current value, as its other fields do).
  - `get_parts` reports them.
  - Descriptions are re-measured under 3,686, with details in `help`.
  - Update [guide/parts.md](../../guide/parts.md).
- **Content**: `define_part`'s help gets a worked example of two instances of a 1 m tile, the second at
  `uv_offset: [1, 0]`, drawn in the checker look so the cells run on across the pair. A test runs it as written.

## Notes

- **Ruled by the person (2026-12-02):**
  - `keep` as a per-part flag: in the default export a `keep` part gets its own node as `moves` does, without implying
    motion, and `export mode: scene` gives every part a node;
  - UVs part-local in metres, with a per-instance offset so the base mesh's UVs are shared;
  - the rerun key is kept in the file's record.
- Builds on T-283's version 12. This task **owns version 13** and the record's shape. Write both down in
  `### As built` for T-290, T-291 and T-292, as a format others build on. M-37 and M-38 add versions after this one;
  none runs beside it.
- The export is T-292's. This task does not touch `GlbParts`.
- Defaults open to loosening: `uv_offset` allowed on any part with geometry. Anything else goes back to the person.

### As built

Model: Sonnet 5.5 (claude-sonnet-5-5).

- **Part.** `Keep` (bool) and `UvOffset` (`Vector2`, default zero); `IsPlain` is false when either is set. `Part.Problems`: a non-finite offset is `uv_offset`. `Model.PartProblems`: `uv_offset` on an empty part (no geometry, not an instance) is refused; allowed on an owner and an instance.
- **Drawing.** `Model.Combine` (what `Combined`, `CombinedAt`, `CombinedOf` draw, so `render` and `check`) adds the part's `UvOffset` to each mapped face's corners of that occurrence; the single-occurrence shortcut no longer returns the stored mesh when the offset is non-zero. The `uvs` look reads the same combined mesh, so it shows the shift. The stored mesh is untouched.
- **Carve file version 13 (for T-290, T-291, T-292).** `CarveFile.PlacementsVersion = 13`. Version 12's shape (`materials`, `meshes`, `parts`, `generated`, `skeleton`, `clips`; mesh keys as 12). Written only when some part has `keep` or a non-zero `uv_offset`, or some run has placements; otherwise the version is chosen as before, byte for byte. Version 13 always writes `generated` (empty list if none).
  - Part record: after `moves`, `"keep": true` (only when true) then `"uv_offset": [u, v]` (only when non-zero). Unknown keys in a pre-13 file's part (`keep`, `uv_offset`) are refused.
  - Run record: after `meshes`, `"placements": [...]` (only when the run has any; refused as an unknown key in a pre-13 file), one line each: `{"name": text, "function": text, "args": text, "call_key": text, "instance_of": text}` (`instance_of` only when an instance). `args` is the arguments' JSON **as a string** (opaque, kept byte for byte; it must parse as JSON), `call_key` is 64 lowercase hex digits (T-288's SHA-256 text; this task treats it as opaque but requires that form), `name` is the placement name (`window_north`, or `window_north/glass`) and unique within the run.
  - Model API: `GeneratedPlacement(Name, Function, Args, CallKey, InstanceOf = null)`; `GeneratedRun(script, sha256, params, meshes, placements = null)` with `.Placements`; `GeneratedRun.Without` keeps placements as they are (it only drops meshes). Placements are part of a run's equality. `MeshHash` is unchanged.
  - Refusals: `ReadableVersions` is 1 to 13; the refusal tests now use 14.
- **Tools.** `define_part` takes `keep` and `uv_offset` (absent keeps the current value); `get_parts` entries report `keep` and `uv_offset`. The description gains one sentence on each and ends with the pointer to a new `help` entry (`DefinePartTool.Reference`: both rules, and the two-tile worked example, four calls: `define_mesh` tile, `set_uvs`, `define_part` with `uv_offset [1,0]`, `render` checker). The description's example is no longer its last line (the pointer is), as with `define_mesh`; `PartToolsTests` reads it with `Contains`. Description stays under 3,686 (the existing every-tool test).
- **Docs.** `guide/parts.md` (a `keep`/`uv_offset` bullet; `define_part` bullet lists the new arguments), `guide/tools.md` (the `define_part` row).
- **Choices the spec did not settle.** Placement `args` as an opaque JSON string, not a nested object, so it round-trips byte for byte whatever the writer's formatting; the placement `name` is any non-empty text (it may hold `/`), not a part-name check; `uv_offset` on an empty part is refused (spec: "an empty has none"); `keep` is allowed anywhere (an empty may be kept).
- **A finding for the person.** The checker repeats every unit of UV, so a whole-unit `uv_offset` such as the help's `[1, 0]` draws exactly the same frame as none: the cells "run on" in UV space (u 1 to 2) but the checker cannot show that. The regression test asserts the frames are equal for `[1, 0]` and shows the shift with `[0.5, 0]`. A fractional offset in the help example would show it, but the spec named `[1, 0]`; left as specified.
- **Tests.** Core: `PartsKeepUvOffsetTests` (problems, drawing shift and shared stored mesh, round trips and version choice, placements, bad placements), `CarveFileTests` refusals. Server unit: `PartKeepUvOffsetToolTests` (the help example run as written, absent keeps, get_parts, save/open, refusals). Server regression: `PartUvOffsetRenderTests` (two instances, offsets `[1,0]`, none, `[0.5,0]`, frames kept in `artifacts/checker-tests`).
- **Not checked.** No capture review of the frames yet (see below). `export` was not touched (T-292's).
- **Capture review (subagent, Sonnet 5.5).** `uv-offset-zero` (same bytes as the `[1,0]` help frame) and `uv-offset-half`: two tiles, left tile the same in both, the right tile's white cell moved about half a tile with `[0.5,0]`; no defect. No choice for the person in the frames.

### Hand-off

Reached the call checkpoint (about 60) with the code written and committed, `cairn task T-289 verify` started in the background (not yet seen finish), `cairn lint` and `finish` not run. Done: everything under Scope and `### As built` above. Left: read the verify result (rerun `cairn task T-289 verify` if the background run was lost), fix anything it shows, `cairn lint`, `cairn task T-289 finish`, then delete this Hand-off section. Targeted tests (core CarveFile/Generated/new, server PartTools/Help/SaveOpen/new) pass.
