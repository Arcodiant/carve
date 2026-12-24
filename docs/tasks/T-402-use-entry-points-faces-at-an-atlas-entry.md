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

### As built

Three agents, all Opus 5.5: the first built the storage, the remap, resolution, the tool and the server tests; the second the core and
graphs tests, `EveryToolStage`, the pins and the docs; the third checked the frames and the overlap warning, fixed the guide's worked
case and finished.

**For T-403:**
- **File version: 18** (`CarveFile.FaceEntriesVersion`; it was free on `main`, M-48 and M-49 at dispatch).
- **Stored shape:** a mesh's (and a kept level's) `face_entries`, `{"<entry>": [face ids]}`, entries in ordinal order, ids ascending,
  after `face_masks`, written only when some face has an entry. An empty map, other malformed maps and the key in version 17 or
  earlier are refused on read. In memory: `FaceStyle.Entries` / `WithEntry`, a face layer `StandardLayers.Entry` (last in
  `LayerRegistry.Standard`).
- **Face-edit rules:** `LayerRules.AgreeAcrossFaces`, as materials: a split face's pieces keep the entry, a new face takes what its
  sources agree on (none if they differ), a deleted face's entry goes.
- **Resolution:** `Carve.Graphs.MaterialAtlas.Of(Material)` gives the atlas layout feeding the material's slots, scaled to the slot's
  size (`AtlasLayout.ScaledTo`), and refuses a material whose atlas-fed slots disagree. `Carve.Server.AtlasEntries` resolves a
  (material, entry) to a cell, `null` when the entry has left its atlas (warned by `AtlasEntries.Warnings`, drawn with stored UVs).
- **The remap:** `Carve.Core.FaceEntries.Remapped(PolygonMesh, Func<int face, string entry, cell?>)`, and a `Model` overload. It is
  applied by `AtlasEntries.Shown` at the end of `GraphBakes.Resolve` (render and export) and in `check`'s `MeshHealth`. Stored UVs never
  change; `get_mesh` reports them and lists `face_entries` only when present. **Instances hook in** by calling the mesh overload on the
  instance's mesh with a resolver that returns the instance's own entry for the faces it overrides.

**The overlap warning.** `check` on the key top warns "940 faces have UVs that overlap another face" after `use_entry` and not before.
It is not a false warning: the top's faces land in the entry's cell, inside 0..1, where the sides' stored UVs also lie, and the sides had
no material; T-80's rule checks a face with no material against any. With a plain material on the sides there is no warning (checked by
hand from this worktree's `carve.exe`). A side face of the atlas's own material would really show atlas texels there, so the guide's worked
case, which put `keys` on every face, was wrong: it now puts `keys` on `top` and `plastic` on the rest, and says why.

**The frames** (`artifacts/T-402-frames/`, from this worktree's `carve.exe` by `drive.py`: keys on `top`, `use_entry` A then PGU, close
from `+y` and three-quarter): all four checked by a subagent (Sonnet): one legend, the right one, upright, not mirrored, centred, plain
sides, no bleed. Not checked: centring to the pixel.

**Docs:** `guide/tools.md` row for `use_entry`; `guide/materials.md` "One texture, many labels" with the key-top worked example (the
sides on their own material, and the overlap note); the `help` entry; `CLAUDE.md`'s Carve file rule gains 18 and the *Layout* rows for
`FaceEntries`, `MaterialAtlas` and `AtlasEntries`.

**Pins moved** (mechanical counts, not loosenings): `ToolHarnessTests` 74 to 75 tools, `CarveFileTests` and `SaveOpenToolTests` version
lists gain 18 (the "future" version is 19), `AttributeLayerTests` registry order gains `entry`, `VerbosityToolTests.Tools` gains a
`use_entry` row; `HelpToolTests` held by moving the description's pointer sentence to the end.

**Not checked:** whether `define_material` itself refuses a slot size that makes the atlas fractional (`use_entry` refuses then).
