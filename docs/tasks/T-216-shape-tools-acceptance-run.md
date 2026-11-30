---
description: >-
  Fresh agents build a wheel and a barrel from primitives with carve's descriptions alone, and recover from a planted unpaired vertex
---
# T-216 — Shape tools acceptance run

**Status:** Done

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

### As built

Review fix (RV-112): the `get_mesh` help entry and description's `More:` line name the uvs axes and the no-mesh error that `Reference` holds.

*Run on Opus (claude-opus-5-5) throughout: preparation and round 1 by one agent, the description fixes by a second, round 2
and this report by a third. Both rounds' agents ran on claude-opus-5-5 as well.*

**Built:**
- The plant `tests/Carve.Core.Tests/Fixtures/barrel-start.carve`: `primitive cylinder` radius 0.36, height 1, 16 sides,
  4 bands, mesh `Barrel`, with ring-3 vertex 53 moved +0.004 in y. `ShapesPlantTests` (core-unit) holds the file equal to
  what it builds (`CARVE_WRITE_SHAPES_PLANT=1` rewrites it), shows a symmetric scale of rings 1 and 3 refused naming
  `vertices[21]` and `vertices[53]` only, and the same scale succeeding once 53 is put back.
- The brief `scripts/shapes-round/prompt.txt`, worked against T-215's samples: barrel ring 2 at 1.17 and the quarter
  rings at 1.06 by one symmetric scale (bounds ±0.4212 x/z, ±0.5 y); wheel radius 0.35, tyre width 0.12 (x ±0.06), hub
  boss rim 0.22 in across the flats (T-215's inset) and 0.04 proud (x ±0.1). It names `planted/barrel-start.carve` and
  does not describe the fault. It asks for a final `get_mesh` with `include` and `save` of `barrel.carve` and `wheel.carve`.
- `scripts/prepare-shapes-round.ps1`: makes the round folder (absolute), copies in the plant and the prompt, publishes
  carve from this worktree into `%TEMP%\carve-m10-t216`, and writes `.mcp.json` and `run-session.cmd` (`--model
  claude-opus-5-5 --tools "" --allowedTools "mcp__carve__*" --mcp-config .mcp.json --strict-mcp-config`, stream-json
  into `transcript.jsonl`).
- `tests/Carve.ShapesAcceptance.Tests` (`CARVE_SHAPES_RUN`, skipped when unset; a `dotnet-closure` input of
  `server-unit`; in `Carve.slnx`; CLAUDE.md layout rows). **The recovery rule**, stated in the class: after a symmetric
  `move`/`rotate`/`scale` is refused for a vertex with no mirror partner, a `move` or `primitive` succeeds and then a
  symmetric `scale` succeeds. The saved barrel paired within 1e-5 proves the vertex went back. The checks: barrel 80 v /
  66 f; wheel 80 v / 66 f or 112 v / 98 f (the person's decision); bounds within 1e-4; closed; the real `check` ok with no
  warnings; wheel paired in x and barrel in y within 1e-5. Figures go to `acceptance/numbers.tsv`.

**The person's decisions (2026-11-29), on round 1:**
1. The wheel's count check accepts 80 v / 66 f (T-215's single sloped extrude) or 112 v / 98 f (a flat ring plus upright
   walls, two extrudes). Bounds, symmetry, closure and `check` stay strict, and the barrel stays 80/66.
2. `open` not warning about the plant's non-planar faces 36 and 37 is bug **B-17**, off-milestone, not fixed here.

**Round 1** (`D:\Repos\carve\branches\task\T-216-rounds\round-1\`, outside the git tree; 23 tool calls, 24 turns,
101 s, $1.27; init: model `claude-opus-5-5`, carve's tools only, carve connected):
- **Refused:** one, the planted one, `scale` rings 48-63 by [1.06,1,1.06] with `symmetric: "y"`: "vertices[53]: vertex 53
  has no mirror partner across the y = 0 plane". The agent recovered with `get_mesh`, then `move [53] by [0,-0.004,0]`,
  and the same symmetric scale succeeded (32 moved).
- **Measured:** barrel 80/66, bounds ±0.4212 / ±0.5, closed, check silent, worst pairing 0. Wheel 112/98, bounds
  (±0.099999994, ±0.35, ±0.35), closed, check silent, worst pairing 0. 4 of 5 passed before decision 1 and 5 of 5 after.
- **Gaps the agent named:** (1) with `symmetric` and a `pivot`, it was not said what pivot the follower is scaled about;
  (2) with both `inset` and `distance`, `extrude` did not say whether the wall slopes or comes as a flat ring plus upright
  walls (the cause of 112/98); (3) float32 positions were described only for `get_parts`; (4) `open` gave no warning for
  the plant (B-17).
- **Fixes (confirmed in `MeshEdits`' symmetric path and `TryRing` first):** `rotate`/`scale` say that with symmetric the
  pivot is the + side's and a − side vertex turns about its mirror image. `scale` gains the worked example
  `{"faces":[3],"by":[1,2,1],"pivot":[0,0.25,0],"symmetric":"y"}`, run as written in `SymmetricEditTests`. `extrude`
  says that with both, the walls slope straight to the smaller cap (a frustum), and that a flat border needs two
  extrudes. `get_mesh` says positions and bounds are single precision, so compare within 1e-5. To stay within 3,686
  characters, the uvs-axes sentence and the no-mesh error sentence moved to its `Reference`.

**Round 2** (`D:\Repos\carve\branches\task\T-216-rounds\round-2\`, outside the git tree, re-published with the fixed
descriptions; 26 tool calls, 27 turns, 95 s, $1.28; init: model `claude-opus-5-5`, carve's tools only, carve connected;
empty stderr):
- **Refused:** one, the planted one (call 6 of 26), the same symmetric scale with the same message. The agent read the
  faces around vertex 53 (`get_mesh`), ran `move [53] by [0,-0.004,0]`, checked that every vertex sat on a ring height
  (`select`), and the symmetric scale then succeeded (32 moved). This passes the recovery rule. No call outside carve was
  attempted.
- **Measured:** barrel 80/66, bounds (-0.4212,-0.5,-0.4212) to (0.4212,0.5,0.4212), closed, check silent, worst pairing in
  y 0. Wheel 112/98, bounds (-0.099999994,-0.35,-0.35) to (0.099999994,0.35,0.35), closed, check silent, worst pairing in
  x 0. **5 of 5 checks pass.**
- **Round 1's three gaps:** none came back. (1) The agent used the symmetric scale with a + side pivot and raised no
  question about the follower. (2) It again made the boss with two extrudes, now by choice: it described a flat inset
  then a raise, which decision 1 accepts. It did not name `extrude` as unclear. (3) It read 0.099999994 as the single
  precision `get_mesh` describes, not as an error.
- **New gaps it named, each checked against the code:**
  - `check`'s size note reads "0.19999999" with no single-precision caveat. This is plain wording of built behaviour.
    **Fixed:** the `check` description's Notes sentence now says the size is in single precision, as `get_mesh`'s bounds
    are, so 0.2 may read 0.19999999. It has no worked example. `SymmetricEditTests`' budget fact now also holds
    `extrude`, `get_mesh` and `check` within 3,686.
  - `open` and `check` said nothing about the misplaced vertex until the first edit raised the non-planar warning. This
    is B-17, already filed.
  - `primitive` builds only along +Y and has no axis argument. Its description already says "Axis +Y", and the agent
    rotated -90° about z correctly. An axis argument would be a feature, so it goes to the person and is not fixed here.
  - `select` cannot filter by distance from an axis, so the agent read every vertex back to check the radii. The `where`
    grammar has no radial property. This is a feature, so it goes to the person and is not fixed here.
- **Unchanged from round 1:** the agent named the fault as planted, from the folder name. Neither round rendered anything.

**Product faults:** none found by round 2. Round 1's `open` warning is B-17.

**README:** no change. The descriptions are served by the tools, and the README does not repeat them.
- 2026-11-29 (RV-112): the recovery check now needs the refusal to be an error naming `vertices[53]`, and the repair to be a `move` listing 53, a `primitive` or a `define_mesh`; both round folders (`round-1`, `round-2`) still pass all five checks.
