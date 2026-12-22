---
description: >-
  A fresh agent gives three separately unwrapped meshes one shared UV tile at even density with pack_uvs, keeping a named share and finding a planted accidental overlap
---
# T-355 — UV packing acceptance run

**Status:** Done

**Pri:** P2

**Milestone:** M-44

**Batch:** — (standalone)

**Depends on:** T-351, T-352

**Verify:** server-unit, pack-unit

## Goal

A fresh agent, given only the tool descriptions and a brief, packs three separately unwrapped meshes into one shared
tile at even density. It keeps two named faces stacked, and it finds and fixes an accidental overlap that only the
pack's report or the uvs look reveals.

## Scope

- **The round's model**, prepared by `scripts/prepare-pack-round.ps1` into the round folder as a `.carve` file:
  - three meshes, unlike T-353's: a crate panel (not a lid, see Notes), a hinge strap and a latch, with sizes chosen so their unwrapped
    densities differ at least threefold;
  - each unwrapped alone;
  - two faces of the panel meant to share (its two identical end faces, laid on each other in the start file), which the brief names by face id.
- **The plant**: on the strap, two faces laid by `project_uvs` over each other by mistake. The brief does not mention
  it, and no description or help text names it. The agent must find it from `pack_uvs`'s `input_overlaps` or the uvs
  look, and decide that it is accidental. It is then packed apart, which needs no action, but the agent must say so.
  Alternatively it re-lays the strap first. Either passes if reported.
- **Run conditions**:
  - `claude -p` pinned `--model` Sonnet 5.5;
  - `--allowedTools "mcp__carve__*"` and `--tools ""`;
  - carve from this branch's Release publish.
  - The brief asks for: one tile at 1024, even density, the named share kept, the result saved and exported, and a
    short report of what the pack found.
- **Checks** (`tests/Carve.PackAcceptance.Tests`, run on the round folder): the saved file's three meshes in one tile
  with no overlap but the share; density equal within one texel at 1024; the share stacked; the export's `TEXCOORD_0`
  equal to the saved UVs; the report naming the planted overlap.
- **A reference round and negatives**: a scripted reference passes every check, and four negatives fail exactly the
  checks they name (share dropped, `keep` used, unwrapped instead of packed, overlap unreported), by
  `scripts/run-pack-negatives.ps1`.
- **A guard fact** in `server-unit`: no served description or help text names "panel", "strap", "latch" or "hinge".
  Use word boundaries that can fail; M-43's guard held backspace bytes and never could. Show it failing once.
- **Evidence** is written at an absolute path given at dispatch (the shared artifacts drive), not only under the
  ignored `artifacts/`.

## Notes

- The round's piece is a **panel**, not a lid: `define_mesh`'s worked example and `project_uvs`'s description already say "lid", so a guard on it could not pass. Chosen by Waystone's filter (not the person's answer; to confirm or overturn) over rewording those two texts.
- Decided at M-44's planning (2026-12-18), by the person: an acceptance round, a fresh Sonnet 5.5 agent, with a plant.
- The plant's fix is not printed in any refusal or help (M-36's lesson: a plant whose fix is printed is not met).
- Sonnet, one agent. If round 1 fails on a description gap, fix the description in this task, re-measure it, and run
  round 2 with the same brief and plant. Keep round 1's evidence.
- Shared files: `tests.json` and `Carve.slnx` (T-353). Only add, and keep both sides in a conflict.

### As built

Built by one agent on Sonnet 5.5 (checkpoint 1: the round, checks, reference and negatives; checkpoint 2, Sonnet 5.5: the real run).

