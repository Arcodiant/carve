---
description: >-
  Review of M-35 round 3, checking RV-116's answers
---
# RV-117 — Review of M-35 round 3, checking RV-116's answers

**Status:** Answered

**Reviews:** M-35

**Round:** 3

**Previous:** RV-116

**Diff:** 271714ab27f98f81ca19fe57dccb2a09e7e534cc against origin/main

**Reviewer:** one fresh reviewer, claude-opus-5-5 (Claude Opus 5.5), checking RV-116's answers

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

### F1 — A `loose` entry outlives its mesh, so a script that did not run a later maker may change the mesh made again under that name

**Where:** `src/Carve.Server/RunScriptTool.cs:417` (the entry is set once and never dropped), with `:282` and `:296` (`Own` and `Mine` read it before any other rule)
**Rubric:** 1. Correctness; 5. Design decisions (the ownership rule, server F2 of RV-114: a statement that changes a mesh its script did not make is refused)
**Severity:** Minor

RV-116 F1's answer lets the callers of a detaching script change the mesh it cut loose. But `loose[name]` is keyed by name and is kept for the rest of the run. When the mesh is deleted and another script makes a new mesh under the same name, the entry still lets those callers change the new mesh. Nothing records that change. A scratch probe on `ToolHarness` (a copy of `ccadb399` outside the worktree, since removed) ran `o.carvescript`, which is `run_script(path: "s.carvescript")` (it defines `step3`), `run_script(path: "a.carvescript")`, `delete_mesh(mesh: "step3")`, `run_script(path: "z.carvescript")` (it defines `step3` again), `run_script(path: "a.carvescript", params: {"go": 1})`. Here `a.carvescript` runs `other.carvescript` (`detach(meshes: ["step3"])`) when `go` is 0, and when it is 1 it runs `move(mesh: "step3", ...)`. The run succeeds. The model keeps the moved `step3`, and its record still says `z.carvescript:step3` at z's hash, although `a` never ran `z`. Without the earlier detach, the same move by a script that is not z's caller is refused: `line 2: run_script: a2.carvescript: line 1: move: 'step3' was made by z.carvescript, not by this script`. One fix: drop a name's `loose` entry when the mesh is removed or made again, where `Own` already updates `Made`.

**Outcome:** skipped: filed as B-21 off-milestone, by Waystone's filter's answer (2026-11-30), for the person to confirm or overturn

### F2 — RV-116 F2's kept owner goes stale, so a refusal can name the wrong script, including the refused script itself

**Where:** `src/Carve.Server/RunScriptTool.cs:301` (`Owner` reads `loose` first), with `:417`
**Rubric:** 5. Design decisions (the ownership ruling: refused "naming the line and the owner")
**Severity:** Nit

`Owner` gives the owner recorded at the detach even after the mesh has been made again by someone else or reclaimed. It does this for every refused script, not only the detaching one. Two scratch probes, same setup as F1, both refused with a wrong owner. (a) `run_script(s)`, `run_script(other)`, `delete_mesh(mesh: "step3")`, `run_script(z)`, `run_script(x)`, where `x` moves `step3`. The refusal reads `line 5: run_script: x.carvescript: line 1: move: 'step3' was made by s.carvescript, not by this script`, but `step3` is z's. (b) `run_script(s)`, `run_script(other)`, `run_script(s)`. The refusal reads `line 3: run_script: s.carvescript: line 1: define_mesh: 'step3' was made by s.carvescript, not by this script`. The same rerun at session level correctly reads `made by hand`. Dropping the entry as in F1's fix also fixes this. Otherwise give the kept owner only to the detaching script's own refusal, the case RV-116 F2 was about.

**Outcome:** skipped: filed as B-21 off-milestone, by Waystone's filter's answer (2026-11-30), for the person to confirm or overturn

## Summary

I checked RV-116's four answers against `git diff 171c4db1..ccadb399`.

- **F1 (fixed):** the answer holds for the finding's session and for every replay I tried. The two findings above are edge cases its new `loose` map opens up.
- **F2 (fixed):** the answer holds for the detaching script's own refusal, but the kept owner leaks into other refusals (F2 above).
- **F3 (fixed, the person's ruling):** the answer holds. `JsonCap` replaces `ValueCap` only in `Write` and in its message, and the string and list cap and the 64-deep limit are unchanged. D-8, the README and `help scripts` all give 100,000,000. D-8's 24-character worst case (`-1.2345678901234567E-308`) is right.
- **F4 (skipped):** `docs/bugs/B-20-*.md` holds the failing case.

What I ran, on a copy of `ccadb399` exported outside the worktree:
- Server `RerunToolTests`, `SaveScriptToolTests`, `RunScriptLanguageTests` and `HelpToolTests` (57, including every description at 3,686 characters or less), and Core's `Scripts` tests (229). All pass.
- `RunScriptTool.cs` and `ScriptInterpreter.cs` put back to `171c4db1`: both new F1/F2 server tests fail, and so do the three changed or new Core tests. So each test would fail without its fix.
- Scratch replay probes on F1's fix, each `save` before `save_script`, `clear`, replay, `save`, compared byte for byte. All were the same: (1) a detach then a direct `delete_mesh`; (2) the detach nested one level deeper (`w.carvescript` runs `other.carvescript`), then a hand `move`; (3) a session-level rerun of the owner after the detach and hand edit, which is refused (`made by hand`), so it is not journalled.
- The F1 and F2 probes above.

I removed all probes. Everything else I confirmed by reading. I did not run the scenarios or the negatives script.
