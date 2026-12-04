---
description: >-
  Review of T-303, round 2
---
# RV-153 — Review of T-303, round 2

**Status:** Answered

**Reviews:** T-303

**Round:** 2

**Previous:** RV-152

**Diff:** ddd71df786131411fc8fdb34afc5ccf328daf2d1 against main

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

### The sphere added to the edge flag-equals-comparison test still cannot tell the thresholds apart (Nit)

RV-152's third answer says `An_edge_flag_is_its_comparison` (`tests/Carve.Core.Tests/MeshQueryTests.cs:582-595`) now
separates thresholds because "the sphere's edges slope and its angles vary". Worked out for `Primitives.Sphere(0.5f, 16,
9)` (Newell normals, the sign rule): its edges' `dir.y` take only 0, +-0.174, +-0.5, 0.766, 0.940 and 1.0, and its
dihedral angles run 3.96 to 22.5 degrees, all under 30. So `sharp` is empty on the sphere (the `NotEqual(all, ...)`
check passes trivially), and with the cylinder's 22.5/90 a `sharp` coded as `angle > 25` or `angle > 60` still passes;
`vertical` as `> 0.95` and `horizontal` as `< 0.1` pass too. The comment at line 588 overstates what it checks. Low
severity, since the code is plainly the comparison; a mesh with a dihedral angle between 22.5 and 90 near 30 (e.g. a
low-segment cylinder or a box with a bevelled edge) and a `dir.y` near 0.99 would make it real, or the comment could
say it guards only the shape of the comparison. This is the second round on this nit.

**Outcome:** skipped: second round on this Nit; filed as T-308 (off-milestone), which also corrects the test's comment.

## Summary

The other two RV-152 answers hold: the help Reference states the 180/90 readings for flipped and zero-area faces and
that a zero-length edge is horizontal, and `A_tie_goes_to_the_first_axis` pins the tie rule. Re-reading the whole change,
each flag is exactly its Scope comparison, the NaN guard is right, every Scope test is present, the name lists, select's
description, help Reference and guide agree with the code, and the filtered tests pass (MeshQueryTests 190;
SelectTool/HelpToolTests 66, which include the 3,686-character cut). Only the nit above, on the round-1 test fix.
