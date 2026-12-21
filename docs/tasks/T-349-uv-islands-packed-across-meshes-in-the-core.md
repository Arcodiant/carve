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

### As built

Built by one agent on Opus 5.5. In `src/Carve.Core`: `UvPack.cs` (API, options, blocks, tile, fit),
`UvPackIslands.cs` (islands, share groups, common UV area), `UvPackSkyline.cs` (the packer). Tests:
`tests/Carve.Core.Tests/UvPackTests.cs` (unit). From existing files only visibility changed, private to internal:
`MeshUvHealth.Tri`, `.TrianglesOf`, `.Intersection`, and `UnwrapIslands.Find`, `.Union`. No `unwrap` code or output
changed. No user doc needed a change: nothing here is reachable until T-352.

**API**

```csharp
UvPack.Run(IReadOnlyList<NamedMesh> meshes, UvPackOptions options) -> (UvPackResult? Result, IReadOnlyList<MeshError> Errors)
UvPack.MinSize = 16; UvPack.MaxSize = 8192; UvPack.Slack = 1e-3 (texels)

record UvPackOptions {                 // all init, with these defaults
    int Size = 1024; int Gutter = 4;
    (double U0, double V0, double U1, double V1) Into = (0, 0, 1, 1);
    UvPackDensity Density = Even; bool Rotate = true;
    IReadOnlyList<IReadOnlyList<UvPackFace>> Share = []; }
readonly record struct UvPackDensity   // UvPackDensity.Even (default), .Keep, .Fixed(double texelsPerMetre)
    { bool KeepsRatios; double? TexelsPerMetre; }
record UvPackFace(string Mesh, int Face);
record UvPackIslandId(string Mesh, int LowestFace);
record UvPackIsland(string Mesh, int LowestFace, int FaceCount, (float U0, float V0, float U1, float V1) Rect,
    int Turn, bool Shared, double Density);
record UvPackResult(IReadOnlyList<NamedMesh> Meshes, IReadOnlyList<UvPackIsland> Islands, double Occupancy, double Density,
    IReadOnlyList<(UvPackIslandId A, UvPackIslandId B)> InputOverlaps, IReadOnlyList<UvPackIslandId> NotFitted,
    IReadOnlyList<string> TilingCleared);
```

**Three outcomes.** `Errors` is empty exactly when the pack was made.

1. Packed: `Result` set, `Errors` empty, `NotFitted` empty.
2. A fixed density does not fit: `Result` set **and** one `density` error. `Meshes`, `Islands` and `TilingCleared` are
   empty, `Occupancy` is 0, `Density` is the one asked for; `NotFitted` and `InputOverlaps` are filled.
3. Refused: `Result` null, `Errors` filled.

**Result fields**

- `Meshes`: order as given, each name once (the first), `Tiling` already false, `Interior` kept. Seams are kept.
- `Islands`: by mesh in the order given, then lowest face. `Rect` is the UVs' own bounds: its min corner is on a whole
  texel (for a lone island), its max corner anywhere in the last texel of its cell. `Turn` is 0 or 90, (u, v) to (-v, u).
- `Island.Density` (added to the spec's fields) is the island's own, since a share group's smaller islands, and every
  island under `keep`, differ from the common one.
- `Density`: the common texels per metre; under `keep` the mean over the whole surface, sqrt(texel area / real area).
- `Occupancy`: UV area over `Into`'s. In a group each island adds its area less the most any one earlier island of the
  group covers of it: exact for copies stacked or side by side, an estimate for three or more partly overlapping.
- `InputOverlaps`: summed per island pair, over 1e-6 UV units squared; A before B in `Islands` order. Within one mesh too.
- `TilingCleared`: names of the meshes that came in marked tiling, for T-352 to clear in the store.

**Refusals**, as `Element: Message`, numbers as examples:

- `meshes: the list is empty; name the meshes to pack`
- `meshes['deck'].faces[7]: no UVs; unwrap or project_uvs first` (one per face, so a wholly unmapped mesh gives one per
  face: T-352 may want to cap the list)
- `meshes['line'].faces[0]: the island of 1 face has no UV extent: its UVs all lie on one point or one line; unwrap or project_uvs it again`
- `size: 15 is out of range; it must be 16 to 8192 texels`
- `gutter: 256 is out of range; it must be at least 0 and less than a quarter of size (256)`
- `into: every value must be a finite number`
- `into: [0.5, 0, 0.5, 1] has no area; u1 must exceed u0 and v1 exceed v0`
- `density: 0 is not a density; it must be 'even', 'keep' or a finite number of texels per metre greater than 0`
- `density: 1 of 3 islands cannot be placed at 600 texels per metre, size 1024 and a gutter of 4; the largest density that fits is 506`
  (outcome 2; the clause after `;` is left out when no density fits)
- `size: 1 island cannot be placed at size 16 with a gutter of 3, at any density; give a larger size, a smaller gutter or a larger into`
- `share[0][1].mesh: no mesh named 'x' in the pack; its meshes are a, g`
- `share[0][1].face: mesh 'a': face 3 is not a face of the mesh, which has 3`
- `share[0][1].face: mesh 'a': face 2 is deleted`
- `share[1][1]: the island of meshes['a'].faces[0] is already in share[0]; an island goes in one group` (also when the two
  groups name it by different faces)
- `share[0]: names 1 island; a share group needs at least 2`

**Choices and limits**

- No `Model` overload: this API sees only the meshes it is given, so a mesh name unknown to the model, and a fractional
  `uv_offset`, are T-352's to refuse.
- Share density: the island with the largest 3D area decides, the first of equals.
- A tiling mesh's islands are left out of `InputOverlaps`, and so is a pair with one tiling side, as
  `check` leaves them (T-298): their UVs are metres that repeat.
- Islands are cut by the UVs alone, as the milestone decided. A seam marked after mapping, with the same UVs on both
  sides, does not cut.
- The turn lays every block wider than tall, `Orient`'s rule, whatever `Into`'s shape. A tall narrow `Into` can so
  pack at a lower density than with `rotate: false`.
- An island may pass its cell by a thousandth of a texel (`Slack`), so float rounding does not cost a whole texel. The
  gutter is exact to that. Gutter is an int.
- `Into` edges off a whole texel are taken inward. The fit is a bisection over a packing that is not strictly monotone,
  as `unwrap`'s is.

**Checked by a scratch run, not a test**: every mapped mesh in `samples/`, each file alone and all together (383 islands)
at 1024, 4096 (`keep`) and 8192 with gutter 0: no overlap after any pack, so 1e-6 held at 8192. Occupancy was 0.21 to
0.90. In Release, 20,000 islands took 0.7 s and two 40,000-face grids 2.1 s.
