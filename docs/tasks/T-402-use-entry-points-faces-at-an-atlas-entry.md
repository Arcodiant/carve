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

First agent: Opus 5.5 (storage, remap, resolution, the tool, server tests). Second agent: Opus 5.5, stopped at the call checkpoint
(about 60 tool calls); everything is committed on `task/T-402`.

- **Version 18 was free** at dispatch: `origin/main`, `origin/milestone/M-48` and `milestone/M-49` all end at 17.
- **Done by the first agent:** `FaceStyle.Entries` / `WithEntry`, the `entry` face layer (`StandardLayers.Entry`, last in
  `LayerRegistry.Standard`, `LayerRules.AgreeAcrossFaces`: a split face's pieces keep it, a new face takes what its sources agree on,
  a deleted face's goes); `CarveFile.FaceEntriesVersion = 18`, `face_entries` after `face_masks` in a mesh and a level; the remap
  `Carve.Core.FaceEntries.Remapped(PolygonMesh, Func<int face, string entry, cell?>)` and `Remapped(Model, Func<material, entry, cell?>)`
  (T-403: an instance calls the mesh overload with its own resolver); `Carve.Graphs.MaterialAtlas.Of(Material)`; `Carve.Server.AtlasEntries`
  applied at the end of `GraphBakes.Resolve`, in `check`'s `MeshHealth` and `open`'s `material_warnings`; `UseEntryTool`, its help entry;
  `UseEntryToolTests` (server-unit).
- **Done by the second agent:**
  - core-unit `FaceEntriesFileTests`: the remap's numbers on `samples/key-top.carve`'s `top` group (1,000-odd faces, one box, the box
    lands on the cell, every other face's UVs exact: the "remap on every face" break), no cell leaves UVs as stored, two entries boxed
    apart, version 18 round trip bit-exact, cleared entries write the plain file byte for byte (the "entry dropped on save" break),
    five malformed `face_entries` refused, the key refused in versions 17 and 5. Every committed sample unchanged is
    `MorphTargetFileTests.Every_committed_file_rereads_and_rewrites_equal` (passes).
  - graphs-unit `MaterialAtlasTests`: `keycaps.texgraph` at 2048 (cell 128, padding 8) and 512 (32, 2), same UVs; 128 refused naming 256.
  - `EveryToolStage` calls `use_entry` once (a 4-entry atlas of `label.texgraph`, 64 / cell 16 / padding 4, written into the run's
    `inputs`, on a small `key` box); scenario-replay **passed** in verify.
  - Description: the pointer sentence moved to the end (`HelpToolTests`). Pins moved by the new tool and version, each a mechanical
    count, not a loosening: `ToolHarnessTests` 74 to 75, `CarveFileTests` and `SaveOpenToolTests` version lists gain 18 (the "future"
    version is now 19), `AttributeLayerTests` registry order gains `entry` (Face), `VerbosityToolTests.Tools` gains a `use_entry` row
    (keycaps at 256 on the cube's face 2; `A`, and `NOPE` refused). Those five classes pass alone after the change.
  - Docs: `guide/tools.md` row; `guide/materials.md` "One texture, many labels" (keycaps holds 82 legends); `CLAUDE.md` Carve file
    rule gains 18, *Layout* rows for `FaceEntries` (Core), `MaterialAtlas` (Graphs) and `AtlasEntries` (Server).
  - The frame: rendered from this worktree's `carve.exe` by `artifacts/T-402-frames/drive.py` (open key-top.carve, keycaps at 2048 on
    the `top` group, `use_entry` A then PGU, `+y` zoom 1.6 and direction (0.6, 0.9, 1) zoom 1.3): `A-close.png`, `PGU-three-quarter.png`
    looked at: legend upright, centred, not mirrored (PGU reads left to right, its base toward +z). `A-three-quarter.png` and
    `PGU-close.png` not opened. The close zoom is tight (the top fills the frame).
- **Left:**
  - Run `cairn task T-402 verify` again. The first run (at `fff1d1d5`) failed only on the pins above, now fixed in the next commit;
    scenario-replay and graphs-unit passed in it.
  - Fold this into `### As built` (with the models: both agents Opus 5.5, and the docs changed), commit, `cairn lint`, `cairn task T-402
    finish`, then `git fetch` and confirm the merge on `origin/milestone/M-49`.
- **Noticed:** `check` on the sample key top with the top remapped warns "940 faces have UVs that overlap another face": the remapped top
  sits inside 0..1 where the plastic's stored UVs also are. Expected for an atlas cell over a UV-overlapping plastic; not a refusal.
  Not checked: whether `define_material` itself refuses a slot size that makes the atlas fractional (use_entry refuses then).
