---
description: >-
  Surfaced by T-284: a wall's part-local metre UVs put front and back in the same range, so check warns every face overlaps another and bake refuses. Decide whether check/bake should treat overlap on metre UVs differently.
---
# T-298 — Should check treat UV overlap differently on metre (repeating) UVs

**Status:** In Progress

**Pri:** P1

**Milestone:** [M-43](../milestones/M-43-walls-prisms-and-sweeps.md)

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit, server-unit, scenario-shapes, scenario-replay

## Goal

`check` is silent on a wall, prism or sweep as built, with their metre UVs as they are, and `bake` on one says plainly
what to do instead of naming every face pair: unwrap first.

## Scope

Option (b), a `tiling` flag on the mesh beside T-283's `interior` (open to loosening: the name `tiling`).

- **Core.** `NamedMesh(Name, Mesh, Interior = false, Tiling = false)`; `Model.With` keeps it on a replace as it
  keeps `Interior`, `Model.WithTiling(name, bool)` / `Model.IsTiling(name)` as `WithInterior` / `IsInterior` (an
  instance answers with its source's). It means: the UVs are in metres and repeat a tiling texture, so they lay
  out no texels of their own.
- **check.** `MeshHealth.Create(..., bool interior, bool tiling)` passes `tiling` to `MeshUvHealth.Create`, which on
  a tiling mesh skips the overlap pairs only; unmapped, flipped and zero-area still warn. `CheckTool` passes the
  named mesh's flag. Graph-material warnings (a mesh-reading graph needs a unique layout) are unchanged.
- **bake** (`BakeTool`, before `BakeLayout.Create`): a tiling mesh is refused with "mesh 'X' has tiling UVs (metres
  that repeat a texture), so no texel is one point of it: unwrap its faces first, which replaces those UVs".
- **unwrap** clears the flag (through `ModelStore.Rework` or a `WithTiling(name, false)` after it). `set_uvs` and
  `project_uvs` keep it, as every other edit does.
