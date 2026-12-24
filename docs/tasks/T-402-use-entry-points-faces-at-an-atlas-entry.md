---
description: >-
  A new use_entry tool points a mesh's faces at an atlas entry by name: their UVs are mapped into the entry's cell at render and export, the plastic around them untouched, kept in Carve file version 18
---
# T-402 — use_entry points faces at an atlas entry

**Status:** In Progress

**Pri:** P1

**Milestone:** M-49

**Batch:** — (standalone)

**Depends on:** T-400

**Verify:** core-unit, graphs-unit, server-unit, scenario-replay

## Goal

An agent points a mesh's key-top faces at an atlas entry by name with a new tool, `use_entry`. Those faces show the
entry's cell in `render` and in the exported `.glb`. Every other face keeps its UVs and texture. The entry is stored
by name and resolved when drawn, so a re-packed atlas re-points every face.

## Scope

- **The tool `use_entry`** (a new tool class, registered as every tool is): `{mesh, faces, entry}`.
  - `faces` takes the selection forms `set_material` takes.
  - `entry` is a name, or `null` to clear.
  - Journalled; `undo` reverses it.
  - It answers with the faces set, the material's atlas (graph file and output), and the entry's cell in UV.
  - T-403 adds `part`. Leave the schema open for it, and do not add it here.
- **Refused at the call, and nothing changes** (the person's ruling):
  - an unknown entry, with the answer listing up to five nearest names (ordinal edit distance, then order);
  - a face with no UVs ("unwrap or project_uvs first", as `pack_uvs` words it);
  - a face whose material has no graph slot fed by an atlas node, naming the material;
  - a material whose atlas-fed slots disagree in layout (different atlas nodes, or different layouts);
  - faces of different materials in one call whose atlases differ.
- **Resolution** (in `Carve.Graphs`, beside `GraphSlotBake`). A face's material's atlas-fed slots give the layout,
  through T-400's API "the atlas layout feeding output X of graph G". The slot's `size` scales it
  (`AtlasLayout.ScaledTo`), and a size where it is fractional is refused at `define_material`, as T-399 words it.
- **The remap** (in the Core, as `uv_offset`'s shift is applied in `Model.Combine`). For each entry on a mesh, take
  the UV bounding box of the stored UVs of all that mesh's faces that carry the entry. Map it affinely onto the
  entry's UV rectangle, with no rotation and no mirror.
  - Applied wherever the shown or exported mesh is made: render, `check`'s UV checks, and export.
  - The stored UVs never change. `get_mesh` reports stored UVs, as today.
  - A degenerate box (zero width or height) is refused at the call.
- **Storage: Carve file version 18.** Re-read the free version on `main` and on every Active milestone's branch at
  dispatch: M-47's slot parameters are 17.
  - A mesh's (and a kept level's) `face_entries`: `{"<entry>": [face ids]}`, entries in ordinal order, ids
    ascending. It sits after `face_masks`, and is written only when some face has an entry.
  - A file without entries is written byte for byte as before. An empty map is refused on read, and the key is
    refused in versions 17 and earlier.
  - Faces deleted or split by later edits follow `FaceStyle`'s existing rules for materials. Say which under
    `### As built`.
- **Reports and warnings:**
  - `get_mesh` lists `face_entries` only when present, so `GetMeshPartsTests`' digests hold.
  - `check` and `open` **warn, never refuse**, when a stored entry is no longer in its atlas (the atlas was edited
    since). The warning names the mesh, the faces and the entry, and such faces draw with their own UVs.
- **Tests:**
  - **core-unit:** the remap's numbers on a key top (`samples/key-top.carve`'s `top` group, which is dished and
    tessellated, so many faces share one box); the version 18 round trip bit-exact; byte-identical without
    entries; every committed sample unchanged; refusals on read.
  - **graphs-unit:** layout resolution from a material with a `keycaps.texgraph` slot at 2048 and at 512.
  - **server-unit** (`ToolHarness`):
    - each refusal leaves the model unchanged;
    - the answer;
    - `undo`;
    - the warning after the atlas file is edited to drop the entry;
    - two entries on one mesh;
    - plastic faces' rendered UVs unchanged;
    - the exported `.glb`'s `TEXCOORD_0` for the top faces equal to the remap and for the side faces equal to the
      stored UVs;
    - the description's length;
    - `help`'s entry.
  - **Breaks**, each of which must fail a named test: the remap applied to every face of the mesh, the entry
    dropped on save, and the remap missing from export.
  - **scenario-replay:** `EveryToolStage` calls `use_entry` once, on a small model wearing a 4-entry atlas written
    into the run folder.
- **A frame, not only numbers.** Render the key top of `samples/key-top.carve` wearing `keycaps.texgraph`, pointed
  at `A` then `PGU`, close and three-quarter, and look at both. Keep them under `artifacts/`. The legend must sit
  upright and centred, and must not be mirrored: this is where M-48's v-down frame meets Carve's UV convention. If
  it is flipped, fix the remap, not the atlas.
- **Docs:**
  - a `guide/tools.md` row for `use_entry`;
  - a section in `guide/materials.md` (or the UV page), "One texture, many labels", with the key-top worked
    example;
  - the `help` entry with the full reference (the description holds the rest);
  - `CLAUDE.md`'s Carve file rule gains version 18, and the *Layout* gains a clause for the remap.

## Notes

- **Ruled by the person at planning (2026-12-23):**
  - remap the label faces' UVs into the entry's cell, not a second UV set or a material per entry;
  - store the entry's **name** and resolve it when drawn;
  - a **new tool** `use_entry`, not new arguments on `set_material` or `define_part`;
  - refuse unknown entries, faces with no UVs and faces whose material has no atlas at the call;
  - warn, never refuse, at `open` and `check` for an entry that has left its atlas.
