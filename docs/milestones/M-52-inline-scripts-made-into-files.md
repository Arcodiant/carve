---
description: >-
  Write an inline source run out as a readable script file through MCP, so it gets file runs' recorded reruns, relative paths and reuse of unchanged parts
---
# M-52 — Inline scripts made into files

**Status:** Planned

**Depends on:** M-35, M-36

**One-liner:** *Write an inline source run out as a readable script file through MCP, so it gets file runs' recorded reruns, relative paths and reuse of unchanged parts*

## What this milestone delivers

An agent limited to MCP calls writes its program as `run_script(source: ...)`, and `save_script` keeps that as one
escaped string. A file run ([M-35](M-35-a-model-from-a-script.md), [M-36](M-36-parts-written-once.md)) already records
reruns, resolves paths against the script and keeps unchanged placements. This moves an inline program into that
workflow without leaving MCP.

- An explicit export of a source run as readable multiline source, or a companion script. The existing replay
  journal stays as it is.
- Parameters, scope and relative resource references kept, so the file reopened by path from another working
  directory resolves the same graphs.

Content: the exported script of a keyboard, a helper in it edited and the file run again, with unaffected placements
kept under the existing rules.

## Why

From the VT-82 terminal build's revised requests (2026-12-20, draft 9). The build was a test of what an agent makes
through MCP calls only, so it wrote no script file itself. `save_script` then kept its 529-line program as one escaped
string in a replay call, which is hard to edit.

## Open at planning

- Relative paths inside a source run resolve against carve's working directory: how the export rewrites them for the
  file's folder.
- Whether the export is a `save_script` option or a tool of its own.
- **Importing named functions and parts from another file** without running its top-level calls, with cycles and name
  conflicts reported: the request's independent follow-up. Here, or a milestone of its own.

## Required tasks

Not planned yet.

## Retrospective
