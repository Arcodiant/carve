---
description: >-
  A mesh may be marked interior, a closed shell wound inward to be seen from inside, which check accepts and Carve file version 12 keeps
---
# T-283 — A mesh's interior flag, in Carve file version 12

**Status:** Done

**Pri:** P1

**Milestone:** M-43

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit, server-unit, scenario-replay

## Goal

A mesh can be marked `interior`: a closed shell wound inward, meant to be seen from inside. `check` accepts it, and
the Carve file keeps the flag as version 12. A room's niche can then be checked clean.

## Scope

- **Core.** The flag belongs to the model's named entry (`NamedMesh`, beside the name), not to `PolygonMesh`. So
  every edit tool keeps it when it replaces the mesh under that name, with no change to `EditProvenance`.
  `define_mesh` sets it from a new argument, `interior` (boolean, default false). Replacing a mesh with
  `define_mesh` sets the flag as given. A part that is an instance shows its source's flag.
- **check** (`MeshHealth`), on an interior mesh: a closed shell whose signed volume is *above*
  +1e-6 x (bounds diagonal)^3 is reported as a new problem, `interior-outward`. Its message: "closed shell ... of an
  interior mesh is wound outward, so from inside a game culls it and sees nothing: reverse every face loop of that
  shell and call define_mesh again". A shell wound inward is not `inside-out` on an interior mesh. The stats'
  `volume` stays as it is (negative for an inward shell). On a mesh that is not interior, nothing changes.
- **Carve file version 12**: version 11 with `"interior": true` on a mesh. It is written only when true, and the
  version only when some mesh is interior, so every existing file is written byte for byte as before
  (`CarveFile`'s lowest-version rule). A `CarveFileTests` round trip, and a pre-version-12 reader's refusal message as
  the earlier versions have one. `get_mesh` reports `interior` (only when true). `save mesh=`/`open mesh=` carry it.
- **Texts.** One sentence each in the `define_mesh` and `check` descriptions, with the details in their `help`
  entries, re-measured under 3,686 characters (`HelpToolTests`). Update the
  [guide/meshes-colours-and-surfaces.md](../../guide/meshes-colours-and-surfaces.md) section on several meshes, and
  [guide/asking-the-mesh.md](../../guide/asking-the-mesh.md) where it lists check's problems. Change
  `guide/tools.md` rows only if a row's `help` pointers change.
- **Content.** `define_mesh`'s help gets a worked example: a 1 m box wound inward with `interior: true`, which
  `check` passes silently, and the same box without the flag, which `check` reports as `inside-out`. A test runs both
  as written.
- **Replay.** `EveryToolStage.cs` (scenario-replay) adds a `define_mesh` with `interior: true`, so D-8's replay
  invariant covers the flag.

## Notes

- The person's ruling at M-36's planning, 2026-12-02: generators wind inward where asked, and the mesh records an
  `interior` flag that `check` reads. The split of the generators into M-43 is Waystone's filter's answer, the same
  day, not yet the person's.
- **This task owns Carve file version 12.** M-36's T-289 adds version 13 on top of it. Write down in `### As built`
  the exact JSON key and where it sits, for T-285, T-286 and T-289.
- Defaults the spec does not settle, open to loosening: the problem's id `interior-outward`; the flag lives on
  `NamedMesh`. Anything else unsettled (e.g. an open, unclosed interior mesh) goes back to the person, not landed.
- The `export` writes an interior mesh as it is wound. Nothing in the `.glb` marks it.
- Design note: this decides a file field others build on. Write it down plainly.

### As built

Model: Sonnet 5.5 (claude-sonnet-5-5).

- **The flag.** `NamedMesh(Name, Mesh, Interior = false)`; `Model.With` keeps the flag when it replaces a mesh of that name, `Model.WithInterior(name, bool)` sets it and `Model.IsInterior(name)` reads it (an instance answers with its source's). `define_mesh` takes `interior` (boolean, default false) and sets it as given on a replace; every edit keeps it; `primitive` and `wall` clear it when they replace a name (RV-136, below). `WithMeshFrom` (so `open mesh=`) takes the flag from the file's mesh; `save mesh=` writes it.
- **check.** `MeshHealth.Create(mesh, materials, rest, interior)`: on an interior mesh a closed shell with signed volume above +1e-6 x diagonal^3 is `interior-outward` (message as the spec words it), an inward one is not `inside-out`, `volume` unchanged. Not interior: unchanged. `CheckTool` passes the flag of the named mesh.
- **Carve file version 12 (for T-285, T-286, T-289).** The JSON key is `"interior": true`, a key of the mesh object written on its own line **directly after `"name"`, before `"vertices"`**, only when true (never `false`), on the mesh and not on its kept levels. The file is version 12 only when some mesh is interior; otherwise it is written as before, byte for byte. Version 12 has version 11's shape (`materials`, `meshes`, `parts`, `generated`, `skeleton`, `clips`) and always writes `generated` (an empty list when no run is recorded), so it holds everything version 11 does. `CarveFile.InteriorVersion = 12`; `MeshHash` (T-244) includes the key for an interior mesh and so is unchanged for any other. A non-boolean value is refused at `meshes[i].interior`; the key in a version 11 or earlier file is an unknown key. Version 13 (T-289) goes on top: key its additions after this, and add 13 to `ReadableVersions`, `HoldsParts`, and the `>= GeneratedVersion` / `>= InteriorVersion` conditions in `CarveFile`.
- **Refusals.** A pre-version-12 reader gives the existing message for an unknown version ("version 12 is not one this build reads; it reads versions 1 ... 11"); the refusal tests now use 13 and list 12.
- **Texts.** `define_mesh`: one sentence and a new `help` entry (`DefineMeshTool.Reference`: the interior rules, the worked example with the flag and without, and the holed-face example, which moved there from the description to keep it at 3,686 characters or under; `HoledFace*Tests` read it through `WithReference`). `check`: one clause in the description, the full rule in its `help` entry. `get_mesh` reports `interior` when true. Docs: guide/meshes-colours-and-surfaces.md, guide/asking-the-mesh.md, guide/tools.md (the `define_mesh` row: `interior` and its new `help` pointer). The description's cube example is no longer the last line (the pointer is), so the tests that read it take its first line.
- **Tests.** `InteriorMeshTests` (core: flag kept, round trip, version 12 only when interior, non-boolean, version 11 rejects the key, check both ways), `InteriorMeshToolTests` (the help's worked example run as written, flag through move/get_mesh/save/open, bad value), `EveryToolStage.cs` defines an interior `niche`. `dotnet test Carve.slnx --filter Tier=unit` passes.
- **Not checked.** No frames (nothing to look at). `export` of an interior mesh writes the faces as wound; not exercised through the engine.
- RV-136 round 1 (Sonnet 5.5): `primitive` and `wall` now set `interior` false when they replace a name, as `define_mesh` does with its argument; only edits keep the flag. **This replaces the behaviour recorded above, that `primitive` keeps the flag**: a fresh generated mesh has no reason to inherit it, and the old rule left an outward box marked interior with no tool but `define_mesh` to clear it. The ruling is Waystone's filter's answer of 2026-12-03, for the person to confirm or overturn. Tests: `InteriorMeshToolTests` (a prism made inward, then `primitive`, then `wall`: flag cleared, `check` silent), `InteriorMeshTests` (an instance answers with its source's flag). The Carve file's version-12 comments now say it is written for an interior or a tiling mesh, `HoldsParts` lists 12, and `MeshHash` covers the `interior`/`tiling` lines.
