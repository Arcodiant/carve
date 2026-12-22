---
description: >-
  T-334 rounds 1-3: no agent called set_collision 0 so the convexity warning (Hut's L-shaped level 0) was never met; all three chose level 1 from renders, and all three called Hut level 0 'inside out' (it is the L-shape plant) and said check did not flag it, and that no description says kept levels are unchecked (only the chosen collision level's convexity is). Decide whether check or help should state this, and what the plant now tests. Model claude-sonnet-5-5.
---
# B-43 — Nothing tells an agent that kept levels are not checked for winding, and check does not warn of a non-convex collision level before set_collision is called on it

**Status:** Open

**Severity:** Major

**Milestone:** — (off-milestone)

## Symptom

Seen again in B-49's rounds 4 to 6 (Hut now outward): `set_collision`'s answer lists points per part but not whether each is convex (round 5 found the flag in `get_parts`, not from `check`); `check`'s warning says "keep a simpler level" while the level that cured it, 1, is a finer one than 0, in all three rounds.

## Cause

## Fix

## Verified by
