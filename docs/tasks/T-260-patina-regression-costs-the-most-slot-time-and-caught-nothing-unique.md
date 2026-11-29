---
description: >-
  patina-regression costs the most slot time and caught nothing unique
---
# T-260 — patina-regression costs the most slot time and caught nothing unique

**Status:** Open

**Pri:** P3

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

## Goal

`patina-regression`'s cost is weighed against what it catches.

## Scope

- In `cairn test report --since 2d` on 2026-11-29 (M-10's retrospective), `patina-regression` cost the most slot time of any suite (21,489 slot-s in the window, about 75,000 slot-s a week, 66.5 runs a week) and caught nothing unique (`uniq` 0, no failures). `server-regression` was next (17,874 slot-s, one failure, `uniq` 0).
- M-10 changed nothing in patina, yet the milestone's verify ran it fresh for 1,433 s. Check why its inputs moved (a `dotnet-closure` over shared projects?), and whether its bounded-memory exports can be narrowed or triggered only by changes to `Patina.Graphs`' evaluation.
- Any change to what it checks goes to the person first.

## Notes
