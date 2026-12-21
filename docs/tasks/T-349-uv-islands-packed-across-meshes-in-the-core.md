---
description: >-
  Carve.Core packs the existing UV islands of several meshes into one tile at a size and pixel gutter, evening texel density, keeping share groups stacked, reporting occupancy, input overlaps and islands that do not fit
---
# T-349 — UV islands packed across meshes, in the Core

**Status:** In Progress

**Pri:** P1

**Milestone:** M-44

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit

## Goal

`Carve.Core` can take several meshes that already have UVs and pack all their islands into one shared tile, the way
`unwrap` packs one mesh's. The pack evens out texel density, keeps named islands stacked, and returns the new meshes
with a full report, or refusals and nothing else.

## Scope

- **`src/Carve.Core/UvPack.cs`** (and `UvPackIslands.cs` and `UvPackSkyline.cs` if it grows), engine-free and
  deterministic: two runs are bit-identical. No `System.Random`, no clock.
  `UvPack.Run(IReadOnlyList<NamedMesh> meshes, UvPackOptions options)` → `(UvPackResult? Result,
  IReadOnlyList<MeshError> Errors)`.
- **Options** (`UvPackOptions`):
  - `Size` in texels, default 1024, from 16 to 8192;
  - `Gutter` in pixels, default 4, at least 0 and under Size / 4;
  - `Into` [u0, v0, u1, v1], default [0, 0, 1, 1], checked as `unwrap` checks it (`UvArguments`);
  - `Density`: `even` (the default), `keep`, or a number in texels per metre (finite, > 0);
  - `Rotate`, default true;
  - `Share`: a list of groups, each a list of `(mesh, face)`.
- **Islands from existing UVs.** An island is a set of faces of one mesh joined across shared edges whose two end
  vertices carry the same UV in both faces, bit for bit. A marked seam or any UV split therefore cuts. Faces with holes
  are counted by their outer and hole corners alike. A mesh named twice counts once.
- **Density.**
  - `even`: each island is scaled so its UV area per 3D area (summed over its triangles) is one common value. This is
    `unwrap`'s "each island keeps its real size".
  - `keep`: each island's current UV-per-metre relative to every other island is kept, and all are scaled by one
    common factor.
  - In both, the common scale is the largest that fits (bisection, as `UnwrapPack.Fit`).
  - A number fixes the scale. Islands that do not fit are listed, and nothing changes.
  - A share group's islands are one block: its bounding rectangle is moved, scaled by the group's own density (the
    largest island in it decides, under `even`) and turned as one, so each island's place relative to the others is
    kept.
- **Turning.** Each island (or block) may be turned by a quarter turn when `Rotate`; it is never mirrored. Choose the
  turn by the same minimum-rectangle rule `UnwrapPack.Orient` uses only for the 0/90 choice. Do not re-orient by
  arbitrary angles: the islands are someone's layout. With `Rotate` false, every island keeps its orientation.
- **Packer: skyline bottom-left**, tallest first, ties by (mesh order, lowest face). The gutter is in texels between
  islands and to the tile's edge. Every island's rectangle is snapped to whole texels of `Size` within `Into`, so the
  gutter is exact.
- **Refusals**, each a `MeshError` naming the element, changing nothing:
  - no meshes; an unknown mesh name;
  - a face with no UVs (`meshes['deck'].faces[7]: no UVs; unwrap or project_uvs first`);
  - a share entry naming a missing or deleted face, a face listed in two groups, or a group with fewer than two
    islands;
  - an island with no UV extent;
  - options out of range.
  - Fractional `uv_offset` refusals need the part tree and belong to T-352. This API takes meshes only, and T-352 adds
    `UvPack.Run(Model, ...)` or checks first. Leave a `Model` overload with that refusal only if it is natural here, and
    say which in As built.
- **Result** (`UvPackResult`): the new meshes (same names, order as given); per island its mesh, lowest face, face
  count, rect, turn (0 or 90) and whether it is in a share group; `Occupancy` (the islands' UV triangle area over
  `Into`'s area, shared islands counted once per group block); `Density` in texels per metre; `InputOverlaps` (pairs of
  islands, mesh and lowest face each, that overlapped before the pack and are not in one share group, measured with
  `MeshUvHealth`'s triangle test and tolerance, so across meshes too); `NotFitted` (islands that did not fit under a
  fixed density). After a successful pack no two islands outside one group overlap, and a unit test holds that.
- **Tiling meshes** (wall, prism, sweep) are accepted. The result says each mesh's tiling mark is to be cleared, and
  T-352 clears it in the store.
- **Tests** (`tests/Carve.Core.Tests/UvPackTests.cs`, `Tier` unit):
  - two meshes' islands in one tile with no overlap and equal density under `even`;
  - `keep` holds ratios;
  - a fixed density that does not fit lists the islands and returns no meshes;
  - a share group stays stacked and turns as one;
  - `Rotate` false never turns;
  - a UV split without a seam cuts an island;
  - every refusal with its exact text;
  - determinism, from two runs;
  - the gutter exact in texels at 1024 and 256;
  - no island mirrored (each face's UV area keeps its sign).

## Notes

- Decided at M-44's planning (2026-12-18), all by the person: islands come from existing UVs (UV-connected), never
  re-flattened; density `even` by default, with `keep` and a number; quarter turns by default, `rotate: false`
  keeps orientation; never mirror; size 1024, gutter 4 px, skyline, snapped to whole texels; share groups named by
  `{mesh, face}` and moved as one block; unmapped faces refused; tiling meshes accepted and their mark cleared.
- **Design-heavy: this decides the API and result shape T-352, T-353 and T-355 build on.** Opus. Plan for two agents.
  Write the result's fields and every refusal's text in As built, since T-352's description quotes them.
- Do not touch `Unwrap*.cs` beyond extracting a helper both use (the hull or the triangle-overlap test). If you
  extract one, `unwrap`'s Core goldens and scenario-uvs must stay byte-identical. Ask before changing any
  `unwrap` output.
- M-39 (Active) is moving the mesh edits onto atoms in `MeshEditor.cs` and the cut files. This task touches none of
  them. A UV-only rewrite goes through `MeshUvs.WithFaces`.
- Open rules go back to the person: how a share group with islands from two meshes of different densities scales
  (the recommendation above is that the largest island decides); the overlap tolerance if `MeshUvHealth`'s 1e-6 proves
  wrong at 8192.
