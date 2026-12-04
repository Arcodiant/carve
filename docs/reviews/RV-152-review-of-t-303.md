---
description: >-
  Review of T-303
---
# RV-152 — Review of T-303

**Status:** Answered

**Reviews:** T-303

**Round:** 1

**Previous:** —

**Diff:** e11bc11f04481cf96892a90b48d098b35ca7b95d against main

**Reviewer:** Claude Opus 5.5

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

### angle reads 180 on a flat flipped edge and 90 next to a degenerate face (Nit)

`Facts.Angle` (`src/Carve.Core/MeshQuery.cs:293-299`) takes any edge with `Faces.Count == 2`, including a flipped one
(both uses `LoToHi` the same, so `IsManifold` is false): two coplanar faces wound inconsistently have opposite normals, so
the edge reads 180 and is `sharp`. A zero-area face has `FaceNormal` (0, 0, 0) (`PolygonMesh.Unit`), so the dot is 0 and
every edge of it reads 90 and is `sharp`. Both follow the Scope's words literally ("degrees between the normals"), but the
Reference text in `src/Carve.Server/SelectTool.cs` ("0 when they are flat") reads as if a flat flipped edge gives 0.
Found by reading the code, not run. Low severity: either say in the Reference that angle follows the faces' winding (a
flipped edge reads near 180), or leave it; `check` already names flipped edges and degenerate faces.

**Outcome:** fixed

Select's help reference now says two faces wound against each other read 180 and a face of no area reads 90 at its edges, both sharp, and that check names them; behaviour kept as the Scope words it.

### An edge of no length is horizontal (Nit)

`Facts.Direction` (`src/Carve.Core/MeshQuery.cs:283-290`) gives (0, 0, 0) for a zero-length edge, so `horizontal`
(`dir.y > -0.01 and dir.y < 0.01`) is true for it. The As built records this; the Reference says only "zero for an edge
of no length", leaving the agent to work out that `horizontal` picks such edges. No test pins either the zero case or the
tie rule ("the first of equal ones"). Low severity; a clause in the Reference ("so it counts as horizontal") and one
assertion would close it.

**Outcome:** fixed

The help reference says an edge of no length is horizontal. Not tested: `PolygonMesh.Create` refuses a mesh with one (zero area or degenerate outline), so no test mesh can carry it; the tie rule gained `A_tie_goes_to_the_first_axis`.

### The edge flag-equals-comparison test cannot tell the thresholds apart (Nit)

`An_edge_flag_is_its_comparison` (`tests/Carve.Core.Tests/MeshQueryTests.cs:582-590`) runs on the 16-segment cylinder,
where every `dir.y` is exactly 0 or 1 and every angle is 22.5 or 90, so a flag coded as `>= 0.9f`, `> 0.95f` or
`angle > 25` would pass it too. The face version uses a sphere, which has more spread. Low severity, since the code is
plainly the comparison; a sphere or cone (sloped edges, varied angles) would make the test check what its name says.

**Outcome:** fixed

`An_edge_flag_is_its_comparison` now runs on the cylinder and a 16 x 9 sphere (sloped edges, varied angles), and checks each flag is not every edge. RV-153 found this still cannot tell the thresholds apart; filed as T-308.

## Summary

Each flag is coded as exactly the Scope's float comparison, `normal.y`/`dir.y`/`angle` read the same functions the flags
do, the sign rule (largest magnitude made positive, first on a tie) is right, and the NaN guard makes every operator
including `!=` false for an edge without two faces while `not` still inverts as expected; no existing number can be NaN,
so nothing else changes. The Scope's tests are all present and pass (MeshQueryTests 189, select/help/query-argument
server tests 77), the guide's cylinder claim holds at the default 16 segments, and the texts match the code. Only nits:
the angle of flipped/degenerate faces, the zero-length edge counting as horizontal, and a weak edge-equivalence test.
