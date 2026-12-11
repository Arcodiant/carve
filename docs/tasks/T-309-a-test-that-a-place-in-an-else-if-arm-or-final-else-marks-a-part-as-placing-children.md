---
description: >-
  A test that a place in an else-if arm or final else marks a part as placing children
---
# T-309 — A test that a place in an else-if arm or final else marks a part as placing children

**Status:** Open

**Pri:** P3

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** server-unit

## Goal

A test holds that a `place` in an else-if arm or in the final `else` of a part body marks the part as placing children, so it is never kept on a rerun (M-36's RV-158 R1). Today no test puts a `place` inside an `if`, so a slip in `Places`' arm walk (`src/Carve.Server/ScriptPlacements.cs`) would bring R1's bug back with every test passing. Found as RV-160 U1 (a Nit), filed rather than fixed after four review rounds on the keep path.

## Scope

- In `tests/Carve.Server.Tests/RunScriptRerunPartTests.cs`, a case of `A_detached_only_child_is_hand_made_whether_or_not_its_parent_is_placed_again` (or a sibling test) whose part body puts its `place` in an else-if arm, and one in the final `else`: after detaching the child, the rerun is refused as made by hand.
- Show each fails when that arm is skipped in `Places`.

## Notes
