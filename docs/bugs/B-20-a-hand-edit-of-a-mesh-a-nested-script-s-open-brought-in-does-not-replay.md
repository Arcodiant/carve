---
description: >-
  Only the frame whose statement restarted the batch becomes whole-model, so the replay's outer frame may not change a hand-made mesh a nested open brought in
---
# B-20 — A hand edit of a mesh a nested script's open brought in does not replay

**Status:** Open

**Severity:** Minor

**Milestone:** — (off-milestone)

Found by RV-116 F4 (round 2 of M-35's review); filed off-milestone by the person's ruling, 2026-11-30.

## Symptom

An exported script does not replay to the same model when the session began with a `run_script` whose script opens a whole model and then edited an opened hand-made mesh by hand (D-8 *An exported script replays to the same model*). The failing case:

1. Save `start.carve` holding a hand-made `landing`, then `clear`.
2. `run_script` `{"path":"w.carvescript"}`, where `w.carvescript` is `open(path: "start.carve")` alone.
3. A direct `move` `{"mesh":"landing","faces":[0],"by":[0,0.1,0]}`.
4. `save_script` writes `run_script(path: "w.carvescript")`, `move(mesh: "landing", ...)`, `detach(meshes: ["landing"])`.
5. After `clear`, `run_script` of that file is refused: `line 2: move: 'landing' was made by hand, not by this script`.

The untouched case (no step 3) replays, since `SaveScriptTool`'s `HandMade` leaves `landing` out when it matches the run's final model. RV-114 server F1's answer covers only an open made at session level.

## Cause

`src/Carve.Server/RunScriptTool.cs`, `Host.Call`: when a statement restarts the batch (a clear or whole-model open), only the frame whose statement it was becomes `WholeModel`. In the replay the open is `w.carvescript`'s, so the outer replay frame is not whole-model, and `Own` refuses its `move` of the hand-made `landing`.

## Fix

One option (RV-116's): when a nested statement restarts the batch, treat its callers' frames as whole-model too, since the restart replaced the model for the whole run.

## Verified by

A `RerunToolTests` case running the steps above that saves the model before `save_script` and after the replay and compares the two files byte for byte.
