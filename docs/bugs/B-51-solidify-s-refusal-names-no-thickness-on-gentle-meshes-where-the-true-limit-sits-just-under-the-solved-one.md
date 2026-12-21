---
description: >-
  Solidify's refusal names no thickness on gentle meshes where the true limit sits just under the solved one
---
# B-51 — Solidify's refusal names no thickness on gentle meshes where the true limit sits just under the solved one

**Status:** Open

**Severity:** Minor

**Milestone:** — (off-milestone)

**Verify:** core-unit, server-unit

## Symptom

Found by [RV-182](../reviews/RV-182-review-of-m-14-round-4-b-48.md) in M-14's review, after three rounds on this one hint, so it was filed off the milestone.

1. On gently curved sheets the solved largest thickness overshoots the true limit by under 1%. The one check build then fails, and the refusal names nothing. On 100 random 9 x 9 sheets (heights within 0.02, asked 5, offset -1), 14 name nothing, where B-45's halving named the true limit on all 100. The fix the review suggested is one more build a little under the solved value, for example 0.99 times it.
2. A solved value not under the thickness asked is never tried, though it may build. On RV-181's steep sheet at offset 0, asking 0.2, 0.19 or 0.1 names nothing, though the solved 0.2034 builds. M-14 corrected the help sentence and the code comment to say so; the behaviour stays.

3. The comment at `src/Carve.Core/MeshSolidify.cs` (about line 136) gives a false reason for not trying a solved value at or above the thickness asked ("to keep a refusal to one extra build"): `Fits()` caches its one build, so the count would not change. The real reason is that the message calls it "the largest thickness that fits". Found by [RV-183](../reviews/RV-183-review-of-m-14-round-5-the-refusal-text-corrected-after-rv-182.md); correct it with this fix.

## Cause

## Fix

## Verified by
