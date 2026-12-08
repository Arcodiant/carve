---
description: >-
  Fresh agents build a room from a brief with part functions, recover from a refused mirror, then change one function and see every instance follow
---
# T-296 — Part functions acceptance run

**Status:** In Progress

**Pri:** P1

**Milestone:** M-36

**Batch:** — (standalone)

**Depends on:** T-291, T-292, T-293

**Verify:** server-unit

## Goal

Fresh agents, given only the tool descriptions and `help`, write a room as a script of part functions, place parts
many times, and export it in scene mode. They recover from a mirrored placement that is refused. Then they change one
function and see every instance change.

## Scope

- **`scripts/prepare-parts-round.ps1`** and `scripts/parts-round/`, as `prepare-script-round.ps1`:
  - two briefs, run as brief 1, then brief 2 resumed in one session;
  - `--model` pinned;
  - `--strict-mcp-config`;
  - `--tools "Read,Write,Edit"`, kept inside the round folder.
  - `--resume` starts an empty server (M-35), so brief 2 reopens the saved file or reruns the script.
- **Brief 1**: a small room of given size with a row of N beams, a door, and a pair of shutters, left and right,
  mirror images of each other. Save it as `room.carve` and export it in scene mode.
- **The plant, ruled by the person**: the obvious way to make the right shutter is a placement with a negative scale,
  which is refused. Recovery is a `side` argument or a `mirror` inside the body. It is recorded, not failed, as M-35
  recorded its plant.
- **Brief 2**: make every beam 50 mm deeper by changing the function once, rerun, save `room-2.carve` and export
  again.
- **`tests/Carve.PartsFunctionsAcceptance.Tests`** (`unit`, `CARVE_PARTS_FUNCTIONS_RUN`, skipped when it is unset, a
  `dotnet-closure` input of `server-unit`):
  - the beams are instances of one owner;
  - the shutters are mirror images in world space, with no negative scale;
  - the script run from `clear` gives each file by content;
  - between the two files, every beam's depth changed by 50 mm and nothing else;
  - the scene `.glb` read split has every part as a node;
  - every file-tool path is inside the round's folder.
- **`scripts/run-parts-functions-negatives.ps1`**: a reference round and several breaks (a beam not instanced, the
  shutters by negative scale, brief 2 by editing each beam's placement, a beam missed), each caught.
- **Two rounds**, Opus 5.5 then Sonnet 5.5, as M-35 ran its rounds.

## Notes

- Ruled by the person (2026-12-02): the mirrored-shutters plant, and brief 2 changing one function.
- The help texts and worked examples must not name shutters or the round's numbers (M-35's lesson). Check the
  `help scripts` topic before the round.
- Work the briefs' numbers for clashes before round 1. Fix the checks' sets with a passing reference and failing
  negatives before any round (M-29).
- A description gap is fixed in this task. A product problem is filed as a bug and put to the person.

### As built

Built by Claude Sonnet 5.5 (claude-sonnet-5-5), one agent. Round 1 ran on claude-opus-5-5, round 2 on claude-sonnet-5-5, each pinned
in `run-session.cmd` with `--model`; the init events in `transcript.jsonl` say so and a check reads them back.

- **Kit.** `scripts/prepare-parts-round.ps1` and `scripts/parts-round/` (`prompt.txt`, `prompt-2.txt`, `reference-room.carvescript`):
  brief 1 then brief 2 resumed, `--strict-mcp-config`, `--tools "Read,Write,Edit"`, no start file (the room is built from an empty
  model; `--resume` restarts the server empty, so brief 2 says to open `room.carve` and run the script again).
- **The briefs.** Floor slab 6 x 0.1 x 4; beams `beam_0..4` 0.2 x 0.25, tops at y = 3.0, at x = 0.5 + 1.25 i; a door slab; shutters
  `shutter_left` (panel x 1.0..1.6 with a latch on its inner edge) and `shutter_right`, its mirror image across x = 3.0. Brief 2: every
  beam 50 mm deeper, tops stay, one Edit of the function that makes the beams, then open, rerun, `room-2.carve`, `room-2.glb`. The
  numbers were worked against the reference round and clash with nothing.
- **Checks** (`tests/Carve.PartsFunctionsAcceptance.Tests`, `unit`, `CARVE_PARTS_FUNCTIONS_RUN`, a `dotnet-closure` input of `server-unit`,
  and its own suite `parts-functions-unit` so the guard fact runs in verify): parts and 1 mm bounds, beams one owner, shutters mirrored
  in world space with no negative scale, each file by content from `clear` (the first file's script is the end script with the Edits after
  the first save undone, then checked forward), brief 2's change inside one part function with no `place(` line touched, depth +50 mm
  with tops in place and nothing else changed, the scene `.glb` has every part as a node and the beams on one mesh, file-tool paths, the
  pinned model and carve as the one server; the plant goes to `acceptance/plant.txt`, not failed. Guard fact: no description or help text
  names shutter, latch or beam (`door` is not in it: the wall and knife texts use it for an opening kind).
- **Negatives** (`scripts/run-parts-functions-negatives.ps1`): the reference passes (also with / separators and with a late Read of the
  script), and ten breaks are each caught by exactly the checks they name (13 of 13 rows as expected). A negative scale in the file is
  refused by the reader, so every check that loads the file fails. A first version of the script check counted a Read of the script
  after the save as a change; round 1 found it, it was fixed (a Read is not a change) and a passing copy added. No check was loosened.
- **Round 1 (Opus 5.5), `artifacts/parts-round-1`**: 12 of 12. The agent read `help scripts` once, wrote the script (part functions
  `slab`, `beam`, `shutter(side)`), ran, checked `get_parts`, saved, exported in scene mode and rendered once. Brief 2: one Edit of the
  `beam` function body (depth + 0.05, centre moved so the top stays), open, rerun, save, export. Plant: not met.
- **Round 2 (Sonnet 5.5), `artifacts/parts-round-2`**: 12 of 12, the same path (one `help scripts`, `shutter(inner)` with +1 and -1, one
  Edit of `beam`). Plant: not met.
- **The plant was never met in either round.** `help scripts` already lists the negative-scale refusal and its two fixes in its refusal
  sentence, and both agents read it before writing. That is the description doing its job, recorded not failed; the refusal text itself
  was exercised only by the reference round. No description gap, no bug filed, nothing to put to the person.
- **Choices the spec did not settle.** One script edited in place (brief 2 reruns the same file, so the first file is checked against
  the script reconstructed from the transcript's Edits); brief 2 says "Edit, do not rewrite" so the one-function check can read the diff.
  `clear()` as the script's first statement is allowed. No third round.
- **Round folders.** `G:\My Drive` was not mounted, so the rounds are under the worktree's ignored `artifacts/`, not under `...\T-296\round-N`.
- **Not checked.** No frames and no render opened (nothing visual is judged; no capture review). The engine's split load of the scene
  `.glb` is read by the unit check as the JSON node list, not through the game.
- **Docs.** `CLAUDE.md` rows for the tests and the two scripts; no tool description or help text changed.
