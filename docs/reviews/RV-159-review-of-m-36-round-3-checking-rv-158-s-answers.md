---
description: >-
  Review of M-36, round 3: checking RV-158's answers
---
# RV-159 — Review of M-36, round 3: checking RV-158's answers

**Status:** Answered

**Reviews:** M-36

**Round:** 3

**Previous:** RV-158

**Diff:** 5d89c9a675c6cc21415f4b9af7df279b065375b0 against origin/main

**Reviewer:** claude-opus-5-5 (one reviewer, checking RV-158's answers)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: RV-158's answers (claude-opus-5-5)

### T1. R1's `Places` walks an else-if chain by recursion, so a long chain in a part body crashes the server — Minor

Rubric 1, correctness. The new declaration walk (src/Carve.Server/ScriptPlacements.cs:81-87) recurses into `IfStatement.Else` (`IfStatement i => Places(i.Then) || Places(i.Else)`, line 85). It runs for every top-level part before anything runs (RunScriptTool.cs:441). An `else if` is an `Else` that holds one `IfStatement`, and the reader's nesting guard does not count it. So the recursion depth is the chain's length. This is RV-114 F3 again: the reader (ScriptReader.cs:302), the interpreter (ScriptInterpreter.cs:278), the key printer (ScriptPartKey.cs:132) and `ToolCalls` (RunScriptTool.cs:251) were each changed to walk the chain in a loop so that its length never reaches the stack. `Places` is the one walk that does not.

Failing input. I put this in a throwaway copy, with `A_long_else_if_chain_runs_through_run_script`'s script moved into a part body:

```
part p() {
let x = 0
if x == 1 {
} else if x == 1 {      (100,000 such arms)
} else {
define_mesh(name: "a", ...)
}
}
place(part: p(), name: "q")
```

`run_script` ends the test host with exit code -1073741571 (0xC00000FD, stack overflow). That crash cannot be caught, and the session's unsaved model is lost with it. With line 441 commented out, the same test passes.

Fix: walk the chain the way `ToolCalls` does, e.g. `IfStatement i => Arms(i).Any(a => Places(a.Then))`, with the arms taken in a loop while `Else is [IfStatement next]`, plus the final `Else`. Add the part-body case above to `A_long_else_if_chain_runs_through_run_script`, or as a sibling test.

**Outcome:** fixed

*Answer:* `Places` walks an else-if chain in a loop (a `Chain` helper with `ToolCalls`' arm logic) and still finds a `place` in loops, if/else-if/else arms and nested blocks, not in called parts. `RunScriptLanguageTests.A_long_else_if_chain_in_a_part_body_runs_through_run_script` runs a part body with a 100,000-arm chain; without the fix the test host crashed with a stack overflow (6a01d49a).

## Summary

One reviewer, claude-opus-5-5, checked RV-158's answers (commits 2d02aabb and ee630492) and probed in a throwaway copy.

- I read 2d02aabb and ee630492 against RV-158's R1, R2, S1 and S2. I ran RunScriptRerunPartTests, RerunToolTests, ScriptPartTests and HelpToolTests in a git-archive copy in %TEMP% (82 pass, the 3,686 cap included), and confirmed that the new detach test fails its one-window case on 06bb8e15's code. R1 closes the gap at its root: `parenting` is built from the declaration, reaches loops and ifs, does not reach into called parts (parts are top-level only), and leaves children keepable. `Model.Reordered` keeps every unranked item in its slot, as the one exceptions wording in help scripts, guide/scripts.md and D-8 says. The stale T-291 and M-36 lines are corrected, D-8's grammar and reserved-words sentence match ScriptReader.Postfix, and the export docs match GlbParts.Plan. The one new problem, T1, came from a probe with a 100,000-arm else-if chain in a part body.
