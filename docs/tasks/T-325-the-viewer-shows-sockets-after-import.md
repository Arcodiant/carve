---
description: >-
  The model viewer reads the exported rover's socket nodes and pivot extras from the .glb and draws them, the interim until engine need 11
---
# T-325 — The viewer shows sockets after import

**Status:** Open

**Pri:** P2

**Milestone:** M-13

**Batch:** — (standalone)

**Depends on:** T-324

**Verify:** viewer-cube, scenario-parts

## Goal

The stand-in game shows the rover's sockets and pivots from the exported file alone, by the route a game must take
until engine need 11 is met.

## Scope

- **`spikes/Carve.ModelViewer` gains `--sockets`.**
  - It reads the `.glb`'s JSON chunk (SharpGLTF or `System.Text.Json`; no Carve reference) for nodes carrying
    `extras.carve.socket` and `extras.carve.pivot`, in T-322's layout.
  - It composes each node's transform up its node chain.
  - It draws the markers with T-323's colours and shapes (a tripod per socket, a cyan axis and arc per pivot), over its
    fixed views.
  - Mark the code `// Interim until engine need 11: ...`.
- **`scripts/run-sockets-scenario.ps1`** runs the viewer on the run's `rover-marked.glb` with `--sky --sockets`,
  giving `viewer-front` and `viewer-angle`, between the scenario and the load checks, as the parts script does.
- **Checks in `tests/Carve.SocketsLoad.Tests`:**
  - `view.json` lists every socket and pivot read from the file, each equal to `MarkSpec` by value;
  - the viewer frames by hue: each tripod's red, green and blue near its projected end, and cyan along the Mast's
    axis;
  - by order: the Seat is on its side, which a mirrored view fails.
- **The viewer's own fixture cube**, with no sockets, gives the same frames as before (`viewer-cube`).
- **`CLAUDE.md`:** the viewer row and the script row.

## Notes

- **Concrete work on settled shapes:** Sonnet 5.5. It needs the scenario's run folder and script from T-324, so it
  runs after it.
- Add `scenario-sockets` to `**Verify:**` once T-324 has made it a suite.
- **This is the interim, not the engine's answer.** When the engine keeps empty nodes and reads extras, the viewer
  moves to the split load. Don't build more of a socket reader than the viewer needs.
- **Frames:** two viewer frames, opened and judged by the frame-review agent with T-324's frames, or by a short second
  agent of its own.
