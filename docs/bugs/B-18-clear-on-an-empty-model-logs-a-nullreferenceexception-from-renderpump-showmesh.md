---
description: >-
  clear on an empty model logs a NullReferenceException from RenderPump.ShowMesh
---
# B-18 — clear on an empty model logs a NullReferenceException from RenderPump.ShowMesh

**Status:** Open

**Severity:** Minor

**Milestone:** — (off-milestone)

## Symptom

Found by M-10's T-214 (2026-11-28). `clear` on an empty model logs a NullReferenceException from `RenderPump.ShowMesh` -> `MeshReport.Create` (three times in one scenario-shapes run). The call itself succeeds. Not an engine need.

## Cause

## Fix

## Verified by
