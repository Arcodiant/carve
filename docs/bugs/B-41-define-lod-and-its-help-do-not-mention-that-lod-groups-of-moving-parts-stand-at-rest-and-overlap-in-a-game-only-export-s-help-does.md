---
description: >-
  T-334 rounds 1-3 (all three reports): the moving-part LOD warning shows only on export and in export's help ('ModelParts' unexplained, and 'stand at rest' does not say all levels are drawn overlapped); define_lod, where the LODs are planned, says nothing. Agents found no way in the tools to have both LODs and turning blades. Fix the text; whether the engine can draw a moving part's LODs is an engine need to record per CLAUDE.md, not a request. Model claude-sonnet-5-5.
---
# B-41 — define_lod and its help do not mention that LOD groups of moving parts stand at rest and overlap in a game; only export's help does

**Status:** Open

**Severity:** Major

**Milestone:** — (off-milestone)

## Symptom

Seen again in B-49's rounds 4 to 6 (3 of 3): the moving-part overlap is in `export`'s help and result only; rounds 5 and 6 also report that where cuts overlap the coarsest wins and a part's cut takes its subtree, so a child cannot be finer than its parent's cut, and ask for an example in `define_lod`'s help.

## Cause

## Fix

## Verified by
