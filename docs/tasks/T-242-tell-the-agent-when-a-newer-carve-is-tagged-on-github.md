---
description: >-
  A background check of GitHub's tags at startup in Carve.Hosting, one notice per session in a tool result and in help {}, with an opt-out
---
# T-242 — Tell the agent when a newer carve is tagged on GitHub

**Status:** In Progress

**Pri:** P3

**Milestone:** — (off-milestone)

**Batch:** BA-1

**Depends on:** T-241

**Verify:** server-unit, patina-unit, scenario-cube

## Goal

When a newer carve is tagged on GitHub, the agent using carve or patina is told so once per session, without calling anything. The notice names the version it runs and the version that is out.

## Scope

- Put the check in `src/Carve.Hosting`, so carve and patina both get it. It starts in the background when the server starts and does not delay startup or `initialize`.
  - It sends `GET https://api.github.com/repos/Arcodiant/carve/tags`. The request is public and unauthenticated, and its `User-Agent` is the product name and version only. The API does not sort the tags, so it takes the highest `vX.Y.Z` tag in semantic-version order and ignores tags of any other form.
  - It compares that tag with the running version from T-241 by semantic-version precedence. A prerelease such as `0.20.1-alpha.0.3` counts as newer than `0.20.0`.
  - It has a 3-second timeout. If the request fails, the answer is not 200 (the rate limit is 60 an hour per address), the JSON cannot be read, or no tag matches, the check ends silently. It writes a line to the server's log file and tells the agent nothing.
  - It runs once per process, with no cache file.
- When a newer tag is found, add one line as an extra text block to the first tool result returned after the check finishes, and to no other: `carve 0.21.0 is available (this is 0.20.0). Update the checkout or the published copy; what changed is in docs/changelog.` Patina's line names patina.
  - Do this in one place for every tool, not tool by tool. Use the MCP SDK's call-tool filter; in ModelContextProtocol 2.3 that should be `WithRequestFilters`/`AddCallToolFilter`, which still needs confirming.
  - Leave error results alone and add the line to the next result that is not an error.
- While a newer version is known, `help {}` always ends with the same line, so an agent that missed the first notice can still find it. This applies to carve's `HelpTool` and to patina's equivalent if it has one.
- The configuration key `UpdateCheck` = `false` turns the check off. Read it through the host's configuration, so that both the environment variable `UpdateCheck=false` and the argument `--UpdateCheck false` work. Document it in the README beside the build instructions.
- Add tests in `tests/Carve.Server.Tests` (no GPU, no network). The GitHub fetch sits behind a seam that the tests replace with a stub. The tests cover:
  - picking the tag from an unsorted list with non-semver tags, against prerelease running versions;
  - newer, equal, older and failed checks;
  - the notice appearing on exactly one result and skipping error results;
  - `help {}` carrying the notice;
  - the opt-out stopping the fetch.
- No suite reaches GitHub: under test, the check is off or stubbed.

## Notes

- Decided in the 2026-11-27 discussion with the person:
  - Read tags rather than GitHub Releases. The repo has tags up to `v0.20.0` and no Releases, so `releases/latest` returns 404.
  - Make the check passive rather than a tool, because an agent would not call an update tool unprompted.
  - Put the notice in a tool result, not in the MCP `instructions`. Those are sent at `initialize`, before the check can finish.
- Carve cannot update itself. It runs either through `dotnet run` from a checkout or as the published copy that `update.ps1` refreshes, so the notice can only inform.

### As built

Model: Opus 5.5.

- `src/Carve.Hosting/UpdateCheck.cs`: the check. `UpdateCheck(product, running, HttpMessageHandler? handler)`; the handler is the test seam (the network when null). `RunAsync` sends the unauthenticated GET with `User-Agent: <product>/<version>` and a 3 s timeout, takes the highest `^v\d+\.\d+\.\d+$` tag (`Latest`), compares it with `IsNewer` (a release tag beats a prerelease of the same X.Y.Z), and sets `Notice`; every failure (exception, timeout, non-200, bad JSON, no tag, unparseable running version) logs one line and ends. `Stamp` adds `Notice` as an extra text block to the first non-error result after the check finishes, once (an `Interlocked` flag); a result whose text already holds the notice (`help {}`) counts as the telling and gets no second block.
- The request is `.../tags?per_page=100`, not the bare URL: the API pages at 30 and the repo already has 37 tags (checked live with curl, highest `v0.24.0`). A `shortcut:` comment marks the 100-tag limit.
- Filter API, confirmed in `modelcontextprotocol/2.3.0/lib/net10.0/ModelContextProtocol.xml` in the NuGet cache: `IMcpServerBuilder.WithRequestFilters(Action<IMcpRequestFilterBuilder>)` with `IMcpRequestFilterBuilder.AddCallToolFilter(McpRequestFilter<CallToolRequestParams, CallToolResult>)`. `UpdateCheck.Register` adds the singleton, the filter, and, unless configuration `UpdateCheck` is `false` (case-insensitive), a hosted service whose `StartAsync` starts the check on `Task.Run` and returns at once. `EngineHost.RunAsync` calls it after `AddServer` with `EngineHost.VersionOf(options.Product)`, so carve and patina both get it, from the host's layered configuration (environment and command line).
- `HelpTool` takes an optional `UpdateCheck` (constructor, resolved by `ActivatorUtilities`); `help {}` ends with the notice while one is known. Patina has no help tool, so nothing there.
- Check off under test: `CarveProcess` and patina's three process launchers (`PatinaProcessTests`, `ExportBoundedMemoryTests`, `TransformDistanceBoundedMemoryTests`) set `UpdateCheck=false` in the child's environment; `scripts/bounded-run.ps1` (every scenario script, the viewer and the acceptance scripts go through it) sets `$env:UpdateCheck = 'false'` before starting dotnet. `ToolHarness` and patina's harness register no check unless a test passes one (`ToolHarness(update: ...)`), with a stub handler.
- Tests: `tests/Carve.Server.Tests/UpdateCheckTests.cs` (server-unit): tag picking from an unsorted list with non-semver tags, precedence against prerelease running versions, newer/equal/older/failed (non-200, rate limit, bad JSON, throwing handler), User-Agent and no auth, the notice on exactly one result skipping an error, `help {}` carrying it, and `UpdateCheck=false` from the command line and from a real environment variable stopping the fetch.
- `**Verify:**` names `scenario-cube` only because `scripts/bounded-run.ps1` changed and the coverage check asked for a scenario; no frames were expected to change and the suite passed its golden comparison.
- README: a paragraph under "Build and test" on the check, the line the agent sees, and the `UpdateCheck=false` / `--UpdateCheck false` opt-out.
- Not checked: a real carve or patina process telling an agent over stdio against live GitHub (the live endpoint's shape was checked with curl only).