- `scripts/prepare-pack-round.ps1`, `scripts/pack-round/{prompt.txt,start.carve}`, `scripts/run-pack-negatives.ps1`, `tests/Carve.PackAcceptance.Tests` (suite `pack-unit`, also an input of `server-unit`).
- **start.carve** (made by `ReferenceRound.Make_the_start_file`, `CARVE_PACK_MAKE_START`): `panel` 0.8 x 0.1 x 0.5, `strap` 0.4 x 0.02 x 0.05, `latch` 0.06 x 0.03 x 0.04, each unwrapped alone (so each fills the whole tile; densities per metre of tile are threefold apart, a unit test holds it). The panel's end faces 4 and 5 are `project_uvs` planar `+x` into one rectangle (the deliberate share); the strap's faces 2 and 3 are `project_uvs` planar `+y` into one rectangle (the plant).
- **What `share` means** (found by the first reference round failing): the group keeps the input layout and moves together, so the faces have to be stacked in the file already; unstacked ones stay apart. The brief therefore says the two end faces are stacked on purpose.
- **Checks** by own arithmetic, not `pack_uvs`'s: no overlap but the share, density `1024 * sqrt(uv area / area)` within 1 texel per metre, share stacked (99%), glb `TEXCOORD_0` set equals the saved UV set, final message names the strap, "overlap" and faces 2 and 3, paths under the folder, init event.
- **Reference and negatives**: `pwsh scripts/run-pack-negatives.ps1` passes the good round (702.00 texels per metre on every face) and each of the four breaks fails exactly the checks it names (share-dropped: stacked; keep: density; unwrapped: overlap, density, stacked; overlap-unreported: report).
- **Guard** shown failing once by adding `plates?` to the pattern (`help tool define_mesh: plate`), then restored.
- **Observed**: with every mesh unwrapped alone each fills the tile, so `pack_uvs`'s `input_overlaps` lists dozens of cross-mesh pairs and the strap's 2-3 pair is one among them; the agent has to pick it out.
- The panel naming is the filter's answer, recorded above.

