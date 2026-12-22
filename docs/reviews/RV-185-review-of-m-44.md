---
description: >-
  Review of M-44
---
# RV-185 — Review of M-44

**Status:** Answered

**Reviews:** M-44

**Round:** 1

**Previous:** —

**Diff:** 7751f654401a7bf73bb10d5bee87971939cd5e0b against b49c78819a3f69268b7e242ba9d5d0d83d9b8294

**Criteria:** 89b0e566ee3f09f54b102c42ade0a6fe4406f4db (with D-6)

**Reviewer:** claude-opus-5-5 (three reviewers: T-349 and T-352; T-351 and T-350; T-353 to T-355 and the whole diff)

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

## Findings: T-349 and T-352, the Core pack and pack_uvs (claude-opus-5-5)

### The refusal header miscounts once the problem list is capped

**Where:** `src/Carve.Server/PackUvsTool.cs:172-177`, with `MeshToolSupport.Failed` at `src/Carve.Server/MeshToolSupport.cs:84-88`. **Rubric:** 1 (Correctness). `Failed` counts the lines it is given; the cap hands it 20 problems plus `and N more problem(s) not listed`, so the header always reads `failed with 21 problem(s)`. The subdivided cube in `Many_unmapped_faces_are_listed_up_to_a_cap` has 96 unmapped faces; the tool answers `pack_uvs failed with 21 problem(s)` then `and 76 more problem(s) not listed`. The not-fitted outcome likewise counts its `not_fitted: [...]` data line as a second problem. The test checks only that `not listed` is present.

**Outcome:** fixed

Fix: `MeshToolSupport.Failed` takes the real count; the cap test asserts 96 problems and 76 unlisted, the fixed-density test 1 problem (8c42cfa2)

### The description's `into` wording contradicts how `size` is applied

