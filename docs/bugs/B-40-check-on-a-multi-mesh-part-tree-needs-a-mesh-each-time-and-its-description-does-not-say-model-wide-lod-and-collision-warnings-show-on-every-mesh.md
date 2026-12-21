---
description: >-
  T-334 rounds 1-3: all three sessions met 'mesh: required, since the model has 6 meshes' and ran check six times. check's description says it checks the current mesh yet its answer carries model-wide LOD and collision warnings; none says whether one call covers them, or that there is no whole-model check. Fix: say it in check's description and help. Found by the T-334 acceptance run (model claude-sonnet-5-5).
---
# B-40 — check on a multi-mesh part tree needs a mesh each time and its description does not say model-wide LOD and collision warnings show on every mesh

**Status:** Open

**Severity:** Major

**Milestone:** — (off-milestone)

## Symptom

Seen again in B-49's rounds 4 to 6 (3 of 3): six `check` calls for the six meshes; `check` with no `mesh` answers "the current mesh is unchanged", wording that suggests check changes something (round 4).

## Cause

## Fix

## Verified by
