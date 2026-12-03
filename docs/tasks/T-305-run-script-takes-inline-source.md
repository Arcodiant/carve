---
description: >-
  run_script runs script text given in the call, so an agent builds a model in one call without writing a file first
---
# T-305 — run_script takes inline source

**Status:** In Progress

**Pri:** P2

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** server-unit, scenario-replay

## Goal

An agent that has written a whole script sends it to `run_script` as text and builds the model in one call, as Forma's
`eval` does, without a separate file write that costs a call and leaves a file behind.

## Scope

- `run_script` takes exactly one of `path` and `source` (a string, the script's text); both or neither is refused,
  naming the two. `params` works the same way with either.
- With `source`, a relative file argument in a statement (and a nested `run_script`'s path) resolves against carve's
  working directory, since there is no script folder. The budgets and the 8-deep nesting limit are unchanged. A
  `source` over 1,000,000 characters is refused.
- An error names the line of the source, as for a file.
- **The record and reruns**: settle with the person before building (see Notes). Whatever is chosen, `save_script`
  writes the call as made, `run_script(source: "...", params: {...})`, with the source escaped as a string.
- **Texts**: `run_script`'s description (re-measured under 3,686), the `scripts` help topic, and
  [guide/scripts.md](../../guide/scripts.md).
- **Tests**: `source` builds the same model as the same text from a file; both `path` and `source` refused; a relative
  `open` in a source resolves against the working directory; a `save_script` after an inline run writes a line that,
  run again, rebuilds the model.

## Notes

- From the discussion of 2026-12-02 comparing Carve with Forma. The saving is the number of calls, not the syntax:
  Forma's pipe form itself was judged not worth taking, since a Carve statement is exactly one tool call.
- Agreed by the person in that discussion: the task, P2, no milestone.
- **Open, for the person**: a run is recorded by its script's path and SHA-256, and a rerun of the same path replaces
  only the meshes that run made. An inline run has no path. Either key it by the SHA-256 of its source alone (a rerun
  with any change to the text is a new run and does not replace the old one), or record inline runs with no key, so
  they are never replaced by a rerun and their meshes are hand-made from then on.
- Sits beside T-300 and T-301, filed from the same day's scripting feedback.
