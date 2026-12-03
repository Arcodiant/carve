---
description: >-
  sweep carries an outline along a path, open or closed, wound outward or inward, with UVs in metres, as a tool and a script statement
---
# T-286 — The sweep tool

**Status:** Done

**Pri:** P1

**Milestone:** M-43

**Batch:** — (standalone)

**Depends on:** T-283

**Verify:** core-unit, server-unit, scenario-shapes, scenario-replay

## Goal

One call carries a flat outline along a path of points: a window frame round its opening, a handle, a cornice. It
winds outward, or inward with an `interior` mesh, and its UVs are in metres.

## Scope

- **Core** `src/Carve.Core/Sweep.cs`: `Sweep.Build(outline, path, closed, up, inward)`.
  - The outline is points `[x, y]` in its own plane. Along the path, its x axis is the side vector (tangent x up) and
    its y axis is perpendicular to both. `up` defaults to +y.
  - At each inner corner the outline is mitred: it is placed on the bisecting plane and stretched across it, so the
    swept piece keeps its thickness.
  - An open path is capped at both ends with single faces, which may be concave. A closed path joins its last point to
    its first, with no caps.
  - Outward or `inward` with the `interior` flag, as `prism`. The mesh is closed, and `check` is silent.
- **Refusals**, each naming its argument: an outline that is degenerate or self-crossing; fewer than 2 path points
  (3 when closed); repeated consecutive points; a segment parallel to `up`; a corner turning more than 135 degrees;
  more than 1,024 path points.
- **UVs in metres**, never mirrored: u = distance round the outline, v = distance along the path's centreline. Caps as
  `prism`'s caps.
- **Tool** `sweep {name, outline, path, closed?, up?, inward?, verbosity?}` in `src/Carve.Server/SweepTool.cs`,
  conventions as `wall` and `prism`.
- **Docs**: a section in [guide/meshes-colours-and-surfaces.md](../../guide/meshes-colours-and-surfaces.md), a row in
  [guide/tools.md](../../guide/tools.md).
- **Replay**: `EveryToolStage` calls `sweep` open and closed.
- **Content**: `scenarios/Carve.Scenario.Shapes/SweepStage.cs`, one line in `ShapesStages.cs`.
  - A picture frame: an L outline swept round a closed rectangle 1.2 x 0.8.
  - A handle: an octagon swept along a bent open path of 4 points, not symmetric.
  - Each is shaded from the front, the back left and above, in the wireframe and in the checker look. Probes are
    worked from the geometry, with breaks `sweep-no-mitre` and `sweep-twist` (the frame flipped at one corner).

## Notes

- Ruled by the person (2026-12-02): inward where asked, with the `interior` flag; UVs in metres, part-local.
- M-36's room sweeps the window frame (a closed path) and the door handle (an open path).
- Defaults open to loosening: the fixed `up` frame (no rotation-minimising frame), the 135-degree corner limit and the
  1,024-point cap. Settle the corner limit from a measured frame of the mitre, not by eye. Anything the spec does not
  settle goes back to the person.
- Shared files with T-284 and T-285 are add-only, so a conflict is settled by keeping both sides.

### As built

Model: Sonnet 5.5 (claude-sonnet-5-5).

