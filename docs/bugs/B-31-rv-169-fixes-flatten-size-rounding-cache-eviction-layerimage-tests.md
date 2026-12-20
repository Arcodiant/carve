---
description: >-
  RV-169 fixes: flatten size rounding, cache eviction, LayerImage tests
---
# B-31 — RV-169 fixes: flatten size rounding, cache eviction, LayerImage tests

**Status:** In Progress

**Severity:** Major

**Milestone:** M-30

**Verify:** graphs-unit, graphs-regression, server-unit, scenario-layered

## Symptom

The four findings of [RV-169](../reviews/RV-169-re-review-of-m-30.md), the re-review of M-30.

The person's rule for the flatten size (2026-12-20), replacing the one of 2026-12-19: the largest of every graph
`size` in the stack and every base PNG slot's width, **rounded up to a power of two and capped at 4096**; when no graph
in the stack names a size, **never below 1024**. A stack whose graphs all name 256 still flattens at 256.

## Cause

## Fix

## Verified by
