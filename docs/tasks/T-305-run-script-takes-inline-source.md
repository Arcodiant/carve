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

### As built

- `run_script` takes `source` (a string) or `path`, exactly one: both is refused as `path and source: give one of the
  two, not both`, neither as `path or source: required, one of the two, but both are missing`. The schema no longer
  marks `path` required. `params` and `verbosity` are unchanged. A source over `RunScriptTool.MaxSource` (1,000,000
  characters) is refused, pointing at a file.
- A source runs as a file's script would (`RunScriptTool.Inline`, beside `Load`): same budgets, nesting limit,
  `line L:` errors (a format error reads `run_script: source: line L, column C: ...`, a failed run
  `...; nothing of the source was kept`). Its folder is carve's working directory (the server's root `ToolFolder`),
  for a call and for a nested `run_script(source: ...)` statement inside a file script alike.
- **The record (the person's ruling, 2026-12-03): a source given in a call is not recorded.** Its frame is keyed
  `source` inside the run only (`Frame.Inline`; one a run, and a refusal says `made by source`), and `Finish` writes no
  `GeneratedRun` for it, so its meshes are hand-made once it ends.
- **A `run_script(source: ...)` statement in a file (Waystone's filter's answer of 2026-12-03 to RV-146 F1, for the
  person to confirm or overturn)** has no frame of its own: it runs in its calling script's frame (`ScriptRun.Run`'s
  `caller`), as though its text stood in that file, so its meshes are recorded under the file and a rerun of the file
  replaces them; two in one run keep both (RV-146 F2). Only a file closes a cycle; a nested source still counts toward
  the 8-deep limit. Sending the same or changed text again is refused where it remakes them
  (`'mesh' was made by hand`) unless the script starts with `clear()` after its params. The journal entry gets no
  `Hash` for an inline run, so save_script's stale warning and open's `out_of_date` never name one.
- `save_script` needed no change: it writes the call as made, `run_script(source: "...", params: {...})` with the text
  as one escaped string, and its usual `detach` of hand-made meshes; replaying that file rebuilds the `.carve` byte for
  byte (tested).
- Relative paths inside a source are kept as written, so a saved script replays them against carve's working
  directory, not the script's folder (RV-146 F5, documented).
- Texts: `run_script`'s description, save_script's (the source form), (re-measured, under 3,686 by `HelpToolTests`), the `scripts` help topic,
  [guide/scripts.md](../../guide/scripts.md) (a new paragraph) and the `run_script` row of `guide/tools.md`.
- Tests: `RunScriptSourceTests` (source equals file, by result and `get_mesh`; no record and the resend refusal; both,
  neither and a non-string refused; the 1,000,000 limit at and over; relative `open` from a source and from a source
  nested in a `sub/` script; the line of an error; save_script then replay byte for byte; a file with two nested sources recorded under the file,
  rerun with both replaced; a refusal naming `source`).
- Not verified: a source with CRLF line ends (parsed as given, untested); nothing visible changed, so no frames.
