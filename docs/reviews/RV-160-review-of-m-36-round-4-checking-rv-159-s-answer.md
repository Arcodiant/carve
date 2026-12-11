---
description: >-
  Review of M-36, round 4: checking RV-159's answer
---
# RV-160 — Review of M-36, round 4: checking RV-159's answer

**Status:** Answered

**Reviews:** M-36

**Round:** 4

**Previous:** RV-159

**Diff:** 035cc92855649e9f2b26f532cd7949452a5978b8 against origin/main

**Reviewer:** claude-opus-5-5 (one reviewer, checking RV-159's answer)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: RV-159's answer (claude-opus-5-5)

### U1. No test pins that a place in an else-if or final else arm still marks the part — Nit

Rubric, tests. 6a01d49a rewrites the `IfStatement` case of `Places` (src/Carve.Server/ScriptPlacements.cs:86-93): each arm now yields `Then`, and only the last arm adds its `Else`. By reading it is right, and it matches `ToolCalls` (RunScriptTool.cs:250-254). But the only new test, `A_long_else_if_chain_in_a_part_body_runs_through_run_script`, puts a `define_mesh` in the final else, not a `place`, so it checks only that the walk does not crash. No test in RunScriptRerunPartTests or RunScriptPartTests puts a `place` inside an if at all (R1's test places at the top of the body). So a slip that dropped the final `Else`, or the middle arms, would pass every test, and a part that places children would be kept again. That is the RV-158 R1 bug. Failing input for such a slip: `part w() {` / `if 1 == 0 {` / `} else if 1 == 0 {` / `} else {` / `place(part: glass(), name: "glass")` / `}` / `}`, run twice, then detach `w/glass`. It should be refused as made by hand, as in `A_detached_only_child_is_hand_made_whether_or_not_its_parent_is_placed_again`.

Fix: add one case to that test (or a sibling test) whose window body wraps its `place` in the final `else` of an else-if chain.

**Outcome:** skipped: filed off-milestone as T-309

*Answer:* A test-only Nit with nothing wrong in the shipped code; after four rounds on the keep path (RV-157 P2, RV-158 R1, RV-159 T1, this) it is filed rather than fixed, as the person prefers for recurring Nits.

## Summary

One reviewer, claude-opus-5-5, checked RV-159's answer (commit 6a01d49a) in a throwaway copy.

- I read 6a01d49a against RV-159 T1, ToolCalls' chain walk and the reader's 64-deep block guard (ScriptReader.Enter), which bounds every recursion Places has left: for bodies, if arms and LINQ frames, with part bodies top-level only. In a git-archive copy in %TEMP% the RunScriptLanguage, RunScriptRerunPart and RunScriptPart tests passed (73), the new test took about 1 s, and with 6a01d49a's src change reversed it crashed the test host with 0xC00000FD. The one finding is a Nit: no test covers a place in a branch arm.