**Where:** `src/Carve.Server/PackUvsTool.cs:17` against `src/Carve.Core/UvPack.cs:240-243`. **Rubric:** 1 (Correctness of the description's rules). The description says the tile, `size` texels a side, fills `into`; the Core measures texels of the whole unit square (`Ceiling(Into.U0 * Size) + gutter`). With `into: [0, 0, 0.5, 0.5]`, `size: 1024`, `gutter: 4`, an agent expects 1,024 texels across the half square and gets 512, with a gutter of 4/1024 UV. The Core matches T-349's Scope; the description is what is wrong, and the Reference does not correct it.

**Outcome:** fixed

Fix: the description and schema text say `size` is texels across the whole unit square and `into` the part of it used, with a half-square example (8c42cfa2)

### The Reference says `largest` is ranked by UV area, but the code ranks by rectangle area

**Where:** `src/Carve.Server/PackUvsTool.cs:34` against `:201`. **Rubric:** 7 (docs and As built match the code). The served Reference says "the five largest islands by UV area"; the code orders by bounding-rectangle area (T-352's As built says so correctly). For an L-shaped or diagonal island the orders differ.

**Outcome:** fixed

Fix: the Reference says bounding-rectangle area (8c42cfa2)

### Refusals and arguments that only the tool handles have no tests

**Where:** `tests/Carve.Server.Tests/PackUvsToolTests.cs` (nothing reaches `PackUvsTool.cs:63-131` or `:154`). **Rubric:** 2 (Tests cover the Scope: "each refusal"). Never called: `size: expected a whole number`, `rotate: expected true or false`, `share[g][e]: expected {"mesh": ..., "face": ...}`, `share: expected an array of groups`, `meshes: expected a name`, `meshes: required but missing`, and `into`'s shape errors. Never exercised through the tool: `rotate: false`, `into`, and a share entry named by a part or instance (`Resolve(m.Mesh)` at `:154`, which As built claims). The fixed-density refusal test (`:106-113`) does not check that the meshes are unchanged, the one path where the Core returns a result beside an error.

**Outcome:** fixed

Fix: a theory over every tool-only refusal, each leaving the mesh unchanged; a fact for `rotate: false`, `into` and a share entry named by an instance; the fixed-density refusal checks both meshes unchanged (8c42cfa2)

## Findings: T-351 and T-350, the uvs look with several meshes and the checker PNG (claude-opus-5-5)

### `meshes` refuses an instance with advice to edit its source, though `pack_uvs`' `meshes` takes the same name

**Where:** `src/Carve.Server/RenderTool.cs:836` (`CheckSeveral`, which rewrites `Model.Target`'s problem as `meshes{unknown!["mesh".Length..]}`), with `src/Carve.Core/Model.cs:582-584`. **Rubric:** 1 (Correctness). An instance (or empty) part listed in `render {"mode":"uvs","meshes":[...]}` gets `Model.Target`'s edit-tool wording with `mesh` swapped for `meshes`, for example `meshes: 'door_2' is an instance of 'door'; edit 'door', and every instance follows`. That advice makes no sense for a `render` call, and sits badly with `pack_uvs`, whose `meshes` accepts parts and instances (`guide/uvs.md:18`). An agent that packs the terminal (two doors, one instancing the other) and hands `render` the same list is refused and told to edit something. Either resolve an instance to its source's layout, as `pack_uvs` does, or refuse it in words that fit `render` (say to list `'door'`). No test covers an instance in `meshes`.

**Outcome:** fixed

Fix: the person chose (2026-12-21) to refuse in `render`'s own words: an instance names its source to list, an empty part says it has no layout; tested in `UvTileTests` (8c42cfa2)

### Not every refusal is listed when `meshes` itself is malformed

**Where:** `src/Carve.Server/RenderTool.cs:742-744` (with `MeshList` returning null on any problem, `:897`). **Rubric:** 1 (Correctness). `RunUvs` promises every argument it cannot use is refused by name, all at once, but `meshes: not with mesh` and `highlight: not with meshes` are only added when `MeshList` succeeds. `{"mode":"uvs","meshes":[],"mesh":"a","highlight":{"faces":[0]}}` reports only `meshes: 1 to 16 mesh names, got 0`. The two checks could test `!Absent(meshes)` instead of `several is not null`. Minor.

**Outcome:** fixed

Fix: `mesh` and `highlight` are refused whenever `meshes` is present; three theory rows (8c42cfa2)

### T-350's As built still names the barrel's `StaveWidth` as the checker's cell size

**Where:** `docs/tasks/T-350-a-checker-png-equal-to-the-checker-look.md` (`### As built`) against `tools/Carve.SampleTextures/TextureSet.cs:45`. **Rubric:** 7 (Tracker hygiene). The refactor pass (ffb6a74b) replaced `StaveWidth` with the checker's own `CheckerCell = Size / 8`; the member's As built still describes the removed coupling.

**Outcome:** fixed

Fix: T-350's As built names `CheckerCell` (8c42cfa2)

## Findings: T-353, T-354 and T-355, scenario-pack and the acceptance round (claude-opus-5-5)

### The report check passes a report that denies the plant

**Where:** `tests/Carve.PackAcceptance.Tests/PackAcceptanceTests.cs:139-141`. **Rubric:** 2 (a check must be able to fail). The check matches `\bstrap\b`, then `overlap` with no word boundary or negation, then a bare `\b2\b` and `\b3\b` anywhere in the final message. Replacing the reference round's final message with "Packed the 3 meshes into one tile and kept the panel share. The strap had no overlap to fix. Took 2 minutes." passes all 21 checks. The `overlap-unreported` negative only drops the word "overlap", so it never tests this. T-355's "the report naming the planted overlap" is not held.

**Outcome:** fixed

Fix: the check needs the strap's faces 2 and 3 with a verdict that the pair is a mistake, and rejects a denial; negatives `overlap-denied` and `overlap-not-a-mistake` fail it alone (2aa293e6, f0c840b7; widened to the person's ruling in the commit after)

### The TEXCOORD_0 check compares sets of UVs, not each corner's UV

**Where:** `tests/Carve.PackAcceptance.Tests/PackAcceptanceTests.cs:123-132`. **Rubric:** 2 (a check must be able to fail). It compares the set of distinct UVs (5 decimals) in `pack.carve` with that in `pack.glb`, never tying a UV to its vertex. Reversing all 72 TEXCOORD_0 values in the reference round's `pack.glb` still passes. T-353's load check keys on position plus UV (`PackLoadTests.cs:29-34`); T-355's "equal to the saved UVs" is not held.

**Outcome:** fixed

Fix: each corner is keyed on position plus UV from the glb's `POSITION` and `TEXCOORD_0`; negative `uvs-shuffled` fails it alone (2aa293e6)

### The scenario's load checks and the round's checks read the same variable, CARVE_PACK_RUN

**Where:** `tests/Carve.PackLoad.Tests/PackLoadTests.cs:17`, `:56-65`; `tests/Carve.PackAcceptance.Tests/PackAcceptanceTests.cs:264`. **Rubric:** 6 (suite inputs honest). Both projects run when `CARVE_PACK_RUN` is set; every earlier pair keeps its own name (`CARVE_PARTS_RUN` / `CARVE_PARTS_ACCEPTANCE_RUN`). From a shell where `prepare-pack-round.ps1:8`'s advice was followed, `dotnet test Carve.slnx` fails `Carve.PackLoad.Tests` on the round folder, and the reverse holds for a scenario run folder. Both `CLAUDE.md` rows name the same variable.

**Outcome:** fixed

Fix: the round reads `CARVE_PACK_ACCEPTANCE_RUN`; scripts and `CLAUDE.md` follow (2aa293e6, 87d2ff3f)

### PackLoad parses the corner table with the machine's culture

**Where:** `tests/Carve.PackLoad.Tests/PackLoadTests.cs:29`. **Rubric:** 1 (Correctness). `ExportStage.cs` writes `packed-corners.tsv` with `InvariantCulture` "R"; the test reads it with `.Select(float.Parse)`. Under de-DE `float.Parse("0.25")` is 25; under fr-FR `-0.10000001` throws.

**Outcome:** fixed

Fix: parsed with `InvariantCulture` (2aa293e6)

### A looser frame tolerance landed on the filter's answer, not the person's

**Where:** `scenarios/Carve.Scenario.Pack/PackLook.cs:73` (`DarkCell = 3`, against the shared `Checks.Exact = 2`) and `FramesStage.cs:74` (`Tolerance = 2` px for mean cells). **Rubric:** project working rule "Ask, don't land". T-354's Notes sent every tolerance differing from a shared rule to the person; its As built and the retrospective record that Waystone's filter answered, not the person. It needs the person's answer before the merge, or should go back to 2.

**Outcome:** no change needed: the person kept the dark-cell tolerance at 3 (2026-12-21, through Waystone), back to 2 when B-8 is fixed

### The door's density check states one tolerance and applies another

**Where:** `scenarios/Carve.Scenario.Pack/PackStage.cs:66`. **Rubric:** 2 (a check says what it holds). The message says "within 1 texel per metre of rounding"; the test passes anything within 2.5, on one edge each of door and housing. On the 0.16 m edge one texel of rounding is already 6.25 texels per metre. The every-edge check above it (`worst <= 1.0` texel) is the real hold.

**Outcome:** fixed

Fix: the door line is dropped; the every-edge check (worst edge within 1 texel) holds the door (2aa293e6)

### The round's deliberate share and its plant each carry an unmentioned mirrored face

**Where:** `tests/Carve.PackAcceptance.Tests/ReferenceRound.cs:35,37` (which make `scripts/pack-round/start.carve`). **Rubric:** 1 (the plant is exactly the intended fault). Both pairs are projected from one side (`+x` for panel 4 and 5, `+y` for strap 2 and 3), so panel 4 and strap 2 are mirrored (positive signed area, every other face negative). The round has a second, unplanned fault, and the deliberate share textures one panel end mirrored. The fresh agent reported both as a side finding; no check or brief mentions them. T-353 avoided this by projecting each end from its own side (`BuildStage.cs:43-46`).

**Outcome:** fixed

Fix: each face of each pair is projected from its own side; `start.carve` regenerated; a fact holds no face mirrored; round 2 and round 3 ran on it (2aa293e6)

### The guard reads tool descriptions and help, but not the schema's parameter descriptions

**Where:** `tests/Carve.PackAcceptance.Tests/GuardTests.cs:40`. **Rubric:** 2 (the guard can fail). The fact reads each tool's `description`, the `help` index, entries and topics, but not `inputSchema.properties.*.description`, which the agent is also served. Nothing in `src/` names a panel, strap, latch or hinge today, so a gap, not a live miss.

**Outcome:** fixed

Fix: the guard reads `inputSchema` parameter descriptions; shown failing once on a planted word (2aa293e6)

### T-355's Verify line does not name the suite that runs its guard

**Where:** `docs/tasks/T-355-uv-packing-acceptance-run.md:17` (`**Verify:** server-unit`). **Rubric:** 4 (honest Verify scope). The guard, the start-file fact and the pattern theory run in `pack-unit`, which T-355's Verify does not name, so `cairn task T-355 verify` never ran them; only the milestone verify did.

**Outcome:** fixed

Fix: T-355's Verify line names `pack-unit` (87d2ff3f)

## Findings: the whole diff (claude-opus-5-5)

### "Eleven frames" in the docs; the scenario now has twelve views (fourteen captures)

**Where:** `CLAUDE.md` (layout row `scenarios/Carve.Scenario.Pack`), `docs/changelog/UNRELEASED.md:9`, T-354's description line. **Rubric:** 7 (docs against the code). T-354 added `after-checker-below` (`FramesStage.cs:47`), and `after-uvs` is also captured at 256 and 1024; the row and the changelog still say eleven.

**Outcome:** fixed

Fix: `CLAUDE.md`, `UNRELEASED.md` and T-354 say twelve views (fourteen captures), naming `after-checker-below` (87d2ff3f)

### M-12's status change rides on M-44's branch

**Where:** `docs/milestones/M-12-lods-and-collision.md:7` (Planned to Active, commit e71333ad "cairn: start M-12"). **Rubric:** 3 (no scope creep). No M-44 member covers this edit; merging M-44 would carry another milestone's start onto `main`.

**Outcome:** no change needed: `cairn: start M-12` was on local `main` (unpushed) when M-44 started, and M-12 is Active; carrying the start to `main` records a real state

## Summary

Round 1 of M-44's review, at the milestone after its rebase onto `main` and the refactor pass. The diff (about 70 files, 4,400 lines) was split by member range among three Opus 5.5 reviewers, run in parallel: the Core pack and `pack_uvs` (T-349, T-352); the uvs look with several meshes and the checker PNG (T-351, T-350); scenario-pack and the acceptance round (T-353 to T-355), with one pass over the whole diff for what falls between members.

- read T-349 and T-352 and their code and tests whole; the focused tests pass (18 Core, 8 tool). A scratch fuzz of 400 random packs (1 to 3 meshes, flipped UVs, cross-mesh shares, even, keep and fixed density, rotate on and off, sizes 16 to 8192, gutters 0 to 8, an offset `into`) found every one of the 285 packs made inside `into` less the gutter, with the gutter between islands outside a group, bit-identical over two runs. The Core pack is judged correct; every finding is in the tool's text, its counting and its tests. Not checked: the `guide/` pages, scenario-replay, meshes with kept levels.

- read T-351 and T-350 and their code and tests whole (`UvTile`, `UvLayout`, `RenderSystem`, `RenderQueue`, `LabelLayout`, `RenderTool`'s uvs paths, schema and Reference, `TextureSet`, `CheckerTexture`); built and ran `UvTile*`, `CheckerPngTests`, `EditToolDefinitionTests`, `HelpToolTests` and `QuickReference*` (50 passed, GPU-backed `UvTileLookTests` among them). The legend maths, the tile never under the legend, the hatch rule, tint cycling, the single-mesh path, the `image` refusals and the checker rule hold. scenario-uvs, -crate and -shapes were not re-run by this reviewer.

- read the three member files, the milestone, every file in `scenarios/Carve.Scenario.Pack`, both test projects, the three scripts and the brief in full, and the cross-member diffs; built `Carve.PackAcceptance.Tests`, ran `pack-unit` (13 passed, 8 skipped), and built a reference round in scratch to show the report and TEXCOORD checks passing broken copies. scenario-pack and its frame breaks were not run (GPU); they were judged by reading. Sure of the first four and last two; less sure how much the guard-schema gap and the round's mirrored faces weigh.
