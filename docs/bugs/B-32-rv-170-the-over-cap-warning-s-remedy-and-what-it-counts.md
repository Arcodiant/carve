---
description: >-
  RV-170: the over-cap warning's remedy and what it counts
---
# B-32 — RV-170: the over-cap warning's remedy and what it counts

**Status:** In Progress

**Severity:** Major

**Milestone:** M-30

**Verify:** server-unit

## Symptom

The two findings of [RV-170](../reviews/RV-170-third-review-of-m-30.md), answered by Waystone's filter
(2026-12-20), for the person to confirm or overturn:

1. Remove "render one mesh at a time" from the over-cap warning: `render` flattens every mesh that wears the material,
   so that remedy cannot work.
2. When deciding whether to warn, count every bake the call needs (plain graph slot bakes as well as flattens)
   against the 512 MiB cap.

Each gets a unit test. Not here: the cap, and flattening only the drawn meshes; those go to
T-310, whose Notes gain a line citing RV-170.

## Cause

## Fix

## Verified by