- **This decides a file format and a tool.** Design-heavy: Opus, and expect two agents. (M-47's T-390 note asked
  for Opus and ran on Sonnet when the orchestrator missed it. Read this note.)
- **The tool list grows by one.** Pins that count or read the served texts: `QuickReferenceTests`, `HelpToolTests`,
  the acceptance guard tests (`tools.Count >= 60` and the text count), and `EveryToolStage`. Run them. A pin that
  must be re-taken goes to the person first.
- **Write under `### As built`, for T-403:**
  - where the remap is applied (the function), so instances can call it with an override;
  - the stored shape;
  - the file version taken;
  - the face-edit rules.
- **Files:** a new `UseEntryTool.cs`, `FaceStyle.cs`, `CarveFile.cs`, `Model.cs` (Combine), `GlbExport`/`ExportTool`,
  `CheckTool.cs`, `OpenTool.cs`, `GetMesh` reporting, `HelpTool` entries, `CarveServer` registration,
  `EveryToolStage.cs`, the tests, `guide/tools.md` and the guide page, and `CLAUDE.md`. T-401 runs beside this task
  in patina's scenario only. Both edit `CLAUDE.md`: keep both sides.
- No sound or motion.

### Hand-off

First agent: Opus 5.5. Stopped at the call checkpoint (about 60 tool calls); everything below is committed on `task/T-402`.

- **Version 18 was free** at dispatch: `origin/main`, `origin/milestone/M-48` and `milestone/M-49` all end at 17 (`SlotParametersVersion`).
- **Done (built, and the new server tests pass, 10 of 10; `verify` not yet run):**
  - Storage: `FaceStyle.Entries` (face id to entry name), `WithEntry(faces, name|null)`, internal `WithEntries`; carried by a new
    `StandardLayers.Entry` face layer registered last in `LayerRegistry.Standard`, with `LayerRules.AgreeAcrossFaces` (the material's
    rule: a split face's pieces keep it, a new face takes what its sources agree on, a deleted face's goes).
  - `CarveFile`: `FaceEntriesVersion = 18`; `face_entries` after `face_masks` in a mesh and a level, `{"<entry>": [ids]}` one entry a
    line, ordinal, ids ascending, written only when present; read refuses a non-object, an empty object, an empty name, a face in two
    entries, and the key in version 17 or lower (by the mesh/level key lists). `ReadableVersions` and `HoldsParts` gain 18.
  - The remap: `Carve.Core.FaceEntries.Remapped(PolygonMesh, Func<int face, string entry, IReadOnlyList<double>? cell>)` and
    `Remapped(Model, Func<string material, string entry, cell>)` (meshes and kept levels), plus `FaceEntries.Box`. **For T-403:** an
    instance override calls the mesh overload with its own resolver.
  - Resolution: `Carve.Graphs.MaterialAtlas.Of(Material)` reads each graph slot now (`GraphSlotBake.Load`), takes
    `GraphValidator.AtlasFeeding`, scales by `ScaledTo(slot.Size)`, and faults when slots disagree (graph, node or layout).
  - Server: `AtlasEntries` (Carve.Server, linked into Carve.Server.Tests' csproj as GraphBakes is) resolves per material (a copy
    `m@mesh` as `m`) and is applied at the end of `GraphBakes.Resolve` (render's and export's drawn model), in `check`'s `MeshHealth`
    (UV checks see the drawn UVs) with a warning, and in `open`'s `material_warnings`. `get_mesh` lists `face_entries` only when present.
  - `UseEntryTool` (`use_entry {entry, faces|group, mesh}`), registered after `set_material` in `CarveServer`; `HelpTool` entry
    `use_entry` with `UseEntryTool.Reference`. Refusals as the spec lists, plus a face with no material.
  - Tests: `tests/Carve.Server.Tests/UseEntryToolTests.cs` (answer, undo, clear, five refusals with the model unchanged, two
    atlases, a zero-width box, two entries, the drawn model's UVs for label and plastic faces, the `.glb`'s TEXCOORD_0, save in 18,
    the warning at open and check after the atlas drops `A`, description length, help).
- **Left:**
  - core-unit: the remap's numbers on `samples/key-top.carve`'s `top` group; the v18 round trip bit-exact; byte-identical without
    entries; refusals on read (empty map, key in 17).
  - graphs-unit: `MaterialAtlas.Of` on a `keycaps.texgraph` slot at 2048 and 512.
  - The pins the tool list moves: `QuickReferenceTests`, `HelpToolTests`, the acceptance guard tests, `EveryToolStage` (call
    `use_entry` once on a small model wearing a 4-entry atlas written into the run folder). A pin to re-take goes to the person first.
  - Docs: `guide/tools.md` row, "One texture, many labels" in `guide/materials.md`, `CLAUDE.md`'s Carve file rule (version 18) and
    the Layout clause for the remap; the `CarveFile` remarks for version 18.
  - The frame: key top of `samples/key-top.carve` wearing `keycaps.texgraph`, at `A` then `PGU`, close and three-quarter, under
    `artifacts/`; legend upright, centred, not mirrored. Both frames are glTF's (u right, v down), so the remap has no flip; not yet seen.
  - `cairn task T-402 verify`, `### As built`, `cairn lint`, `finish`.
- **Not checked:** whether `define_material` refuses a slot size that makes the atlas fractional (`MaterialAtlas.Of` faults on it,
  and use_entry refuses then); the description length was only checked ≤ 3,686 by the test, not measured.
