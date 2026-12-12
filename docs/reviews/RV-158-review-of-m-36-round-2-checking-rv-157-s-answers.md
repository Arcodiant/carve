---
description: >-
  Review of M-36, round 2: checking RV-157's answers
---
# RV-158 — Review of M-36, round 2: checking RV-157's answers

**Status:** Answered

**Reviews:** M-36

**Round:** 2

**Previous:** RV-157

**Diff:** 1fd0ca9918a02653380fbc3b4eb5503857960c4b against origin/main

**Reviewer:** claude-opus-5-5 (two reviewers: the placement and rerun answers; the language, export, scenario and docs answers)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: RV-157's placement and rerun answers (claude-opus-5-5)

### R1. After P2, detaching a part's only child turns its parent into a kept key, so the rerun no longer refuses — Minor

Rubric 1, correctness. `Remember` (src/Carve.Server/ScriptPlacements.cs:99-101) decides whether a key "placed children" by looking at the record. It never keeps a key that some recorded placement `p.Name + "/"...` sits under. P2's `GeneratedRun.Without` (src/Carve.Core/Generated.cs:86-92) and the in-run detach (RunScriptTool.cs:515) now drop the detached mesh's placement from the record. So when a parent's only child (or the only children across every placement of its key) is detached, the parent stops looking nested. Its key becomes keepable with `new Built(mesh, ..., [])`, which has no children.

Proved in a scratch copy, outside the repo:

```
part glass(w) { primitive(kind: "box", name: "g", size: [w, 1, 0.02]) }
part window(w) {
  primitive(kind: "box", name: "sill", size: [w, 0.1, 0.2])
  place(part: glass(w), name: "glass", translation: [0, 0.6, 0])
}
place(part: window(1), name: "window_north", translation: [0, 1, 0])
```

1. Run the script.
2. `detach {"meshes":["window_north/glass"]}`.
3. Rerun it unchanged.

The rerun succeeds with `kept:["window_north"]`, `rebuilt:[]`. The hand-made glass stays as the kept part's child.

Add `place(part: window(1), name: "window_south", ...)` and do the same steps. `window_south/glass` keeps the key nested, the body runs, and the rerun is refused: `line 8: place: 'window_north/glass' was made by hand, not by this script`.

So whether the key is kept changes the outcome, not just the speed (T-291: "skipping is only speed"). The single-window rerun also breaks D-8's "after a detach a rerun that would make that mesh is refused". The body still places `glass`, which the kept path skips without a word. Before 9400bd95 the placement stayed in the record, so this could not happen.

Fix: decide "places children" from the part's declaration, not from the record, the way P1's `defining` set does. Never keep a key whose part body (or a body it reaches) holds a `place`. Add the single-window detach-then-rerun case to `A_detached_owner_is_hand_made_and_its_instances_stay_the_scripts`, expecting the refusal.

**Outcome:** fixed

*Answer:* Whether a part places children is decided from its declaration: a `parenting` set (every part function whose body holds a `place`, in a loop or `if` too), filled beside P1's `defining` set in `RunScriptTool.cs`, is never kept; the record-based check in `Remember` is removed. A detached only child is refused as made by hand with one window and with two, and an unchanged rerun keeps what it kept before (`RunScriptRerunPartTests.A_detached_only_child_is_hand_made_whether_or_not_its_parent_is_placed_again`, the 1-window case failing without the fix; ee630492). A part whose `place` never runs is now never kept either: speed only

### R2. The two exceptions to byte-equality are documented, but not ruled on, not in D-8, and contradicted by stale tracker lines — Minor

Rubric 5 and 7. M-36's "Decided at planning" says "A rerun is byte-equal to a run from `clear`". T-291's Notes send "any case where they would differ" to the person. P6 named the removed-placement material case and asked for the person's ruling, or for the order to be restored. The answer restored the order. The remaining case (a no-`clear()` script's material it no longer defines) and the hand-made mesh case are now documented as exceptions in `help scripts` (ScriptsTopic.cs:93) and guide/scripts.md:69. Neither has a ruling.

- D-8 states neither the invariant nor its exceptions (no `Exceptions:` entry under the decision). D-8 is the design record a Rule departure must be recorded in.
- T-291's *As built* still says "Not settled, left as is (M-35 behaviour): materials are not reordered" (docs/tasks/T-291-rerun-by-part.md:89-90). Its own new "After RV-157" bullet, two lines down, says `Reordered` now restores material order.
- M-36's *Known and left* (docs/milestones/M-36-parts-written-once.md:240-241) still says material order is not restored.
- The two texts word the hand-made exception differently. The guide says "save what the script does not own: a hand-made mesh ...", which also covers a hand-made material or part keeping its slot. `help scripts` names only "a hand-made mesh".

The texts otherwise agree on both exceptions.

Fix:
- Take the two exceptions to the person, or to the filter as P2's ruling was, and record them under D-8's rerun decision as `Exceptions:`.
- Delete the two stale lines.
- Use the guide's "what the script does not own" in `help scripts` too.

**Outcome:** fixed

*Answer:* One wording in `help scripts` and `guide/scripts.md` ("save what the script does not own, which stays: a hand-made mesh, material or part, and, in a script that does not start with clear(), a material it once defined and no longer does"), matching `Model.Reordered`; D-8's rerun decision records the invariant and an `Exceptions:` entry with the person's ruling of 2026-12-11 (accept both); T-291's As built and M-36's Known and left now say material order is restored (RV-157 P6) and record the ruling (2d02aabb)