- **wall, prism, sweep** set it: `ModelStore.Define(..., bool? tiling = null)`, as `interior` is passed.
- **File.** Carve file version 12 (unreleased, M-43's own) gains `"tiling": true`, written only when true, on the
  line after `"interior"` (or after `"name"`), never on kept levels; version 12 is written when some mesh is
  interior or tiling. `MeshHash` includes the key when true. `save mesh=`/`open mesh=` carry it; `get_mesh`
  reports `tiling` when true. A non-boolean is refused at `meshes[i].tiling`. Write the key's place in As built
  for M-36's T-289 (version 13).
- **Tests.** Core: flag kept by an edit, cleared by unwrap's path, round trip, version 11 when neither flag is set,
  check silent on a tiling wall and warning on the same mesh untagged. Replace the `UvOverlap`-only assertions in
  `WallTests`, `PrismTests`, `SweepTests` with "no warnings" (pass `tiling: true`). Server: `check` on `wall`
  is silent; `bake` on it gives the tiling refusal; `unwrap` then `bake` (size 256) succeeds; `get_mesh` shows
  the flag; `save`/`open mesh=` keep it.
- **Scenario-shapes.** `WallStage.cs` (lines ~84-88), `PrismStage.cs`, `SweepStage.cs` (the handle): `check` says
  nothing. Frames are unchanged (the UVs are). Update the class comments that say check reports overlap.
- **Scenario-replay.** `EveryToolStage.cs`: after its `wall` (add one if absent) a `check` reads silent, so the
  flag survives replay.
- **Texts.** `wall`, `prism`, `sweep` descriptions: replace "check reports UV overlap" with one clause ("marks the
  mesh tiling, so check does not warn of UV overlap; unwrap before bake"). `check`'s description: one clause on
  tiling meshes. `bake`'s: the refusal in its error list. `unwrap`'s: clears the flag. Re-measure under 3,686
  (`HelpToolTests`). Guide: `guide/meshes-colours-and-surfaces.md` (wall/prism/sweep bullets), `guide/uvs.md`
  (line 9, tiling meshes), `guide/tools.md` rows only if a `help` pointer changes.

## Notes

- **Ruled by the person, 2026-12-02:** option (b), the `tiling` flag, set by the generators only; `define_mesh` and `set_uvs` take no `tiling` argument.

- Pulled into M-43 by the person, 2026-12-02: the overlap is fixed in this milestone, not left. How is open; a research pass writes the options here and the person chooses.

### Options (research pass, Opus 5.5, claude-opus-5-5)

Found first: `bake` lays texels over the unit square only (`BakeRaster.Span` clips to the image), and the
renderer and glTF sample with repeat. So metre UVs (v = -y, most of them outside [0, 1]) cannot be baked as they
stand whatever `check` says: a bake needs a unique layout inside [0, 1], and a metre layout is the opposite
by design. `check`'s overlap test works in raw UV space, so it already misses the sharing that tiling does.

- **(a) Generators shift each face's UVs by whole metres so none overlap.** Keeps texture phase, M-36's offset
  still works (it adds to every face alike). But the UV rules of T-284-286 grow a per-face shift an agent must
  read, every worked UV in three scenario stages and three Core tests changes, `check` then claims no sharing
  while tiling shares every texel anyway, and `bake` would accept a layout spread over metres and bake only the
  part inside [0, 1], silently. Costs the most and gives a wrong bake.
- **(b) A `tiling` flag on the mesh, as T-283's `interior`.** The generators set it, `check` skips UV overlap on
  it, `bake` refuses it with "unwrap first", `unwrap` clears it. UVs, frames and M-36's per-instance offset are
  untouched (the flag rides `NamedMesh`, so instances share it). One key in file version 12, which M-43 owns
  and has not shipped. An agent reads one clause per tool. Risk: a hand `set_uvs` packed layout on a tiling
  mesh is no longer checked for overlap until `unwrap` clears it.
- **(b') The same without a flag, judging "tiling" by UVs outside [0, 1].** No file change, but it fails on
  small pieces (a sub-metre wall's top and bottom both sit inside the square and still warn) and on any
  hand-made layout that strays outside. Rejected.
- **(c) bake unwraps into its own second UV set.** Needs a TEXCOORD_1 in export, renderer and file, and the
  engine docs do not document a second UV set, so a probe first: a milestone of its own, not this one.

**Recommendation: (b).** It is the smallest change that makes `check` silent without changing a single UV, says
the truth (metre UVs are not a bake layout), and gives `bake` a direct next step that already works (the
generators lay seams, so `unwrap` cuts the right islands). About two commits (Core + file + check/bake; tools,
texts, stages). Not settled here: the flag's name, and whether `define_mesh`/`set_uvs` should take it for
hand-made metre UVs (left out: no one has asked; the generators are the only source today). Seen in passing,
not in scope: `bake` on any mesh with UVs outside [0, 1] bakes only the part inside, with no warning.

### As built

Model: Sonnet 5.5 (claude-sonnet-5-5).

- **The flag.** `NamedMesh(Name, Mesh, Interior = false, Tiling = false)`; `Model.With` keeps it, `Model.WithTiling(name, bool)` / `IsTiling(name)` as `WithInterior` / `IsInterior` (an instance answers with its source's); `WithMeshFrom` (so `open mesh=`) carries it. `wall`, `prism` and `sweep` set it (`ModelStore.Define(..., bool? tiling)`); any other `Define` (define_mesh, primitive) of a name clears it, since a hand mesh is not tiling (a small addition to the spec, which said only that generators set it). `unwrap` clears it in the same undo step (`Rework(..., clearTiling: true)`); `set_uvs`, `project_uvs` and every other edit keep it.
- **check.** `MeshHealth.Create(mesh, materials, rest, interior, tiling)` passes `tiling` to `MeshUvHealth.Create`, which skips only the overlap pairs; unmapped, flipped, zero-area and graph-material warnings are unchanged. The older overloads stay (tiling false).
- **bake.** A tiling mesh is refused before `BakeLayout.Create` with the spec's sentence.
- **Carve file version 12 (for M-36's T-289, version 13).** The key is `"tiling": true`, on its own line **directly after `"interior"` when the mesh has it, else directly after `"name"`, before `"vertices"`**; only when true, on the mesh and never on kept levels. Version 12 is written when some mesh is interior or tiling, else as before byte for byte. `MeshKeysV12` gains `tiling` after `interior`; a non-boolean is refused at `meshes[i].tiling`; `MeshHash` includes the key (it is part of the mesh's lines). Version 13 goes on top: add its keys after `tiling`.
- **Tools and texts.** `get_mesh` reports `tiling` when true. Descriptions of wall, prism, sweep (one clause each), check, bake (error list) and unwrap; `guide/meshes-colours-and-surfaces.md` (wall, sweep bullets) and `guide/uvs.md`. No description grew past 3,686 (`HelpToolTests` passes). `guide/tools.md` unchanged (no `help` pointer changed).
- **Tests.** `TilingMeshTests` (core: flag kept/cleared, file placement and round trip, version 12 only with a flag, non-boolean, check silent tiling vs warning untagged), `TilingMeshToolTests` (wall silent, bake refusal, save/open, unwrap clears then bake succeeds, define_mesh clears, project_uvs keeps); the `UvOverlap`-only assertions in Wall/Prism/Sweep tests (core and server) now assert no warnings. Scenarios: Wall/Prism/Sweep stages expect `check` silent; `EveryToolStage` checks the wall silent before replay.
- **Not checked.** Scenario-shapes and scenario-replay (`verify`) are the run; no frames changed by design, so none reviewed.
