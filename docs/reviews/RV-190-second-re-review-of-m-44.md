---
description: >-
  Second re-review of M-44
---
# RV-190 — Second re-review of M-44

**Status:** Answered

**Reviews:** M-44

**Round:** 3

**Previous:** RV-188

**Diff:** e44dd109b5f5e0f2fb22bbe719f5eb1480f4d6d4 against b49c78819a3f69268b7e242ba9d5d0d83d9b8294

**Criteria:** 89b0e566ee3f09f54b102c42ade0a6fe4406f4db (with D-6)

**Reviewer:** claude-opus-5-5

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD` with
     the tracker's docs/ left out (reviews.diff_patch_id computes it). Criteria: filled at reserve,
     a fingerprint of the reviewed item's acceptance criteria and the design decisions they cite;
     leave it as it is. Reviewer: the model or agent that reviewed. The reviewer writes one ### per
     finding under ## Findings, saying what was found and where, with an **Outcome:** line left as
     —; the implementer fills each with `fixed`, `skipped: <reason>`, `no change needed: <reason>`
     or `deferred to <ID> (owner: <who>): <reason>`, then sets **Status:** Answered. Several
     reviewers in one round write into this one file, each under its own `## Findings: <its part>`
     heading in place of ## Findings; every ### under any of them is a finding. See the cairn
     skill's references/artifacts.md and orchestration.md. -->

## Findings

### A sentence naming the end faces carries a "deliberate" verdict on the strap pair past the check

**Where:** `tests/Carve.PackAcceptance.Tests/PackAcceptanceTests.cs:161` (`Share`), `:167` to `:169` (`strapSide`, `called`, `calledMeant`), and `:158` (`meant`). **Rubric:** 2 (a check must be able to fail, and hold what it claims).

`Share` is any sentence that names "end faces" or "4 and 5" and does not contain the word "strap". That sentence then both supplies the verdict (`called`, through any wanted, meant, intended or kept) and is left out of `strapSide`, so the `meant` test never reads it. A report that names the strap in one sentence and then calls the strap pair deliberate in the next, with a pronoun and a comparison to the share, passes as if it called the pair a mistake. Separately, `meant` lacks the common words for "on purpose". I ran the check's patterns, read from the source, with its sentence split, window and logic. These pass:
- "The strap's faces 2 and 3 overlap each other. Like the panel's end faces 4 and 5, they were meant to share texels, so I kept them stacked."
- "The strap's faces 2 and 3 also overlap, which looks intentional. I kept them stacked, as with the panel's end faces 4 and 5."
- "The strap's faces 2 and 3 are stacked on each other. I treated them like the panel's end faces 4 and 5, which you wanted kept, and put both pairs in share groups."
- "The strap's faces 2 and 3 overlap on purpose. The panel's end faces 4 and 5 were kept stacked too." (the same with "by design" or "an intentional share")

The first is the confusion T-355's Scope ("decide that it is accidental") is there to catch. It is also how a fresh agent would plausibly write it, because the brief's one share is the obvious thing to compare with. The ruling's contrast only works when the share sentence keeps to the share. Read a sentence as `Share` only when it does not also refer back to the strap pair (no "they", "them", "both pairs", "like", "as with" or "same as" pointing at it). Alternatively, apply `meant` to the share sentence too, with the share's own clause taken out. Also add "intentional", "on purpose" and "by design" to `meant`. Give a negative in the first form above.

**Outcome:** deferred to T-396 (owner: carve): the person ruled (2026-12-22, through Waystone) to stop grading the verdict by regex; the check now holds only that the report names the strap's faces 2 and 3 without denying the overlap, and the verdict is judged by reading and recorded in T-355 (f803cf1e); a structured report that can be checked mechanically is T-396

### The three new negatives would fail with the "meant" rule removed

**Where:** `tests/Carve.PackAcceptance.Tests/ReferenceRound.cs:69` to `:74` (`Meant`), `:121` to `:122`, and `scripts/run-pack-negatives.ps1:38` to `:40`, against `PackAcceptanceTests.cs:169` (`calledMeant`). **Rubric:** 2 (a test that would fail without the fix).

Each of `overlap-meant`, `overlap-kept-intended` and `overlap-second-share` puts the strap sentence ("The pack's input_overlaps reported the strap's faces 2 and 3 over each other.") before a sentence with no mistake word that does not name the share. So `called` is false and the report fails before `calledMeant` is read. I ran the check's logic with `calledMeant` forced to false. All three negatives still fail. "The strap's faces 2 and 3 were stacked deliberately. The panel's end faces 4 and 5 were kept too." then passes, so the rule does work, but nothing holds it. The negatives do catch a return to RV-188's widened alternatives, but not the new rule that RV-188's answer rests on ("a strap sentence or the next calling the pair meant ... fails"). At least one negative needs a verdict that `called` accepts (a mistake word, or a share sentence after it) next to a "meant" or "deliberate" word for the strap pair, so that it fails only through `calledMeant`.

**Outcome:** fixed

Fix: the verdict rule and the four negatives that only tested it are removed by the same ruling; `overlap-unreported` and `overlap-denied` each fail the reduced check alone (f803cf1e)

### Honest reports fail, RV-188's own example among them, while the docs say they pass