## Findings: RV-157's language, export, scenario and docs answers (claude-opus-5-5)

### S1. D-8 still says no reserved word may name a field, which W1's answer now allows for `part` — Minor

W1's fix (src/Carve.Core/Scripts/ScriptReader.cs:770, `Reserved.Contains(field) && field != "part"`) accepts `part` after `.`, so `r.part.name` reads again. But D-8 was not updated, and it now contradicts the code in two places. The grammar (docs/design/D-8-scripts-the-call-journal-and-atomic-edits.md, `postfix = primary { "." name | ... }` with `name = ..., not a reserved word`) still excludes it, and so does the prose at line 106: "**Reserved words:** ... `part` (`part` from T-288); none may be a `param`, `let`, loop variable, `fn`, fn argument, field or tool name". The changelog line says it, but the design record that `help scripts` and later work treat as the language's rule does not. That is the same kind of design-record-versus-code mismatch as RV-157 W3.

Fix: in D-8, give `postfix` its own field production, `"." ( name | "part" )`, or a note on the existing one, and change "none may be a ... field ... name" to say that `part` may name a field after `.` (define_part's result has one, RV-157 W1).

**Outcome:** fixed

*Answer:* D-8's grammar reads `postfix = primary { "." ( name | "part" ) | "[" expr "]" }`, and the reserved-words sentence says `part` may name a field after `.` (2d02aabb)

### S2. E5's new export refusal is missing from `help export`, and the guide limits it to scene mode — Minor

`GlbParts.Plan` (src/Carve.Server/GlbParts.cs:105-110) now refuses, in every mode with a part tree, a kept node (scene: every part; default: a moving or `keep` part) whose name equals the file stem. Three docs do not match that:

- `ExportTool.Reference`'s "Errors, each a tool error that writes nothing: ..." list (ExportTool.cs:46-50), which is what `help {"tool":"export"}` serves, does not name it. The shear refusal, by contrast, is documented there (line 56).
- guide/modelling.md (the new sentence) says only "a scene export of a file named like one of its parts is refused". A default-mode export is refused the same way, e.g. `export {"path":"Mast.glb"}` of the rover, where `Mast` moves. guide/parts.md, which describes the tree and scene nodes, says nothing.
- docs/changelog/UNRELEASED.md's RV-157 line lists W1, L1 and L2 but not this new refusal, which a user can hit.

CLAUDE.md's "user docs are kept current" rule covers a new refusal. Fix: add to the Reference's error list "a file whose name (without .glb) is the name of a part that gets its own node (a moving or keep part; every part in scene mode), naming the part, to rename the file or the part". Say "an export" rather than "a scene export" in guide/modelling.md, with the same clause in guide/parts.md. Add the refusal to the changelog line. Check that the description stays under 3,686 characters if any of this text goes there.

**Outcome:** fixed

*Answer:* The refusal is in `help export`'s error list, `guide/modelling.md` (every export with a part tree, with the mode detail), `guide/parts.md` and the RV-157 changelog line (2d02aabb)

## Summary

Two reviewers, both claude-opus-5-5, in parallel, checking RV-157's answers (commits 4920d9ba, 9400bd95, 34fe2f7e, c8c3867f): one took P1–P6, W2 and W7; the other L1–L5, E1–E7, W1 and W3–W8. Each probed in a throwaway copy of the tree and ran the targeted tests.

- I read 9400bd95 (ScriptPlacements, RunScriptTool, Model.Reordered/InSlotsOf, GeneratedRun.Without, ScriptsTopic, guide/scripts.md, D-8, T-291) and the new RunScriptRerunPartTests against RV-157's P1-P6, W2 and W7. I ran those suites (63 pass) and probe tests in a scratch copy: a nested child body defining a material in a clear() script, detach then undo then rerun, save/open after a detach, and an in-run detach of a placed owner. P1 (never keep a defining body, refusal still runs), P3 (runtime check on evaluated arguments; define_target, open, run_script and bake, the other path-taking tools, are already refused), P4, P5, P6/W2 (material order) and W7 hold. Each fix's test fails without it. P2 holds for owners but opens R1: detaching a part's only child makes its parent keepable, which changes a refusal into a silent success. R2 is the exceptions' record and stale tracker lines.

- I checked L1-L5, E1-E7, W1 and W3-W8 by reading 4920d9ba and c8c3867f against each finding and its neighbours, and by running ScriptPartTests, GlbPartsTests, ExportPartsToolTests, HelpToolTests, TextureTransformProbeTests and the PartsFunctionsAcceptance unit tests in a throwaway copy (all pass, the pinned key and the 3,686 cap included). L2's Quoted escaping matches D-8's new text exactly and replaces any param's raw text. L3's prefix cache is per run (a new Runner per Run, shared only by that run's bodies) and its fns cannot change after first use, since the reader requires a fn declared above its call. L5's throw is reachable only if Build is called after Place returns, and the one host, ScriptPlacements, calls it synchronously. E3's test fails without the shift: (1.5, 0) is absent and (1, 0) appears three times. E1's self-mirror check together with the mirror check rules out translated copies. E5 refuses no committed export: rover, stone-room, room/room-2 and the scenarios' and tests' file names were checked against their parts. E6's regex matches nothing in src. Every answer holds. The two findings are docs that the W1 and E5 fixes left behind.
