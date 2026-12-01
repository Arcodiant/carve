---
description: >-
  Review of BA-1
---
# RV-121 — Review of BA-1

**Status:** Answered

**Reviews:** BA-1

**Round:** 1

**Previous:** —

**Diff:** 3fd8a02cdc13a954664c5a3dd68ef62bf54b43a3 against origin/main

**Reviewer:** Claude Opus 5.5 (claude-opus-5-5)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

### Acceptance rounds run the published carve and patina with the check on

`scripts/prepare-script-round.ps1:36`, `scripts/prepare-shapes-round.ps1:35` and `scripts/prepare-weathering-round.ps1:48` write the round's `.mcp.json` with no `env` entry, so the servers they publish start with the update check on. Each measured agent session then calls GitHub. If a newer `vX.Y.Z` tag exists than the build (a round prepared from a branch behind the latest tag, or from a clone without tags, which builds as `0.0.0-alpha.0`), the agent under test also gets the notice in a tool result. That is input the round did not plan for, in a transcript that the acceptance suites (`Carve.ScriptAcceptance.Tests` and the others) grade. T-242's Scope says "No suite reaches GitHub", and `bounded-run.ps1` and the test launchers were covered, but these three launchers were not. Adding `env = @{ UpdateCheck = 'false' }` to each server entry would close it. Rubric point 1 (correctness: what it breaks elsewhere).

Severity: Minor

**Outcome:** fixed

### `bounded-run.ps1` leaves `UpdateCheck=false` in the caller's session

`scripts/bounded-run.ps1:24` sets `$env:UpdateCheck = 'false'` in the PowerShell process that dot-sources it and never restores it. The scripts are normally run as `scripts/run-scenario.ps1` (or `.\scripts\run-scenario.ps1`) from an interactive pwsh, which runs them in that same process. The person's shell then keeps `UpdateCheck=false`, and any carve or patina started from that shell afterwards (for example `dotnet run --project src/Carve.Server`) has the check silently off. Setting it only for the child, or restoring it in the existing `finally`, would keep it local. Rubric point 1.

Severity: Nit

**Outcome:** fixed

### README gives the request URL without `per_page=100`

`README.md:52` documents `GET https://api.github.com/repos/Arcodiant/carve/tags`, but the request sent is `.../tags?per_page=100` (`src/Carve.Hosting/UpdateCheck.cs:26`). As built explains why, since the API pages at 30 and the repo has 37 tags. The README should state the request that is actually sent. Rubric point 1 (README accuracy, under the working rule that the README is kept current).

Severity: Nit

**Outcome:** fixed

## Summary

One reviewer read the whole diff, because the change is small and in one area (`Carve.Hosting`'s version and update check, plus the test and script launchers). I built it and ran `UpdateCheckTests`, `EngineHostVersionTests` and the help tests in `Carve.Server.Tests` (38 passed).

The core is correct against both specs:
- **Concurrency and startup.** The check starts on `Task.Run` from a hosted service that returns at once, so neither startup nor `initialize` waits on it. `_notice` is volatile and the one telling is an `Interlocked.Exchange`, so concurrent calls give exactly one notice. An error result, or a result before the check finishes, leaves the flag unset.
- **Failure paths.** A timeout (the 3 s `HttpClient.Timeout`, which also covers the body), a non-200 answer, bad JSON, no matching tag and an unparseable running version all end inside the one `try`/`catch` with a log line. Nothing reaches the agent.
- **Version comparison.** Semver precedence is right for a release tag against a release or prerelease running version, including MinVer's `X.Y.(Z+1)-alpha.0.N`.
- **Logging.** Logs go to stderr and the temp-folder log file, never to stdout.
- **Opt-out.** It is read from EngineHost's layered configuration (environment and command line, case-insensitive `false`).
- **Description lengths.** No tool description changed, so the 3,686-character rule is unaffected.
- **Network in tests.** In-process tests register the check only with a stub handler, and every server-process launcher in the test projects, plus `bounded-run.ps1`, turns it off.

The findings are one Minor (the acceptance-round launchers leave the check on) and two Nits. None blocks the merge.
