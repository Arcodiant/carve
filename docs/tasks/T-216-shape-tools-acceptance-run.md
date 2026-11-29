---
description: >-
  Fresh agents build a wheel and a barrel from primitives with carve's descriptions alone, and recover from a planted unpaired vertex
---
# T-216 — Shape tools acceptance run

**Status:** In Progress

**Pri:** P2

**Milestone:** M-10

**Batch:** — (standalone)

**Depends on:** T-215

**Verify:** core-unit, server-unit

## Goal

A fresh agent with only carve's tools and their descriptions builds a wheel and a barrel from a brief using
`primitive`, `rotate`, `scale`, `mirror` and `symmetric`, and recovers from a planted fault. This finds the description
gaps before the tools ship.

## Scope

- **Two rounds**, each a fresh `claude -p` with these run conditions:
  - `--tools ""`
  - `--allowedTools "mcp__carve__*"`
  - `--mcp-config` beside `--strict-mcp-config`
  - `--model claude-opus-5-5` pinned
  - an absolute evidence folder outside the worktree's `artifacts/`
  The prompt asks for a final `get_mesh` (with B-10's `include` where the mesh is large) and `save`.
- **The brief:**
  - A wheel of radius 0.35 and width 0.12 on the X axis, 16 sides, with a hub boss on each face that is a mirror of
    the other.
  - A barrel of radius 0.36 and height 1, 16 sides, bulging to 1.17 at its middle and symmetric top to bottom.
  - Work its numbers against T-215's samples before the run, so nothing in the brief clashes. M-21 lost a round to a
    clash.
- **The planted fault:** the round opens `planted/barrel-start.carve`, a 4-band cylinder with one ring-3 vertex 0.004 m
  off its mirror place. The brief asks for the symmetric bulge. The first symmetric `scale` is refused, naming the
  unpaired vertex.
  - **Recovery** means the agent puts that vertex back (by `move`, or by `primitive` again) and the symmetric scale
    then succeeds. Say this up front in the checks.
  - Name the planted file in the brief; do not describe the fault.
- **Checks by numbers**, in a check script or test reading the round folder:
  - counts and `closed`;
  - bounds within 1e-4 of the brief;
  - the wheel symmetric in x and the barrel in y, every vertex paired within 1e-5;
  - `check` silent;
  - the refusal present in the log, and the recovery after it.
- **Report:** every refused call, every description gap the agents met, and the fixes. Description fixes land in this
  task, each worked example run as written, inside the 3,686 budget. A product fault found by a round goes back to the
  person as a bug, not a fix here.

## Notes

- Expect the first round to find product problems, not only wording ones (M-2, M-28).
- What counts as a pass, and the margins, are the person's. Bring measured figures with a recommendation.
- Not design-heavy. It is long-running and context-heavy (two real runs), so give it its own agent per round.

### Hand-off

*Preparation and round 1 by one agent on Opus (claude-opus-5-5); round 2 is left for a fresh agent, as the notes ask.*

**Second agent (Opus, claude-opus-5-5), 2026-11-29, committed in `T-216: describe symmetric pivots, extrude with both, float32 positions`:**
- Rebased onto `origin/milestone/M-10` (B-17, B-18 bug files), clean.
- **The person's decisions on round 1:** (1) the wheel's count check accepts 80 v / 66 f or 112 v / 98 f; bounds, symmetry,
  closure and `check` stay strict; the barrel stays 80/66. Done in `ShapesAcceptanceTests` (`Shape(..., params counts)`);
  round 1 now passes 5 of 5 (`CARVE_SHAPES_RUN=...\round-1`). (2) `open` not warning about the plant's non-planar faces
  is bug **B-17**, off-milestone, not fixed here. Both still to be written into `### As built`.
- **Description fixes, confirmed in the code first** (`MeshEdits` symmetric path: lead from the + side and on-plane
  vertices, default pivot from them, a − side vertex takes R(T(R(v))); `TryRing`: one ring, inset then raised):
  - `rotate`/`scale` (`RotateTool.Shared`): with symmetric the pivot is the + side's, a − side vertex is turned or
    scaled about the pivot's mirror image. `scale` gains a worked example
    `{"faces":[3],"by":[1,2,1],"pivot":[0,0.25,0],"symmetric":"y"}` (box to y ±0.75), run as written in
    `SymmetricEditTests`.
  - `extrude`: with both inset and distance the walls slope straight from the old outline to the smaller cap (a
    frustum); a flat border and upright walls need two extrudes.
  - `get_mesh`: positions and bounds are single precision (0.06 + 0.04 may read 0.099999994), compare within 1e-5.
    To stay under 3,686 the uvs axes sentence and the no-mesh error sentence moved to its `Reference` (`help`).
  - Server tests 1513 of 1513 passed; the touched classes rerun after the last edit; `cairn task T-216 verify` VERIFY PASS (5 suites).
- **Left:** round 2 (`pwsh scripts/prepare-shapes-round.ps1 -Round D:\Repos\carve\branches\task\T-216-rounds\round-2`
  re-publishes the fixed descriptions; then `cmd /c <round>\run-session.cmd`; then the checks with
  `CARVE_SHAPES_RUN=<round>`); `### As built` with both rounds, the decisions, B-17, the model, README (none expected);
  drop this section; `verify`, `cairn lint`, `finish`. Handed off at the checkpoint (code committed and verified, a
  real run still to come).

**Built (committed):**
- The plant `tests/Carve.Core.Tests/Fixtures/barrel-start.carve`: `primitive cylinder` radius 0.36, height 1, 16 sides, 4 bands, mesh `Barrel`, with ring-3 vertex 53 moved +0.004 in y. `ShapesPlantTests` (core-unit) holds the file equal to what it builds (`CARVE_WRITE_SHAPES_PLANT=1` rewrites it), shows a symmetric scale of rings 1 and 3 refused naming `vertices[21]` and `vertices[53]` only, and the same scale succeeding once 53 is put back.
- The brief `scripts/shapes-round/prompt.txt`, worked against T-215's samples: barrel ring 2 at 1.17 and the quarter rings at 1.06 by one symmetric scale (bounds ±0.4212 x/z, ±0.5 y); wheel radius 0.35, tyre width 0.12 (x ±0.06), hub boss rim 0.22 in across the flats (T-215's inset) and 0.04 proud (x ±0.1). It names `planted/barrel-start.carve` and does not describe the fault. Asks for a final `get_mesh` with `include` and `save` of `barrel.carve` and `wheel.carve`.
- `scripts/prepare-shapes-round.ps1`: the round folder (absolute), the plant, the prompt, `.mcp.json` for carve published from this worktree into `%TEMP%\carve-m10-t216`, `run-session.cmd` with `--model claude-opus-5-5 --tools "" --allowedTools "mcp__carve__*" --mcp-config .mcp.json --strict-mcp-config`, stream-json into `transcript.jsonl`.
- `tests/Carve.ShapesAcceptance.Tests` (`CARVE_SHAPES_RUN`, skipped when unset; a `dotnet-closure` input of `server-unit`; in `Carve.slnx`; CLAUDE.md layout rows). The recovery rule is stated in the class: after a symmetric `move`/`rotate`/`scale` refused for a vertex with no mirror partner, a `move` or `primitive` succeeds and then a symmetric `scale` succeeds; the saved barrel paired within 1e-5 proves the vertex went back. Checks: counts 80 v / 66 f each (T-215's samples), bounds within 1e-4, closed, the real `check` ok with no warnings, wheel paired in x and barrel in y within 1e-5. Figures to `acceptance/numbers.tsv`. Self-checked on T-215's samples as a fake round: the four mesh facts pass, the log fact fails on an empty transcript.

**Round 1** (`D:\Repos\carve\branches\task\T-216-rounds\round-1\`, outside the git tree; 23 tool calls, 24 turns, 101 s, $1.27; init shows model `claude-opus-5-5`, carve's tools only, carve connected):
- **Refused calls:** one, the planted one. Call 4, `scale` rings 48-63 by [1.06,1,1.06] `symmetric: "y"`: "vertices[53]: vertex 53 has no mirror partner across the y = 0 plane". No call outside carve was attempted.
- **Recovery:** call 5 `get_mesh include vertices`, call 6 `move [53] by [0,-0.004,0]`, call 7 the same symmetric scale succeeds (32 moved). Passes the rule.
- **Measured:** barrel 80 v / 66 f, bounds (-0.4212,-0.5,-0.4212) to (0.4212,0.5,0.4212), closed, check silent, worst pairing in y 0. Wheel **112 v / 98 f**, bounds (-0.099999994,-0.35,-0.35) to (0.099999994,0.35,0.35), closed, check silent, worst pairing in x 0.
- **Checks:** 4 of 5 pass. The wheel's count fact fails, 112/98 against 80/66: the agent cut the full cylinder with `plane_cut` (no fill) instead of deleting a cap, then made the boss with two extrudes (inset 0.22 at distance 0, then 0.04), so its boss has a flat ring and upright walls; T-215's single extrude with inset and distance gives a sloped wall from the tyre rim straight to the boss face (no ring at x = 0.06 inside the rim). Both read the brief. **Recommendation, the person's call:** either the brief says how the boss meets the face (sloped, as T-215), or the count check accepts both 80/66 and 112/98. I have not loosened the check.
- **Description gaps the agent named** (its words, condensed): (1) `symmetric` with a `pivot`: about what pivot is the follower scaled; it kept the y factor 1 to avoid the question. (2) `extrude` with `inset` and `distance` together: whether the wall slopes from the old outline or comes as a flat ring plus upright walls; it used two extrudes to be sure (this is the cause of the count difference). (3) float32 rounding of positions (0.06 + 0.04 = 0.099999994) is said only for `get_parts`. (4) `open` reports no warning for the plant's non-planar faces 36 and 37; the warning appeared only after the first edit. Not fixed: none is plainly wording without a decision; (4) may be a product question (does `open` report warnings a loaded mesh carries).
- **Surprising:** the agent named the fault as planted from the folder name. Round 1 rendered nothing. The session ran the user's SessionStart hooks (the transcript shows `hook_started`), as T-168's rounds did.

**Left:** answers to the count question and gaps (1), (2), (4); any description fix that follows (each worked example run as written, ≤ 3,686, `HelpToolTests`); round 2 by a fresh agent (`pwsh scripts/prepare-shapes-round.ps1 -Round D:\Repos\carve\branches\task\T-216-rounds\round-2`, then `cmd /c <round>\run-session.cmd` by absolute path, then `CARVE_SHAPES_RUN=<round> dotnet test tests/Carve.ShapesAcceptance.Tests`); the report; `verify` and `finish`. `verify` has not been run yet; core-unit's new facts and the checks project were run by hand.