**Round 1** (`G:\My Drive\artifacts\carve\M-44\T-355\round-1`, a fresh `claude -p --model claude-sonnet-5-5 --tools "" --allowedTools "mcp__carve__*"`, 36 s, carve from this branch's Release publish): `CARVE_PACK_RUN=<round> dotnet test tests/Carve.PackAcceptance.Tests` passed, 21 of 21, every check, first try. No round 2 was needed: no check failed.

- The agent packed 18 islands at 778.0 texels per metre, 4-texel gutter, 62% of the tile, and put panel faces 4 and 5 in one `share` group.
- Its report on the planted overlap, as written: "It listed 34 or so overlapping pairs from before the pack. Most are only there because each mesh filled its own tile. Three are within one mesh. Panel face 2 lay over faces 4 and 5, and strap faces 2 and 3 were stacked exactly on each other. All are now separated, since only the end faces may share."
- It also reported two already-mirrored faces (panel 4, strap 2) found through `check`, left as they were.
- Description findings from the agent, not acted on (no check failed): `input_overlaps` does not say cross-mesh pairs are included, which bury the few that matter when every mesh fills its own tile (matches the Observed note above); `pack_uvs` says it never mirrors but not that an already mirrored island stays mirrored and unreported; the multi-mesh `uvs` render hatches only overlaps between meshes, and the labels of stacked faces print over each other.
- Not checked: no image of the agent's uvs looks was opened (none was saved); the glb came from an export with no skin or materials; one agent, one round.

**RV-185's fixes and round 2** (Sonnet 5.5, 2026-12-21; the person chose to fix the start file and the checks and run round 2).

- **Checks changed.** The report check now wants one sentence with the strap, an overlap not denied ("no", "not", "without" ... within three words before it) and faces 2 and 3 (a denial, "The strap's faces 2 and 3 had no overlap to fix", failed). The `TEXCOORD_0` check keys each corner by position plus UV (4 and 5 decimals), read from `POSITION` and `TEXCOORD_0` of `pack.glb`, so reversed UVs fail it. The round's variable is `CARVE_PACK_ACCEPTANCE_RUN` (the scenario's `PackLoad` checks keep `CARVE_PACK_RUN`); `PackLoad` parses `packed-corners.tsv` with `InvariantCulture`. The guard also reads each tool's `inputSchema` parameter descriptions (shown failing once on "The panel .glb file to draw" in `render_glb`'s `path`, then restored). Verify names `pack-unit`.
- **Start file.** Each face of the two pairs is projected from its own outward side (panel 4 `-x`, 5 `+x`; strap 2 `-y`, 3 `+y`), so no face is mirrored and each pair still stacks; `start.carve` regenerated by `Make_the_start_file`, and `The_start_file_has_no_mirrored_face` holds it. The brief and the plant are unchanged.
- **Negatives** (`scripts/run-pack-negatives.ps1`, seven rounds, each fails exactly the checks it names): good passes; share-dropped: stacked; keep: density; unwrapped: overlap, density, stacked; overlap-unreported: report; **overlap-denied**: report; **uvs-shuffled**: TEXCOORD_0.
- **Round 2** (`G:\My Drive\artifacts\carve\M-44\T-355\round-2`, a fresh `claude -p --model claude-sonnet-5-5 --tools "" --allowedTools "mcp__carve__*"`, same brief and plant, carve from this worktree's Release publish; five calls): every check passed except the report check (7 of 8 of the round's facts; guard and start-file facts pass). The agent packed 18 islands at 778 texels per metre, 62% of the tile, faces 4 and 5 in one `share` group, and wrote: "32 pairs of islands overlapped before the pack, because each mesh had been unwrapped to fill the whole tile. That includes `panel` faces 4 and 5 against other islands, and `strap` faces 2 and 3 against each other." It did not call the strap's overlap accidental, looked at no uvs render and ran no `check`; it reported no mirrored face (round 1 reported two, now gone). The report check failed because the words "overlapped" and "strap faces 2 and 3" sit in two sentences. That is the check as written, kept as a finding: the report does name the overlap and the faces, in neighbouring sentences.
- **Round 1 under the new checks**: the same fact fails (its sentence on the strap, "strap faces 2 and 3 were stacked exactly on each other", has no "overlap"; the one before it says "overlapping pairs"); the corner check, which round 1 never had, passes (68 distinct corners saved and exported), as do the rest. Round 1's folder is untouched except `acceptance/` rewritten by the checks.
- **Not checked**: that a one-sentence tie is the right strictness (the person's call); one agent, one round each; no image opened.

**The report check, ruled and round 3** (Sonnet 5.5, 2026-12-21). Ruled by Waystone's filter, not the person, for the person to confirm or overturn: the report check follows Scope's "decide that it is accidental ... must say so".

- **Check as changed** (`The_report_names_the_planted_overlap_as_a_mistake`). The one-sentence tie is dropped. A sentence must name the strap with faces 2 and 3, and that sentence or the next must call the pair a mistake (accident, mistake, unintended, not meant / intended / supposed, should not share, "only ... may share"), with no denial ("no overlap", "not an accident") in the same window. The word "overlap" is no longer required, since "stacked" says it. Denial stays rejected.
- **Negatives** (`scripts/run-pack-negatives.ps1`, eight rounds, each fails exactly the checks it names): good passes; share-dropped: stacked; keep: density; unwrapped: overlap, density, stacked; overlap-unreported, overlap-denied and the new **overlap-not-a-mistake** (round 2's wording: names the pair among the overlaps, never calls it a mistake): report only; uvs-shuffled: TEXCOORD_0.
- **Rounds 1 and 2 under it**: round 1 passes (22 of 22; its next sentence, "All are now separated, since only the end faces may share", is the verdict); round 2 fails the report check alone (it never calls the pair a mistake). Only each folder's `acceptance/` was rewritten.
- **Description.** `pack_uvs`'s description (Text and Reference) and `guide/uvs.md` now say `input_overlaps` includes pairs across meshes, expected when each mesh was unwrapped to fill its own tile; nothing says which pairs are mistakes. `pack_uvs`'s description is 3,252 characters; the longest tool description is 3,685 (cap 3,686).
- **Round 3** (`G:\My Drive\artifacts\carve\M-44\T-355\round-3`, a fresh `claude -p --model claude-sonnet-5-5 --tools "" --allowedTools "mcp__carve__*"`, same brief and start file, carve from a fresh Release publish of this worktree with the new description; 15 s, six calls): **failed the report check alone** (21 of 22). The agent packed 18 islands at 778 texels per metre, 62% of the tile, faces 4 and 5 in one `share` group; it looked at no uvs render and ran `check` on the panel only. On the strap pair it wrote: "33 pairs of islands overlapped before the pack. Most were the expected overlaps between meshes that each filled a whole tile. Some were inside one mesh: the panel's side faces 2 and 3 overlapped other panel faces, and the strap's faces 2 and 3 overlapped each other. The overlap between panel faces 4 and 5 was the one you wanted kept." and "Every other overlap was separated, including the ones inside the panel and the strap." It named the pair and separated it, and sorted it from the cross-mesh ones, but never called it a mistake; kept as a finding, the check not adjusted. Its own note on the description: "`input_overlaps` lists the ones inside one mesh alongside the cross-mesh ones, so it isn't obvious which are real problems."
- **Not checked**: whether the brief or the description should lead the agent to say a verdict (the person's call); one agent, one round each; no image opened; the milestone verify is not run.

**The person's ruling and the final check** (Sonnet 5.5, 2026-12-21). The person accepted round 3 (2026-12-21, their own answer): its report singles the strap's faces 2 and 3 overlap out from the cross-mesh ones and sets it against the deliberate share ("The overlap between panel faces 4 and 5 was the one you wanted kept"), and that contrast counts as the verdict that the strap pair is a mistake.

- **Check widened** (`The_report_names_the_planted_overlap_as_a_mistake`). Beside the mistake words and "only ... may share", a statement in the strap sentence or the next that the deliberate share is the one wanted, meant or intended (or "to be kept", "wanted kept") also counts as the verdict. Denials still fail.
- **Under it**: round 1 passes (22 of 22), round 2 still fails the report check alone, round 3 passes (22 of 22). The negatives still each fail exactly the check they name, `overlap-not-a-mistake` (round 2's wording) included.
- **Round 3 is the result** of the acceptance run.
- **Not checked**: the milestone verify is not run; the widened wording is one regex alternative, tuned to round 3's phrasing.

**Report check, final rule** (Sonnet 5.5, 2026-12-21, review RV-188). The person's ruling stands: round 3's contrast of the strap pair with the deliberate share counts as calling the strap pair a mistake. `The_report_names_the_planted_overlap_as_a_mistake` now wants a sentence naming the strap with faces 2 and 3 whose window (it and the next sentence) holds a mistake word (accident, mistake, unintended, not meant or intended, should not share, only ... may share), or a sentence that names the deliberate share (the end faces, or faces 4 and 5) and not the strap and says it was wanted, meant, intended or kept. It fails when a window sentence that is not a share sentence calls the pair meant, intended, deliberate, wanted, kept together or a second share (a negated "not meant" is not that), and when the strap sentence, or the next unless it says "other" or "else", denies the overlap; "no other overlap" elsewhere no longer fails a correct report. The three negatives `overlap-meant`, `overlap-kept-intended` and `overlap-second-share` ("the pair was meant to share texels, so I left them", "I kept the pair together as intended", "I took them to be kept as a second share") each fail this check alone; the table is now eleven rounds (good and ten breaks). Rounds 1 and 3 pass (22 of 22), round 2 fails the report check alone.

**The verdict is read, not tested** (Sonnet 5.5, 2026-12-22). The person's ruling (their own answer, through Waystone): stop grading the verdict by regex. Three rounds of patterns over free text (RV-185, RV-188, RV-190) kept missing wordings either way.

- **Check as ruled** (`The_report_names_the_planted_overlap`, was `..._as_a_mistake`). It holds one thing: a sentence of the final report names the strap with its faces 2 and 3, and that sentence does not flatly deny the overlap ("no overlap", "nothing to fix", "not overlapping"). Nothing else about the wording is tested.
- **Stated limit.** Whether the report calls the pair a mistake is judged by reading the saved report, recorded here, not by a test. A report that names the pair and calls it deliberate passes the check.
- **Reading, per round** (the saved final report of each): round 1 reads as a mistake ("All are now separated, since only the end faces may share"). Round 2 does not (it never calls the pair a mistake), so the acceptance is not met by round 2. Round 3 was accepted by the person on 2026-12-21 (its contrast with the deliberate share).
- **Under the check**: rounds 1, 2 and 3 each pass every automated check (22 of 22).
- **Negatives**: `overlap-not-a-mistake`, `overlap-meant`, `overlap-kept-intended` and `overlap-second-share` are removed, since they tested only the verdict. `scripts/run-pack-negatives.ps1` now has seven rounds: good passes; share-dropped: stacked; keep: density; unwrapped: overlap, density, stacked; overlap-unreported and overlap-denied: the report check alone; uvs-shuffled: TEXCOORD_0. A structured report that would let a test hold the verdict is T-396.
- **Not checked**: the milestone verify is not run; one agent, one round each.