- `src/Carve.Core/Sweep.cs` (`Sweep.Problems`, `Sweep.Build`), `src/Carve.Server/SweepTool.cs` (registered after `wall`; `sweep {name, outline, path, closed?, up?, inward?, drop_targets?, verbosity?}`; `inward` winds inward and sets the mesh's `interior` flag as given, so a replace without it clears it). Tests: `SweepTests` (core), `SweepToolTests`, a `VerbosityToolTests` row, tool count 56 to 57 (58 with T-285's prism after the rebase, which kept both sides in the shared files).
- Geometry: ring r is the outline at path point r (id = r x outline count + j); sides per segment then per outline edge, then on an open path the start and end caps. The corner ring is on the bisecting plane (each segment's offset line slid to the plane, the two averaged; exact on a planar bend, which every example is; a corner that both turns and pitches gives a slightly non-planar quad, not refused as the spec lists no such refusal). Outward or inward is decided from the signed volume. UVs are never mirrored: u runs round the outline the way that keeps the UV area against the winding (so it may run against the outline's order), v is the centreline distance of the ring, so on a mitred face v is stretched slightly across the cut. Caps use the outline's own metres, (x, -y) at the start and (x, y) at the end of an outward sweep. Caps share the metre range with the sides, so `check` reports UV overlap on an open sweep (as T-284 ruled for wall); a closed sweep is silent.
- Refusals all as specified, each naming its argument; the 135-degree corner limit and fixed `up` stand as planned (corner limit not loosened, and not measured from a frame of a sharp mitre; the scenario's corners are 90, 63 and 27 degrees). Not refused, not in spec: a sweep whose mitre stretch exceeds a short segment, or a path that crosses itself.
- Docs: `guide/meshes-colours-and-surfaces.md` section, `guide/tools.md` row, `help {"tool":"sweep"}` entry. `EveryToolStage` calls `sweep` closed (inward) and open.
- Scenario: `SweepStage.cs` (one line in `ShapesStages.cs`): a rebated L section swept round a flat 1.2 x 0.8 rectangle (up +y, the default), and an octagon swept along a bent open 4-point path. Vertices, outward normals (frame by an inside/outside test of the ring; handle by pointing away from the centreline) and every corner UV are worked from the geometry; check silent on the frame and UV overlap only on the handle; shaded front/back-left/top, wireframe, checker views with cell hues read against the UV. The frame lies flat and has its lip on the outer edge because the shared wireframe rule counts every edge of a front-facing face as visible, which an occluded crease of a concave section on the camera's own side breaks (the first, upright-vertical L failed it); the rule was not changed. Breaks `sweep-no-mitre` (17 checks fail) and `sweep-twist` (6) each fail the scenario.
- Frames: a subagent reviewed all 13: no defects. Not checked: no frame of an inward sweep; the `export` of an interior sweep through the engine.
- RV-136 round 1 (Sonnet 5.5), each ruling Waystone's filter's answer of 2026-12-03 for the person to confirm or overturn:
  - End cap: the end cap's UVs are now `(-x, -y)` (upright from outside, as prism's z = 0 cap), the start cap `(x, -y)`; the UV area keeps the sign the sides have (never mirrored), inward swaps the two. The first build recorded `(x, y)` without raising it as a deviation. `SweepStage`'s cap prediction, the sweep help and the guide were updated.
  - Turn-and-pitch corner: a side quad that `check`'s own planarity test (`PolygonMesh.PlanarDeviation`, now shared by `MeshReport` and the sweep) would call non-planar is built as two consecutive triangles, split from its first corner to its third, UVs unmirrored on both; a planar quad stays one face, nothing is refused. The faces after a split have higher ids (the help says so). The review's path (`[0,0,0],[1,0,0],[1.5,1,0],[1.5,2,0.3]`, up +z, a 0.1 x 0.06 L) now gives `check` silent and a closed mesh. A tilted `up` on the old bent-path test now also splits some sides (31 faces, not 20), so that test compares vertex counts.
  - Caps: the outline is at most 1,024 points (refused before its quadratic scan), and outline points x path points over 200,000 is refused naming both arguments. Measured: a 200-point outline on a 999-point path (199,800 vertices, 199,602 faces) takes 2.2 s to build and about 2.1 s for `check`'s health and report (Core calls, not through the tool); the cap stays.
  - Near-degenerate input: path points and outline points within a millionth of the figure's size are a repeat, an outline under a millionth of the path's size is refused, each naming its argument; a `Build` throw is turned by the tool into a refusal (`TryBuild`).
  - The 135-degree limit, measured (square outline 0.2 wide, a U-bend of two equal turns): the mitre stretch is 2.61x at 135 degrees, 2.56x at 134 and 1.41x at 90 (1 / cos of half the turn), as the help says. The corner angle is not what folds the mesh: a segment between two corners shorter than about the outline's width times 2 tan(half the turn) does (at 135 degrees the inside edge's travel along the segment was 0.517 on a 1.0 segment and 0.017 on 0.5, and a 0.3 segment failed to build with "face is self-intersecting"; at 90 degrees a 0.05 segment also folds). Before this round that was an unhandled exception, now the tool's refusal, though it names no argument. The limit is unchanged. `Problems` now refuses the fold up front (RV-136, Sonnet 5.5; Waystone's filter's ruling of 2026-12-03, for the person to confirm or overturn): for each segment it places both end rings exactly as `Build` does and takes, over the outline's points, the start ring's offset along the segment minus the end ring's; a segment no longer than that is refused as `path[i]: the segment to path[j] is L long, too short for the mitres at its two ends; it needs more than N`. The sum is exact on a planar bend, not width x 2 tan(half the turn). It is not exact where the corners also pitch (RV-137; Opus 5.5's round-2 fix): there `Placer` averages the two slid offsets, so (a) the rings can twist across each other with every point still ahead, which this rule missed (RV-137's path built a bowtie side quad), and (b) a ring point can land behind with the sweep still building and `check` silent, the side turned inside out between the corners, which `check` cannot see and this rule refuses. For (a) `Problems` now also places each segment's two rings as `Build` does, splits its side quads as `Build` does and runs `PolygonMesh.Create` on them; a segment with a face it refuses is refused as `path[i]: ... its corners pitch so its rings twist across each other, folding a side face; it needs a longer segment or gentler corners`. That test refuses only what `Build` would throw on. A throwaway check under %TEMP%\sweepfold (not committed; 40,000 random open and closed 3- to 5-point paths, `up` +y, the 0.2 square and the 0.1 x 0.06 L, `Build` also run with `Problems` bypassed): 12,309 accepted, none threw or failed `check`; of the paths refused by the fold rules alone, 5,633 pitched paths would have built with `check` silent, all by the length rule, and 4,275 of the 4,414 square-outline ones among them had a side face pointing in toward the centreline on the refused segment (inside out, which `check` cannot see); on 20,000 planar paths it was 0. Ruling (Waystone's filter's, 2026-12-03, for the person to confirm or overturn): refuse folds, including those `check` cannot see; refuse nothing on a margin. The earlier "refuse nothing that builds and passes `check`" was meant to forbid a margin, not to accept inside-out sweeps, so (b) stands: the length rule is kept as built, with the twist rule, the 135-degree limit and `TryBuild`. Refusing a pitched segment only where a side face actually turns inward is filed off-milestone as T-307. the 135-degree limit and `TryBuild`'s refusal stay as backstops. Boundary figures (square outline 0.2 wide, a U-bend of two equal turns): 0.4828 m at 135 degrees (0.1 x 2 tan 67.5) and 0.2 m at 90, so 0.3 m at 135 and 0.05 m at 90 are refused, a segment 0.1% over builds with `check` silent and one 0.1% under is refused; the scenario's frame and handle and `EveryToolStage`'s sweeps are still accepted.
  - Seams: `SweepTests` asserts every edge of every face is a seam.
