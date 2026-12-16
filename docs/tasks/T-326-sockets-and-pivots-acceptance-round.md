---
description: >-
  A fresh agent builds, marks and exports a turret from a brief, checked by numbers on the saved file and the .glb's JSON, with negatives that fail
---
# T-326 — Sockets and pivots acceptance round

**Status:** Open

**Pri:** P2

**Milestone:** M-13

**Batch:** — (standalone)

**Depends on:** T-321, T-322, T-323

**Verify:** server-unit

## Goal

A fresh agent, reading only carve's descriptions and `help`, marks a model's attachment points and turning axes, with
limits, and exports them correctly.

## Scope

- **`scripts/prepare-sockets-round.ps1`** makes a round folder at an absolute path outside `artifacts/`, after
  `prepare-generators-round.ps1`. It writes:
  - `prompt.txt` from `scripts/sockets-round/`;
  - `.mcp.json` for carve, published from this worktree;
  - `run-session.cmd`: `--model` pinned to `claude-sonnet-5-5`, `--strict-mcp-config`, carve only, and `--tools ""`.
- **The brief:** a small turret. A base box, a turret on it that yaws freely about +y, a barrel on the turret that
  elevates about its local z from -5 to 60 degrees, and a muzzle socket at the barrel's tip facing along it, with
  dimensions in metres. Save it as `turret.carve` and export it as `game/Content/models/turret.glb`.
- **The plant** is decided at the start of the task and put to the person before round 1. It must be something only a
  run reveals, not something the brief or a refusal gives away (M-36's lesson). The recommendation is that the brief
  names the barrel's pivot but not that the barrel must be `moves`. The refusal then states the rule without naming
  `moves` as the fix (as T-321 words it), and the recovery is recorded, not failed.
- **Checks by numbers, in a new `tests/Carve.SocketsAcceptance.Tests`** (reading `CARVE_SOCKETS_RUN_ROUND`, skipped
  when unset; suite `sockets-acceptance-unit`, `unit`, also a `dotnet-closure` input of `server-unit`):
  - the parts and their world bounds within 1 mm of the brief;
  - the turret's pivot axis is +y, free;
  - the barrel's axis is z, with limits -5 and 60;
  - the muzzle socket is on the barrel, at the tip within 1 mm, its +x (or the brief's stated axis) along the barrel;
  - the `.glb`'s JSON holds the socket node under the barrel's node, and both pivots' extras, each by value;
  - every file-tool path is under the session's folder;
  - the plant's recovery goes to `acceptance/plant.txt`.
- **`ReferenceRound`** builds a reference round by scripted calls. It must pass.
- **`scripts/run-sockets-negatives.ps1`** breaks the reference at least five ways: the socket on the turret, the
  limits swapped, the axis in model space, no `moves` on the barrel, and the socket missing from the `.glb`. Each must
  fail exactly the checks it names.
- **A guard fact that always runs:** no tool description or `help` text names turret, muzzle, barrel-as-gun, gun or
  cannon (whole words, case-insensitive; build the regex with real word boundaries, not the backspace bytes M-43's
  guard held).
  - The existing `barrel` sample's texts use "barrel". If the guard cannot tell the two apart, put the word list to
    the person rather than weaken the guard.
- **Rounds:** one round. A failure traced to a description gap is fixed in carve's texts, and the round is run again.
  Both rounds are kept.
- **`CLAUDE.md`:** layout rows for the test project and the scripts.

## Notes

- **The run itself fills an agent's context.** Plan two agents (Sonnet 5.5): the checks, the reference, the negatives
  and the guard first, then the round and its report.
- **Depends on the final descriptions of T-321, T-322 and T-323**, so it runs after them, beside T-324.
- **Decided at planning** (the person, 2026-12-15): one round, on Sonnet 5.5, carve only, checked by numbers.
- Add `sockets-acceptance-unit` to `**Verify:**` in the commit that adds it to `tests.json`.
- **Evidence:** the round folder and its `transcript.jsonl` are kept outside the worktree, at the path given. Name
  it in `### As built`.
