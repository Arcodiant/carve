---
description: >-
  Fresh agents texture the stone corner from the tool descriptions alone, with courses unbroken round the corner and into the reveals and the wood along its length
---
# T-366 — Real sizes acceptance round

**Status:** Open

**Pri:** P1

**Milestone:** M-37

**Batch:** — (standalone)

**Depends on:** T-363, T-364, T-365

**Verify:** server-unit

## Goal

A fresh agent, given the untextured stone corner and two patina graphs, textures it from the tool descriptions alone:
stone courses unbroken round the outside corner and into the window's reveals, wood running along the beam and down the
door, each material's size stated once on the material and never worked into a call.

## Scope

- **Round folder.** `scripts/prepare-real-sizes-round.ps1` makes it at an absolute path outside the worktree's
  `artifacts/`: `start.carve` (the stone corner's geometry, parts and meshes as T-362's sample, no materials and no UVs;
  committed under `scripts/real-sizes-round/` and held equal to what the sample's script makes minus those by a test),
  `graphs/old-wall.texgraph` (and its nested graphs) and `graphs/planks.texgraph` with their `repeat` **removed**, so the
  agent must state the size; `prompt.txt`; `.mcp.json` for carve and patina published from this worktree;
  `run-session.cmd`: `--model claude-opus-5-5` pinned, `--strict-mcp-config`, `--tools ""` (no file tools),
  `--allowedTools` both servers' tools, the prompt on stdin, `stream-json` to `transcript.jsonl`.
- **Brief** (`prompt.txt`): open `start.carve`; make a stone material from `graphs/old-wall.texgraph` exported through
  patina, one repeat 1.2 m, and a wood material from `graphs/planks.texgraph`, one repeat 0.8 m; texture the walls in stone
  with the courses running unbroken round the outside corner and into the window opening, the door leaf and the beam in
  wood with the boards along their length; `check`; save as `corner.carve`; finish with `get_mesh`. Work its numbers
  for clashes before round 1 (M-5's "4 m tall" cost a round).
- **Checks** (`tests/Carve.RealSizesAcceptance.Tests`, `CARVE_REAL_SIZES_RUN`, skipped when unset; suite
  `real-sizes-unit`, also a `dotnet-closure` input of `server-unit`; add it to this file's **Verify:** line once it is in
  `tests.json`), numbers to `acceptance/numbers.tsv`:
  1. `corner.carve` is version 15; geometry equal to `start.carve`'s by content.
  2. Courses: on every vertical wall face, v at each vertex equals −y / 1.2 + c, with **one** c for every wall face
     (any anchor height), within 1e-4.
  3. Density: on every wall face u and v per metre are 1/1.2, on the beam and door leaf 1/0.8, within 1 %.
  4. Grain: the beam's four long faces have v̂ along ±x, the door leaf's broad faces along ±y (|cos| ≥ 0.99).
  5. Materials: a material on the walls with repeat 1.2 and one on the wood with 0.8, stated on the material.
  6. No `project_uvs` call that mapped a wall, beam or door face used `into` or a method other than `world` in its last
     mapping of that face (from `transcript.jsonl`).
  7. `check` reports no UV-overlap warning on the saved file (the real tool in a linked `ToolHarness`).
  8. The init event names the pinned model and only carve and patina; every path written is under the round folder.
- **Reference and negatives.** `ReferenceRound` makes a passing round by scripted calls; `scripts/run-real-sizes-negatives.ps1`
  breaks it five ways (wall B's v shifted by 0.07; the stone repeat worked into `into` on a planar call; the beam's grain
  across; the stone repeat 2.4; the materials' repeat left unset with UVs scaled by hand) and each must fail exactly its
  check. Run before round 1.
- **Guard.** One always-run fact: no tool description or `help` text of either server names a piece of the round as a
  whole word, case-insensitive: `reveal`, `beam`, `old-wall` (checked at planning on M-30's branch: none is in carve's
  or patina's source text; `corner`, `stone` (a node id in define_graph's example) and the repeats' numbers are, so they
  are not guarded; check again on `main` when this starts). Show the guard failing on a planted
  description before trusting it (M-43's guard could never fail).
- **Frames for review.** A `CornerStep.cs` in `scenarios/Carve.Scenario.Acceptance` (as `FenceStep.cs`) draws `corner.carve`
  from T-365's frames 1, 3 and 4 into the round folder, for the person to look at; no comparison.
- **Rounds.** Run one round, more only if the person asks. A failure that is the product's (a description that misleads,
  a result that hides what an agent needs) is a fix in this task or a bug filed and put to the person, not a looser check.
- **Docs.** CLAUDE.md's Layout rows for the test project and the two scripts.

## Notes

- Decided at planning (the person, 2026-12-18): start file, `claude-opus-5-5` pinned, carve and patina, no file tools,
  no plant.
- Before round 1, call the tools the way a fresh agent will on the pinned model (M-29's B-10: a result too big to read),
  in particular `project_uvs world`'s result on the corner and `get_mesh` at the end.
- Running a round fills an agent's context fast: plan the checks and negatives as one agent and the round and its review
  as another.
- Stop and ask: a check's number needs moving; the brief needs a number not settled here; a round fails for a reason
  the checks cannot tell from the product.
