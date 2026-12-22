---
description: >-
  Review of M-44 after its second rebase
---
# RV-199 — Review of M-44 after its second rebase

**Status:** Answered

**Reviews:** M-44

**Round:** 5

**Previous:** RV-196

**Diff:** 43db0cd18e1766985a122addcfe485f32944513d against 831f84f3ff0f09b81645f03f2fdf0820b6a47910

**Criteria:** 89b0e566ee3f09f54b102c42ade0a6fe4406f4db (with D-6)

**Reviewer:** claude-opus-5-5

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD` with
     the tracker's docs/ left out (reviews.diff_patch_id computes it). Criteria: filled at reserve,
     a fingerprint of the reviewed item's acceptance criteria and the design decisions they cite;
     leave it as it is. Reviewer: the model or agent that reviewed. The reviewer writes one ### per
     finding under ## Findings, saying what was found and where, with an **Outcome:** line left as
     —; the implementer fills each with `fixed`, `skipped: <reason>`, `no change needed: <reason>`
     or `deferred to <ID> (owner: <who>): <reason>`, then sets **Status:** Answered. Several
     reviewers in one round write into this one file, each under its own `## Findings: <its part>`
     heading in place of ## Findings; every ### under any of them is a finding. See the cairn
     skill's references/artifacts.md and orchestration.md. -->

## Findings

### "frames" in render's compare help clashes with "frame" used three other ways in the same text

`src/Carve.Server/RenderTool.cs:314` and `:317` (`LodText`, from `88e609c0` and `1d8e89b0`). Rubric
point 1 (correctness: what the change breaks elsewhere, here main's served text). The rebase fixes
replaced "panels" with "frames": "one image, three frames wide with no gap" and "bones are drawn on
the first two frames". In the same paragraph "frame" already means the camera's view: "All three
share one camera, framed on LOD 0" (`:315`) and "only what falls inside the frame is counted"
(`:316`). After the change, "the frame" in `:316` reads as one of the three, so it is no longer clear
whether pixels are counted inside the whole camera view or inside one third. Elsewhere in render's
text "frame" is also the time point of a pose or clip ("in the pose or clip of the frame", `:270`;
the `bones` argument, "in the frame's pose", `:376`), so "the first two frames" could also be read as
animation frames. Render already has a word for one part of a composite image: "tile" ("one image
of 2 to 6 tiles", "Tiles are 2 pixels apart", `:250`-`:252`), and the compare image is built by the
same `SheetComposer.Compose` with `gutter: 0` (`:684`). "three tiles wide with no gap" and "the first
two tiles" would say the same thing in render's own words, and the pack guard
(`GuardTests.Names`) does not match "tile".

**Outcome:** fixed

Fix: "tiles", render's word for one image of a combined sheet, in `RenderTool.cs`'s `compare` help (both places) and in `guide/parts.md`'s account of `compare` (dbe079e7)

## Summary

Reviewed M-44's own diff before and after its second rebase onto `origin/main` (new base `831f84f3`,
old base `b49c7881`, pre-rebase tip `5b5f11f5` from the reflog, now `48ce81ee`), plus the two rebase
fixes `88e609c0` and `1d8e89b0` (tip `1d8e89b0`).

Read: `git range-diff b49c7881..5b5f11f5 831f84f3..48ce81ee` (48 of 50 commits kept; the two dropped,
`cairn: start M-12` and `cairn: start M-44`, are already on main as `5c16658a` and `9f93067a`; 11
commits changed, all in conflict context only) and each changed hunk; the rebased M-44 diff
(`git diff origin/main...HEAD`) of `tests.json`, `Carve.slnx`, `GeneratedFileTests.cs`, `CLAUDE.md`
and `guide/`; `RenderTool.cs`'s refusal block for every mode but uvs set against main's, line by
line; `RunUvs`'s `UvRefused` (still refuses `lod` and `compare`); `GuardTests.cs`; the two wording
commits.

Holds: the `uvsOnly` list does what main's `imageProblem` did for `image` in every mode but uvs
(listed first among the call's other problems, alone as a plain error, the same words), and adds
`meshes` the same way; with both and nothing else, both are listed. Main's `lod` and `compare`
checks are kept unchanged and `lod`/`compare` stay in the known arguments and the schema order
(`EditToolDefinitionTests`). The tool count of 73 is main's 72 plus `pack_uvs`. `VerbosityToolTests`
skips both main's `rims` and M-44's `all`. `EveryToolStage` lists `pack_uvs` beside main's
`solidify`, `define_lod`, `delete_lod` and `set_collision`. `tests.json` parses, with `pack-unit`
after `lods-unit` and the pack closure in `server-unit`'s inputs; `Carve.slnx` and `CLAUDE.md` keep
main's LODs and finish rows beside M-44's; `GeneratedFileTests` leaves out both `terminal-parts.carve`
and `rover-lods.carve`; `guide/tools.md`'s render row has both `meshes` and `lod`/`compare`. No other
served text says "panel".

Ran: `dotnet build tests/Carve.Server.Tests`; `dotnet test tests/Carve.Server.Tests` filtered to
RenderTool, EditToolDefinition, ToolHarness, Verbosity, HelpTool, QuickReference and PackUvs (124
passed); `dotnet test tests/Carve.Core.Tests --filter GeneratedFileTests` (52 passed);
`dotnet test tests/Carve.PackAcceptance.Tests --filter Tier!=regression` (14 passed, 8 skipped,
the round-folder checks with no `CARVE_PACK_ACCEPTANCE_RUN`; the guard ran and passed);
`dotnet build scenarios/Carve.Scenario.Replay`. Not run: the full suites, `scenario-pack` (GPU) and
the other regression suites.
