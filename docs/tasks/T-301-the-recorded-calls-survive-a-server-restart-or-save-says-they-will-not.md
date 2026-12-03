---
description: >-
  The list of calls save_script writes lives only in the Carve process; keep it in the .carve file, or have save warn when calls since the last save_script are unwritten
---
# T-301 — The recorded calls survive a server restart, or save says they will not

**Status:** Open

**Pri:** P2

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** server-unit

## Goal

From scripting feedback, 2026-12-02 (issue 3). The list `save_script` writes is not in the `.carve` file, so if the
Carve server restarts before `save_script` is called, the history behind the model is gone. The `scripts` help topic
says so, but `save`'s description, where people look, does not.

## Scope

Ask the person which before building:

- **(a)** keep the list in the `.carve` file next to the model (a file version bump; `open` of a whole model restores
  it), or
- **(b)** `save`'s result warns when calls since the last `save_script` have not been written to a script.

Either way, `save`'s description says plainly that the recorded calls are not kept unless (a) is chosen.

## Notes

- (b) is the smaller change; (a) also covers a crash before `save`.