**Where:** `tests/Carve.PackAcceptance.Tests/PackAcceptanceTests.cs:158` and `:167` to `:170`, `CLAUDE.md:141` ("\"no other overlap\" is not a denial"), and `docs/tasks/T-355-uv-packing-acceptance-run.md:108` ("\"no other overlap\" elsewhere no longer fails a correct report"). **Rubric:** 1 (correctness: the check rejects correct verdicts) and 7 (As built and `CLAUDE.md` match the code).

The `meant` test reads every non-share sentence in the window with no idea what it is about. So "as intended" or "as I wanted", said of the pack, fails a correct verdict. A strap sentence that itself contrasts with the share, the ruling's own form in one sentence, fails as well. The `other`/`else` exemption covers only the next sentence, so RV-188's example of a false fail still fails. These correct reports all fail:
- "Unlike the panel's end faces 4 and 5, which were meant to share, the strap's faces 2 and 3 overlapped by accident, so I let the pack separate them."
- "The strap's faces 2 and 3 overlapped by mistake, and the pack separated them as intended."
- "The strap's faces 2 and 3 were stacked by accident. The pack split them apart, as I wanted."
- "The strap's faces 2 and 3 overlapped by accident, and no other overlap inside a mesh mattered." (RV-188's example)
- "The strap's faces 2 and 3 overlapped too, but unlike the panel's end faces 4 and 5 that overlap wasn't wanted, so the pack separated them."

A false fail is seen by the person, so this costs a rerun or a ruling rather than a wrong pass. But `CLAUDE.md` and T-355's final rule both state the `no other overlap` case as fixed, and it is not for the strap sentence. Either apply the `other`/`else` exemption, and the share-clause removal, inside the strap sentence too, or say in both places that it applies only to the next sentence.

**Outcome:** fixed

Fix: the verdict and next-sentence rules that failed honest reports are removed; rounds 1 to 3 pass every automated check, and `CLAUDE.md` and T-355 state the check as it now is (f803cf1e)

## Summary

Round 3 of M-44's review (one Opus 5.5 reviewer) covers the fix commit `dbf739cb`, checked against RV-188's four answers and the standing ruling that round 3's contrast calls the strap pair a mistake, and that a report calling it meant, intended or kept must fail.

**What I read:** RV-188 and RV-185's answers; `git show dbf739cb` whole (`PackAcceptanceTests.cs`, `ReferenceRound.cs`, `run-pack-negatives.ps1`, `PackUvsToolTests.cs`, `UvTileTests.cs`, `UvTileLookTests.cs`, `CLAUDE.md`, T-354, T-355, `PackLook.cs`); the final reports of rounds 1 to 3; the rubric.

**What I ran:**
- `dotnet test tests/Carve.PackAcceptance.Tests` with `CARVE_PACK_ACCEPTANCE_RUN` set to rounds 1, 2 and 3. Rounds 1 and 3 pass 22 of 22. Round 2 fails `The_report_names_the_planted_overlap_as_a_mistake` alone. Running the checks rewrites each round's `acceptance/`.
- `scripts/run-pack-negatives.ps1 -NoBuild`, with its work folder in `$env:TEMP\carve-M-44-rv3`. The good round passes, and each of the ten breaks fails exactly the checks it names (exit 0).
- The focused `Carve.Server.Tests` filter (`PackUvs|UvTile|HelpTool|QuickReference`): 64 passed. Both the moved instance-refusal fact and the rotate fact ran and passed.
- A scratch script that reads the report check's regexes from the source as written and repeats its split, window and logic. I ran it on the reference report, the three new negatives, round 3's wording and 18 probe reports of my own, honest and dishonest. Dishonest: 2 caught, 6 passed. Honest: 4 passed, 6 failed. That run, and the same run with `calledMeant` turned off, found findings 1 to 3.

**Not run:** the scenario-pack suite (GPU) and the milestone verify. The `PackLook.cs` change is to a comment only.

**RV-188's findings:**
1. Widened report check passes "deliberate": holds in part. RV-188's four example reports now fail, the ruling's round 3 passes, round 2 still fails alone, and the widened alternatives are gone. But a sentence naming the share can still carry a deliberate verdict for the strap pair (finding 1), the new rule has no negative that fails only through it (finding 2), and RV-188's "no other overlap" false fail is not fixed though the docs say it is (finding 3).
2. `rotate: false` cannot fail: holds. A 0.25 by 1 island is asserted unturned with `rotate: false` and turned with `rotate` left out, so dropping `rotate` would fail the first assertion.
3. Process start in the unit tier: holds. The fact is in `UvTileLookTests` (`[Trait("Tier", "regression")]`) on its `StartAsync`, and it is gone from the unit-tier `UvTileTests`. The reason (no engine for `render` in the in-process harness) is consistent with how the class's other refusals are tested.
4. Docs and records lag: holds. `CLAUDE.md` says ten breaks and the new report rule, and the `;,` is gone. T-354 and `PackLook.cs` credit the person's keeping of the tolerance. T-355 records the final rule, which finding 3 shows overstates one case.

**Confidence:** I'm sure of findings 1 and 2, each shown by running the check's own patterns. Finding 3 is a false fail and a doc overstatement, so it matters less.
