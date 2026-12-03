---
description: >-
  Review of M-43, round 3: checking RV-137's answers
---
# RV-138 — Review of M-43, round 3: checking RV-137's answers

**Status:** Answered

**Reviews:** M-43

**Round:** 3

**Previous:** RV-137

**Diff:** d48ea18c8b3dc51646526ee5ef833e772b840cd5 against origin/main

**Reviewer:** claude-opus-5-5

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

### T-286's As built ends the ruling with a stray, repeated sentence
**Where:** `docs/tasks/T-286-the-sweep-tool.md:74` · **Rubric:** tracker hygiene · **Severity:** nit

After "filed off-milestone as T-307." the line goes on "the 135-degree limit and `TryBuild`'s refusal stay as backstops." The sentence starts in lower case and repeats what the sentence before it already says ("the length rule is kept as built, with the twist rule, the 135-degree limit and `TryBuild`"). It looks like an edit left half done.

**Outcome:** fixed

*Answer:* the leftover lower-case sentence is removed; the sentence before it already says the 135-degree limit and `TryBuild` stay.

### The `TryBuild` test's comment credits the wrong randomized check
**Where:** `tests/Carve.Server.Tests/SweepToolTests.cs:97` · **Rubric:** correctness (documentation) · **Severity:** nit

The comment says "no input reached it in RV-137's round-2 randomized check". RV-137's own randomized check is the one that did reach it: 3 accepted inputs threw in `Build`. The check that found none was the fixer's 40,000-path run after the fix. The comment should name that run, or just say no known input reaches it now that `Problems` tests the side faces.

**Outcome:** fixed

*Answer:* the comment now credits the 40,000-path randomized check run after RV-137's fix, not RV-137's own check.

## Summary

One reviewer (claude-opus-5-5) checked RV-137's 4 answers against `git diff 2f825f96 HEAD` (7aa52790, 69d4a669, b5653af9 and the answer commit). The cairn core rubric was applied. The spec was Waystone's filter's sweep ruling as recorded in T-286's As built, and the ruling itself was not reopened.

All 4 answers hold:
- **Twist rule.** `Problems` places each segment's rings with the same `Placer` that `Build` uses, so it gets the same floats. It splits the quads with the shared `SideCorners` and then runs `PolygonMesh.Create`. Every check in `Create`, and the `PlanarDeviation` and `FaceSize` tolerances, are per face. So a segment's side faces tested on their own get the same verdict as inside the full mesh. Reversing a face for `inward` does not change its geometry. The rule therefore refuses only what `Build` would throw on. The message names `path[i]`. After a length refusal the loop does `continue`, so one segment never gets two errors.
  - Throwaway check (`%TEMP%\rv138sweep`): 30,000 random open and closed 3- to 5-point paths, `up` either +y or a random tilt, with the 0.2 square, the L and a 10-point star. 15,080 were accepted. Each accepted path was built outward and inward: none threw, and every mesh had `MeshHealth` with no problems or warnings, one closed shell and consistent winding. 8 paths were refused by the twist rule and 660 by the length rule.
  - The two new tests would fail without the rule (an empty list against `Assert.Equal`/`Assert.Single`, and an `InvalidOperationException` against `Assert.Throws<ArgumentOutOfRangeException>`).
  - Cost: a 200 x 999 pitched path takes 0.45 s in `Problems` and 1.18 s in `Build` (which includes `Problems`).
- **`Up_decides_the_side`.** The assertion on the end-ring vertex fails if `up` is ignored: for -y the expected side flips. `AssertSound(b)` now covers the tilted `up`.
- **`MeshToolSupport`.** Each method has its own summary.
- **T-287 byte.** No control bytes other than LF and tab in the 18 docs, guide and CLAUDE.md files the milestone changed, read from the HEAD blobs with CRLF normalised.

The help Reference and short description, the guide's sweep section and T-286's As built state the length rule (exact on a planar bend, may over-refuse on a pitched one) and the twist rule accurately. T-307 exists, is off-milestone and P3, and `cairn lint` is clean on it. Its empty `## Scope` matches the repo's other filed tasks (T-302).

Ran: the Sweep tests in Core (40) and Server (12), all passing, and `cairn lint` (clean).

Not checked: the full unit and regression suites, the scenario stages, the rest of the milestone outside this diff, and whether the length rule's over-refusal matches the fixer's 5,633 figure (T-307's subject).
