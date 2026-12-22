---
description: >-
  Structured overlap report in UV pack acceptance rounds
---
# T-396 — Structured overlap report in UV pack acceptance rounds

**Status:** Open

**Pri:** P3

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

## Goal

Later UV pack acceptance rounds end with a structured list of the overlaps the agent found, each marked deliberate or mistake, so the verdict on a plant is checked mechanically rather than read from free text.

## Scope

- The brief's closing request for the list.
- A parser and a check on the list.
- Negatives for the check.
- A rerun of the round.

## Notes

- From M-44's review (RV-185, RV-188, RV-190): three rounds of regex over free text kept missing wordings either way; T-355 now reads the verdict instead of testing it.
- The brief must not name the plant.
