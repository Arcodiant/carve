---
description: >-
  A fresh agent brings an over-budget script under the step budget from the limit error's profile alone, with the model unchanged
---
# T-348 — Budget profile acceptance run

**Status:** Open

**Pri:** P1

**Milestone:** M-46

**Batch:** — (standalone)

**Depends on:** T-346, T-347

**Verify:** server-unit

**Perf:** skip: Carve declares no heavy suites

## Goal

A fresh agent on Sonnet 5.5 brings the planted over-budget script under budget, guided by the limit error's profile,
with the model it was meant to build unchanged. The run's checks pass, or what failed is reported to the person with
the transcript.

## Scope

- Prepare the round with `scripts/prepare-profile-round.ps1` into `artifacts/profile-round/<n>/`, and run
  `run-session.cmd`.
- Run T-347's checks on the folder (`CARVE_PROFILE_RUN`). Record each check's outcome and the recorded-only facts in
  `### As built`, with what the agent said was unclear.
- One round. If it fails a check, stop and report to the person: the transcript, the profile the agent saw, and what
  it did. Do not change the help or the brief and run again without the person's word.
- **The milestone's retrospective notes**: how many runs the agent needed, whether it asked for `profile: true`, and
  whether it read the help. Write them in `### As built`.

## Notes

- Ask, don't land: a check the round fails is not loosened. A check that reads the transcript wrongly is fixed under
  the person's ruling.
- The orchestrator checks the round folder and the checks' output, not this member's report (M-36's lesson).
- `profile-acceptance-unit` is added by T-347, which also adds it to this item's `**Verify:**` line in the same commit.
