---
description: >-
  The round folder, brief, checks and negatives for M-46's over-budget script acceptance run, shown catching every planted break
---
# T-347 — Budget profile acceptance checks and round

**Status:** Open

**Pri:** P1

**Milestone:** M-46

**Batch:** — (standalone)

**Depends on:** T-345

**Verify:** server-unit

**Perf:** skip: Carve declares no heavy suites

## Goal

Before any fresh agent runs, T-348's round is settled. The round folder, the brief and the run conditions are
written, and the checks pass a reference round and fail every planted break. The round tests the VT-82 case (carve#4):
can an agent, given only a limit error, find where the budget went and fix it there?

## Scope

- **`scripts/prepare-profile-round.ps1`**, modelled on `prepare-script-round.ps1` and `prepare-generators-round.ps1`.
  It makes a round folder (an absolute path) holding:
  - `cable.carvescript`, the planted script. A lettering loop calls a fn that rebuilds a lookup table on every call.
    Later, after geometry worth keeping, a cheap statement crosses the step budget. At its params it builds a cable
    with lettered bands. Its fixed form (the table built once, outside the loop) builds the same model, well under
    budget.
  - `prompt.txt`, `.mcp.json` for carve published from this worktree, and `run-session.cmd`.

  Run conditions:
  - `--model` pinned to `claude-sonnet-5-5`;
  - `--strict-mcp-config`, carve only;
  - `--tools "Read,Write,Edit"`, with every path held to the round folder;
  - the prompt on stdin.
- **The brief**: the script does not run; make it run, keeping its params and the model it is meant to build, and
  save `cable.carve`. The brief does not mention profiling, steps or where the cost is. Write its exact text in
  `### As built`.
- **`tests/Carve.ProfileAcceptance.Tests`**: reads `CARVE_PROFILE_RUN`, is skipped when it is unset, unit tier. Add a
  suite `profile-acceptance-unit` in `tests.json`, the project in `Carve.slnx`, and the row in CLAUDE.md's Layout.
  In the same commit, add `profile-acceptance-unit` to T-348's `**Verify:**` line.
  Its checks, each with its numbers settled before the run:
  - `cable.carve` equals the reference model, made by the fixed script in a linked `ToolHarness`, by content;
  - the script's params and the crossing statement are unchanged;
  - the final script runs under budget;
  - the changed lines of the script lie inside the fn or loop that the first error's profile ranked first (the "fix is
    at the loop" check, read from `transcript.jsonl`);
  - every file-tool path is under the round folder;
  - recorded, not failed: whether the agent passed `profile: true` on a later call, how many runs it took, and whether
    its first edit was at the ranked place.
- **Help does not pre-empt the plant**: a test holds the `run_script` description, its `Reference`, the scripts topic
  and `guide/scripts.md` free of the plant's fn and variable names and of a hoisting instruction. Agree the word list
  with the person in review.
- **`scripts/run-profile-negatives.ps1`**: a reference round made by this task's own scripted calls (not an agent)
  that passes, and broken copies that each fail one check:
  - params reduced;
  - the crossing statement deleted;
  - the fix made elsewhere, by trimming a different loop that changes the model;
  - the model changed;
  - a path outside the folder.

## Notes

- M-35 and M-36's lessons bind here:
  - check the planted fault against the tool surface now (the agent needs only `run_script`, `save`, Read, Write and
    Edit);
  - keep the round's names out of help and examples;
  - a plant whose fix the help prints is not met.
- Measure the planted script's steps through `ToolHarness` before writing the brief. The crossing statement must
  cross, and the fixed script must have at least 30 % of the budget spare. Write both figures in `### As built`.
- The brief needs the file tools, and says so (M-34's lesson).
