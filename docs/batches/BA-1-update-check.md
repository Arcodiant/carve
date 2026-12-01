---
description: >-
  carve and patina know their own version and tell the agent when a newer one is tagged on GitHub
---
# BA-1 — Update check

**Status:** Active

**Milestone:** — (standalone)

## Why

An agent using carve or patina cannot tell it is running an old build. Neither server knows its own version today: no project sets one, so ServerInfo reports the default. This batch first stamps the version from the release tags. It then checks GitHub for a newer tag and tells the agent once per session.

## Members

- [ ] [T-241](../tasks/T-241-minver-stamp-the-release-version-from-git-tags.md) — MinVer: stamp the release version from git tags
- [ ] [T-242](../tasks/T-242-tell-the-agent-when-a-newer-carve-is-tagged-on-github.md) — Tell the agent when a newer carve is tagged on GitHub

## Notes

- Raised in a discussion on 2026-11-27. The person chose MinVer for the version and asked for the two tasks as one batch. T-242 depends on T-241.

### Retrospective (2026-12-01)

- **As planned:** both members landed in one pass each, with no hand-off and no rework. T-241 ran on Sonnet 5.5 (13 tool calls). T-242 ran on Opus 5.5 (49 tool calls), because the SDK's call-tool filter API was unconfirmed. It confirmed the API against the referenced 2.3.0 package: `WithRequestFilters(f => f.AddCallToolFilter(...))`. The Sonnet tier held for the concrete member.
- **Not as planned:** the batch's `## Members` list had no links, so `plan` found no members until the list was put in cairn's checklist form. T-242 found that GitHub pages its tag list at 30 and the repo already has 37 tags, so it asks for `per_page=100`. A `shortcut:` comment marks that limit. Each member's `finish` could not delete its task worktree folder (`branches/task/T-241`, `branches/task/T-242`), because the agent's shell was still inside it. Both are unregistered from git and can be deleted by hand.
- **Batch verify:** every unit and regression suite passed (28 ran, 7 carried). `review` is the one failing check, and the review round before `finish` answers it.
- **Never verified:** no real carve or patina process has told an agent about a newer version against live GitHub. The tests stub the fetch, and the endpoint was only checked with curl. Nobody read the stamped version off a built binary, and no `update.ps1` publish was run, since that would replace the published copy. The published copy is stamped only if the main repo has the tags fetched locally. CI with `fetch-depth: 0` has not run yet. `.github/workflows/ci.yml` is an input of no test suite (a verify warning).
- **Known and left:** the 100-tag page limit (the `shortcut:` comment). Patina has no `help` tool, so it gets the notice only in a tool result.
