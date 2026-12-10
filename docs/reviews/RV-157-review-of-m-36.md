---
description: >-
  Review of M-36
---
# RV-157 — Review of M-36

**Status:** Answered

**Reviews:** M-36

**Round:** 1

**Previous:** —

**Diff:** 928b370c686f94893f50b3988acea94061a76a30 against origin/main

**Reviewer:** claude-opus-5-5 (four reviewers: the script language; file format, placement and rerun; export, rendering, scenarios and acceptance; the whole diff)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: the script language (claude-opus-5-5)

### L1. A non-finite number as a part argument crashes the run instead of a `line L:` error — Major

`ScriptInterpreter.Canonical` (src/Carve.Core/Scripts/ScriptInterpreter.cs:108-115) drops a number's raw text. A literal such as `1e400` is accepted by `ScriptReader.Number` and evaluates to `Num(+Infinity, "1e400")`. Once the raw text is dropped, `Write` prints `+Infinity.ToString("R")`, which is `Infinity`, and `Argument` (ScriptInterpreter.cs:182-189) passes that to `JsonDocument.Parse`, which throws `JsonReaderException`. That exception is not a `Failure`, so it escapes `ScriptInterpreter.Run`. D-8 says "No run ends in a crash rather than a `line L:` error". I reproduced it against the M-36 build with a scratch console outside the repo, and all three of these crash with `JsonReaderException: 'I' is an invalid start of a value`:

```
part w(x) {
  t(a: x)
}
place(part: w(1e400))
```

- a default, `part w(x = 1e400)` with `place(part: w())`;
- a param given `1e400` through the run's parameters (`run_script`'s params, a trust boundary), then `place(part: w(v))`.

The same value inside the body (`t(a: x)`) would also crash once the host builds, because the body sees the canonical `Num(inf, null)`.

Fix: in the `PartCall` case of `Eval`, refuse a non-finite number at the call's line, for example `Finite(n.D, pc, ...)` inside `Canonical`, or a check in `Argument` that throws `Fail(at, ...)`. Add a test for each of the three routes.

**Outcome:** fixed

*Answer:* A part argument that is not a finite number (literal, list item, default, or a param such as `1e400`) is refused at the part call's line, `line L: the argument 'x' of 'w' is not a finite number`, instead of escaping the run (`ScriptPartTests.An_argument_the_key_cannot_hold_is_refused_at_the_part_call`; 4920d9ba)

### L2. String arguments in the key go through an encoder the docs don't name, and the encoder loses information — Minor

The arg items of the key are `JsonSerializer.Serialize(s, Compact)` with `JavaScriptEncoder.UnsafeRelaxedJsonEscaping` (ScriptInterpreter.cs:118 and 155-156). Three problems:

- **Not documented exactly.** D-8 says only "a string as its decoded value, re-escaped". It does not say which characters are escaped or how (my probe shows `😀` written as `😀`, while `<&>'` stay literal). The task asks for the exact input to be documented. T-288's *As built* says the length-prefixed form means "the input does not depend on a JSON encoder's escaping", but the arg items still do. The key is persisted (file version 13, T-291's rerun), so a runtime change to the encoder's escaped set would silently change every key that holds such a string.
- **Lossy.** A lone surrogate is replaced: `w("a\ud800b")` reaches the host as `"a�b"`, and so does `w("a\udbffb")`. Two calls with different argument values therefore get one key. The body still sees the original string (`Build` binds `part.Arguments`, not the JSON), so `len(x)` or `x == "\ud800"` can make the geometry differ under an equal key. That breaks "a body is a function of its key".
- **Fix.** Write string arg items with a fixed, documented escaping of your own (escape only `"`, `\` and controls below U+0020, as `\u00XX` lower-case; everything else as raw UTF-8). Refuse lone surrogates in string literals and results, or encode them losslessly. State the rule in D-8.

**Outcome:** fixed

*Answer:* String arguments and object keys use the interpreter's own fixed escaping (`"` and `\` backslashed, below U+0020 as lower-case `\u00xx`, everything else as itself), stated exactly in D-8; a lone surrogate is refused at the part call (`A_string_argument_has_the_keys_fixed_escaping` and the surrogate rows of the L1 test; 4920d9ba)

### L3. Every `place` re-prints and re-hashes the part's whole declaration closure, which the step budget doesn't cover — Minor

`Runner.Place` calls `ScriptPartKey.Key(part.Part, fns, parts, ...)` on every execution (ScriptInterpreter.cs:157). The decl texts are fixed once the part is declared: fns and parts are declared before use and never redeclared. Even so, they are printed again and hashed again for each place, and that work is not counted in steps.

Probe: a part reaching 2,000 small fns (about 170 KB of canonical text), placed 1,000 times by a host that never builds, takes 4.3 s for 5,004 steps. At the same rate, 100,000 placements (about 500,000 steps, inside the 1,000,000 budget) ran past a 300 s timeout. So a script well inside its budget can hold the server for tens of minutes.

A related cost: a chain of N nested parts is O(N²) in printing, because each level re-prints the closure below it. A chain of 8,000 took 8 s before the stack backstop refused it, which is correct.

Fix: memoise the decl prefix per `PartStatement` for the run, either as the concatenated `decl N\n...` bytes or as an incremental SHA-256 state cloned per call, so each place hashes only its args.

**Outcome:** fixed

*Answer:* The declaration half of the key is hashed once per part per run and the hash state cloned for each `place`; key bytes unchanged, the pinned-key test still passes (`A_parts_declarations_are_printed_once_a_run_however_often_it_is_placed`; 4920d9ba)

### L4. `A_body_shares_the_runs_step_budget` would pass without the sharing — Minor

tests/Carve.Core.Tests/Scripts/ScriptPartTests.cs: the body loops `0..2000000`, which passes a 1,000,000 budget on its own. The test therefore still passes if `Build` gave the body a fresh `ScriptSteps`, so it does not hold "Steps and budgets count as now, across bodies".

Fix: split the work so that neither side passes the budget alone and only the sum does. For example, a top-level `for i in 0..300000 { }`, then a body with `for i in 0..300000 { }`, placed once: each loop takes about 600,000 steps (two per pass), about 1,200,000 together. Assert the refusal falls at the body's line.

**Outcome:** fixed

*Answer:* The test runs about 600,000 steps at top level and 600,000 in the body, each alone under the budget and together refused at the body's line; confirmed failing with a per-body count (4920d9ba)

### L5. A body error is lost if `Build` runs after `Place` returns, and the first failure wins over a later success — Nit

`Runner.Place` (ScriptInterpreter.cs:158-179) reads `failed` only once `host.Place` has returned. A host that keeps the `Build` delegate and calls it later (the doc forbids this, but nothing enforces it) gets its body's `Failure` swallowed. A host that calls `Build` twice, once failing and once succeeding, still has the run stopped by the first error.

Fix: set a flag when `Place` returns and have `Build` throw `InvalidOperationException` after it. Also reset `failed = null` at the start of each `Build`, or document that any failed `Build` stops the run.

**Outcome:** fixed

*Answer:* `Build` throws `InvalidOperationException` once `Place` has returned, and a failed `Build` in any call stops the run, as `ScriptPlacement`'s doc now says (`A_build_after_place_returned_throws`; 4920d9ba)

## Findings: file format, placement and rerun (claude-opus-5-5)

### P1. A kept key skips its body's materials, so an unchanged rerun of a `clear()` script fails — Major

`ScriptPlacements.cs:83-99` (`Remember`) reads the record before the script runs. The `recorded` and `RecordedKeys` it fills are not reset when a `clear()` or whole-model `open` restarts the batch (`RunScriptTool.cs:495` resets only `Made/Pass/Placements/Parts/TopLevel`). After the clear, `Place` (`ScriptPlacements.cs:140`) keeps the key and does not run its body. Any `define_material` in that body never runs. Its mesh still names the material, and `Commit`'s `model.With` (`ScriptPlacements.cs:229`) throws.

Proved in a scratch copy, outside the repo, with this script:

```
clear()
part p() {
  define_material(name: "oak", base_colour: "#C8A06E")
  primitive(kind: "box", name: "floor")
  set_material(mesh: "floor", faces: [0], material: "oak")
}
place(part: p(), name: "crate")
```

The first `run_script` succeeds. The second, with the script unchanged, is refused: `line 7: place: name: a face uses the material 'oak', which the model does not define`. A run from `clear` succeeds, so this breaks T-291's invariant. "Starts with clear()" is the whole-model idiom the `run_script` description teaches, and body materials are a supported T-290 feature (`A_body_sees_only_its_own_scratch_model_and_its_material_joins_the_model`). No test reruns a whole-model part script.

The same gap has a quieter form: kept bodies do not repeat the "same name, different definition" refusal (`ScriptPlacements.cs:186-192`). Suppose a top-level `define_material glass` is edited after a run, and a kept body also defines `glass`. The rerun succeeds where a run from `clear` is refused.

Fix: record each kept key's body materials, or read them from the record-time model when keeping. Merge them through the same check as `Build`, and refuse a difference. Simpler: a key whose body defines a material is never kept, as nested keys are not. Add a test that reruns a `clear()` part script.

**Outcome:** fixed

*Answer:* A part whose body calls `define_material` is never kept; its body runs again, so after `clear()` the material is there and the "defined differently" refusal still runs; compared byte for byte with a run from `clear`. Such parts lose the keep speed-up (`RunScriptRerunPartTests.An_unchanged_clear_script_whose_body_defines_a_material_reruns_as_from_clear`; 9400bd95)

### P2. `detach` of a placed owner leaves its placement in the record, so a rerun overwrites the detached mesh silently — Major

`GeneratedRun.Without` (`Generated.cs:83`, used by `DetachTool` through `Model.WithoutRecorded`) drops the mesh but keeps every placement. `Commit`'s ownership check (`ScriptPlacements.cs:214`) then lets the rerun take the part, because `Recorded(...).Placements.Any(p => p.Name == full)` holds. D-8 says "after a detach a rerun that would make that mesh is refused under the ownership rule". Instead the detached mesh is replaced without a lost-edits warning, since it is no longer in `earlier.Meshes`.

Proved in a scratch copy:

1. Place `a = p(1)` and `z = p(2)`.
2. `detach {meshes:["a"]}`.
3. `move` a face of `a`.
4. Rerun.

The rerun succeeds with `rebuilt:["a"]` and no warning, and the hand-made `a` is back to the box.

The reverse case: when every owner mesh of a run is detached, `Without` returns null and the whole run goes, its placements with it. The run's instance and empty parts are then "made by hand". No tool removes an instance or empty part (`delete_mesh` takes meshes only, and `detach` refuses a name that is not a generated mesh). So every later rerun is refused (`'b' was made by hand`) until `undo` or `clear`.

Fix: `Without` drops the placements named by the dropped meshes. Their instances' placements and children either go too, or refuse the detach. Alternatively, the ownership check in `Commit` accepts a record placement only when the record also holds its mesh, or the placement has no mesh. Add a detach-then-rerun test.

**Outcome:** fixed

*Answer:* `detach` of a placed owner (by the tool or inside a run) drops its placement from the record; a run keeps its entry while it holds placements, so no part is stranded; a rerun that places the owner again is refused as made by hand; the owner's instances stay the script's, and a rerun that no longer places the owner makes the next placement of its call the owner. Ruling by Waystone's filter, not the person, for the person to confirm (`A_detached_owner_is_hand_made_and_its_instances_stay_the_scripts`, `A_run_whose_owners_are_all_detached_keeps_its_placements`; 9400bd95)

### P3. A body may `displace` from a `.texgraph`, whose contents the call key does not cover, so a rerun keeps stale geometry — Major

D-8 (line 164) says a part function "does no I/O". `RefusedInBody` (`ScriptPlacements.cs:17-26`) does not refuse `displace` with a `graph` source. The call key (`ScriptPartKey.Key`) covers only declarations and arguments. After the graph file is edited, `Remember` compares the model's mesh with the record's hash, both from the old graph, and keeps the key. The rerun keeps the old displacement, while a run from `clear` gives the new one. That breaks T-291's invariant silently.

This is from reading, not run. The scope list in `help scripts` (`ScriptsTopic.cs:68`) names `displace`'s graph as a file a call reads.

Fix: refuse `displace` with `graph` in a body (the strictest form, matching D-8), or never keep a key whose body read a file.

**Outcome:** fixed

*Answer:* A body is refused, naming the line, when it reads a file: a `define_material` `*_texture` (PNG or graph) or a `displace` `source.graph`; every served tool taking a path was checked, the rest already refused in a body or script; checked as the script runs, since arguments may be expressions; refusal lists in `help scripts` and `guide/scripts.md` updated (`A_body_may_not_read_a_file`; 9400bd95)

### P4. A script run twice in one run makes its second pass an instance of a placement only the first pass made, then refuses — Minor

`owners` (`ScriptPlacements.cs:44`) is shared by the whole run, and `Commit` (`:222`) uses an owner whenever `model.Find(owner)` still holds. That is true for an owner from an earlier pass of the same script, which `Finish` then drops (RV-114 W1: "a script run twice keeps what its last run made").

Proved in a scratch copy:

- `inner.carvescript` places `a = p()` only when `n == 2`, then places `b = p()`.
- `outer.carvescript` runs inner with `n: 2`, then with `n: 1`.

On its first run, outer is refused: `the rerun would remove 'a', which it did not make again, but the part 'b' points at it`. Running only the last pass would have made `b` the owner.

Fix: take an owner only if it was placed in the current pass of some frame, for example still in a frame's `Placements`.

**Outcome:** fixed

*Answer:* A placement is an instance only of an owner placed in the current pass of some script (`A_script_run_twice_owns_by_its_last_pass`, compared with a run from `clear`; 9400bd95)

### P5. Commit moves a re-placed part to the end, so an unchanged rerun reorders it past hand-made meshes and parts — Minor

`Commit` (`ScriptPlacements.cs:212-216, 229, 239`) removes a same-named part and mesh and appends them. `Model.With` and `WithPart` would replace them in place. `Model.Reordered` (`Model.cs:335`) only permutes the names in `order` among the slots they now hold.

In a non-whole-model script with a hand-made mesh `h` after a placement `a` (model `[a, h]`), an unchanged rerun gives `[h, a]`. The meshes, the parts and the export's node order all change, and the file's bytes change on a no-op rerun. M-35's plain meshes are replaced in place (`Model.With`, `Model.cs:202-204`) and keep their slot. The byte-equality tests all use scripts that own the whole model, so they cannot see this.

Fix: replace in place when the name exists. This needs a way to swap an owner for an instance without the `instance_of`-change refusal: an internal `WithPart` overload, or remove and re-insert at the old index.

**Outcome:** fixed

*Answer:* A part placed again keeps its old slot among the meshes and parts (`Model.InSlotsOf`) (`A_rerun_keeps_a_placement_where_it_stood_before_a_hand_made_mesh`; 9400bd95)

### P6. Material order after a rerun differs from a run from clear; noted in As built, but not taken to the person — Minor

Take a body edited to define a new material while a top-level `define_material` follows its `place`. A run from `clear` orders the materials `[m1, m2(body), m3]`; the rerun gives `[m1, m3, m2]`, because `Reordered` leaves `_materials` alone and `Build` appends (`ScriptPlacements.cs:186-189`). A placement removed from the script also leaves its body's material in the model, which a run from `clear` would not have.

T-291's As built records the first case as "Not settled, left as is (M-35 behaviour)". T-291's Notes say "Any case where they would differ goes back to the person, not landed". This needs the person's ruling, or `Reordered` extended to materials by first definition.

**Outcome:** fixed

*Answer:* `Model.Reordered` orders materials as a run from `clear` would first define them, body materials included. One case stays as M-35 left it and is documented: in a script without `clear()`, a material the script no longer defines stays (`A_material_added_between_others_takes_the_order_a_run_from_clear_gives`; 9400bd95)

## Findings: export, rendering, scenarios and acceptance (claude-opus-5-5)

### E1. The shutters' "differ" assertion can never fail — Minor

`tests/Carve.PartsFunctionsAcceptance.Tests/PartsFunctionsAcceptanceTests.cs:96`: `Assert.True(!Covers(left, right), "... the same shape, not mirror images")`. `left` and `right` are both world-space vertex lists. shutter_left sits at x 1.0..1.6 and shutter_right at x 4.4..5.0, so no left vertex can ever be within 1 mm of a right vertex. `Covers(left, right)` is therefore always false, and the assertion always passes, whatever the shapes are. This is the M-43 pattern: a guard that cannot fail.

Failing input it misses: an agent makes each shutter symmetric about its own centre, for example a latch on both edges. Then the mirrored left equals the right, the latch-corner check on the left passes, and the shutters are translated copies, yet this assertion still passes. The `shutters-copied` negative is caught only by the line above (the mirror-cover check), never by this one.

Fix: compare shapes in each shutter's own frame, e.g. `!Covers(left.Select(v => v + new Vector3(3.4f, 0, 0)).ToList(), right)`. Or drop the assertion and the claim. Add a negative (a symmetric shutter) that only this check catches.

**Outcome:** fixed

*Answer:* `shutter_left` must be handed: it is reflected about its own centre and fails if that equals it, since only a handed shutter tells a mirror pair from translated copies; new negative `shutters-symmetric` (a latch on both edges) is caught by this check alone (`The_shutters_are_mirror_images_in_world_space_with_no_negative_scale`; negatives 14 of 14; c8c3867f)

### E2. `scenario-room`'s inputs miss three linked source files — Minor

`tests.json:776` onwards. `Carve.Scenario.Room.csproj` compiles `../Carve.Scenario.Shapes/ShapesChecks.cs`, `../Carve.Scenario.Shapes/ShapesPlan.cs` and `../Carve.Scenario.Crate/CheckerColours.cs` as links. The suite's `inputs` list none of them. The suite does list every other linked file explicitly (`ShedChecks.cs`, `CutsGeometry.cs`, `ColourRule.cs`, `ComparisonPng.cs`, ...), and that is the convention `scenario-cuts` and `server-unit` follow, because `dotnet-closure` does not see `Compile Include` links.

So an edit to the frame rules (`ShapesChecks`: `Look`, `Present`, `Holds`, `CheckerSample`) or to the checker hues does not invalidate a cached `scenario-room` pass.

Fix: add the three paths to the suite's `inputs`.

**Outcome:** fixed

*Answer:* `scenario-room`'s inputs in `tests.json` list `CheckerColours.cs`, `ShapesChecks.cs` and `ShapesPlan.cs` (c8c3867f)

### E3. A merged static part's `uv_offset` in a tree export is untested — Minor

`src/Carve.Server/GlbParts.cs:106`: `Drawn(part)` shifts every part's geometry by its own `uv_offset` before it is folded into a kept or moving node, or into the root. As built says this is so that "a merged export agrees with `render`".

No test reaches that path:
- `GlbPartsTests.Instances_with_equal_offsets_share_a_mesh...` runs in scene mode, where nothing merges and every node takes the shared-mesh branch at line 153.
- `RoomLoadTests` and the rover checks also use scene mode, or have no offsets.

If `Shifted` is dropped from `Drawn`, every test still passes.

Concrete input: a `keep` part `Floor` with two static children, instances of `Tile` with `uv_offset` [0.5, 0], exported in the default mode. The children are merged into `Floor`'s mesh, and their TEXCOORD_0 should be shifted by 0.5.

Fix: add that case to `GlbPartsTests`, asserting the shifted UVs in the node's mesh. A sibling with no offset in the same mesh should keep its UVs.

**Outcome:** fixed

*Answer:* `GlbPartsTests.A_static_child_merged_into_a_kept_part_has_its_own_uv_offset_applied_and_a_sibling_without_one_keeps_its_uvs`; not run with the shift removed (c8c3867f)

### E4. The `KHR_texture_transform` probe cannot see the likely form of support — Minor

`tests/Carve.Server.Tests/TextureTransformProbeTests.cs`. The doc says the test "fails if a later engine does honour it", but it only checks that vertex TEXCOORD_0 comes back unshifted. A loader honours the extension by carrying the offset on the material or texture for the shader, not by rewriting vertex UVs. A later Empyrean that adds such a field would leave this test green, and the engine-need-9 interim would stand unnoticed.

Today's conclusion does hold. In 0.129.0, `ParsedMaterial`'s constructor and `ParsedTexture(string, byte[])` carry no transform, and `Empyrean.Geometry.xml` never mentions KHR.

Fix (either):
- Also assert, by reflection, that `ParsedMaterial` and `ParsedTexture` expose no member whose name contains `Transform`, `Offset` or `Uv`. That fails on the API change that would matter.
- Or narrow the doc's claim to vertex UVs.

**Outcome:** fixed

*Answer:* The probe also checks by reflection that `ParsedMaterial` and `ParsedTexture` have no member or constructor parameter naming a transform, offset or UV, so an engine that gains one fails it; at 0.129.0 neither has anywhere to read one, as the test's comment says; the reflection check was not run against a type that has such a member (c8c3867f)

### E5. Scene mode can write two nodes with one name (the file's root and a part) — Minor

`src/Carve.Server/GlbParts.cs:135` names the root node after the file stem, and scene mode then adds every part as a node under its own name, with no check for a clash. The stone room's top part is `room`, so `export {"path":"room.glb","mode":"scene"}` writes a root `room` with a child `room`. A model's top part named after the model, exported under that name, is the natural case.

`ModelParseOptions(SplitParts)` and the game address parts by name, and this repo's own `RoomLoadTests` index nodes with `ToDictionary(p => p.Name)`, which throws on a duplicate. The default tree mode has the same latent clash for a moving part, but scene mode makes it reachable for every model.

Fix: refuse a scene export whose stem equals a part name, naming both and suggesting another file name. Or warn. Add a test either way.

**Outcome:** fixed

*Answer:* `GlbParts.Plan` refuses, in every mode, a part whose node name equals the file stem, naming the part and the fixes, and `export` writes nothing; one sentence in `guide/modelling.md` (`GlbPartsTests.A_scene_export_whose_file_name_is_a_part_name_is_refused_naming_both_and_the_fixes`, `ExportPartsToolTests.A_scene_export_named_after_one_of_its_parts_is_refused_and_writes_nothing`; c8c3867f)

### E6. The guard fact's `floor_` pattern cannot match, and the round's numbers are not guarded — Nit

`tests/Carve.PartsFunctionsAcceptance.Tests/ReferenceRound.cs:137`: in `\b(...|floor_|...)\b`, the trailing `\b` after `_`, which is a word character, needs a non-word character next. So `floor_0` or `floor_tile` never match, and the alternative matches only a bare `floor_` followed by punctuation.

T-296's Notes also ask that help texts not name "the round's numbers" (1.25 pitch, x = 3.0 mirror plane, 0.25 / 0.30 depth). Nothing checks that.

Fix: use `floor_\w*`, or drop the alternative. Either add a short list of the brief's distinctive numbers (e.g. `1\.25`) or record that numbers are left unguarded.

**Outcome:** fixed

*Answer:* The guard matches `floor_\w*` and the round's 1.25 and 0.30; 0.25 and 3.0 stay unguarded as too common in help examples, as a comment says (`The_guard_matches_a_planted_text`; the help-text guard still passes; c8c3867f)

### E7. `RoomSpec`'s break list names three of the six breaks — Nit

`scenarios/Carve.Scenario.Room/RoomSpec.cs:9` says `CARVE_ROOM_BREAK` takes `beam-not-instanced`, `tile-offset-ignored` and `glass-misnamed`. `FramesStage.cs:13` separately adds `mirror`, `uv-offset-ignored` and `niche-outward`.

I checked the reported mismatch, and it is not one. These are two separate, near-synonymous breaks, and both are implemented and both fail:
- `tile-offset-ignored` damages the `get_parts` prediction in `RoomSpec`.
- `uv-offset-ignored` damages the floor checker's pixel prediction at `FramesStage.cs:75`.

`CLAUDE.md`'s Room row lists all six. Each file's summary reads as the whole list, though, and the names invite the mix-up the refactor pass saw.

Fix: in `RoomSpec`'s comment, say these are the tree's breaks and point to `FramesStage` for the frame breaks. Or rename one (e.g. `tile-offset-unset`).

**Outcome:** fixed

*Answer:* `RoomSpec`'s comment says six breaks in all, lists the tree's three and points to `FramesStage` for the other three (c8c3867f)

## Findings: the whole diff (claude-opus-5-5)

### W1. `part` reserved also as a field name: `r.part` on define_part's own result is refused, and nothing else can read it — Minor

T-288 added `part` to `ScriptReader.Reserved` (src/Carve.Core/Scripts/ScriptReader.cs:15). `Postfix` refuses any reserved word after `.` (ScriptReader.cs:769-770: "'part' is a reserved word, not a field name"). `define_part` returns `{created, part}` (src/Carve.Server/PartTools.cs, "Returns JSON {created, part}"), and `define_part` may be a script statement. So `let r = define_part(part: "Mast", moves: true)` followed by `let n = r.part.name` read before M-36 and is refused now. There is no other way to reach the field, because `IndexExpression` indexes only lists (ScriptInterpreter.cs:355, "only a list is indexed"). The retrospective records that "an existing script that used `part` as a name is now refused", but not that a tool result's `part` field can no longer be read at all. The changelog (docs/changelog/UNRELEASED.md) says nothing about the change for existing users.
Fix: let a reserved word name a field after `.`, the way ScriptReader.cs:645 already lets one name an argument (`x.part` cannot be read any other way). Add a test that reads `r.part.name` after a `define_part`. Add a changelog line saying `part` is now reserved.

**Outcome:** fixed

*Answer:* `part` stays reserved as a name but is accepted as a field name after `.`, so `r.part` reads again; the reserved word is in the changelog (`Part_names_a_field_after_a_dot_and_is_still_no_name`; 4920d9ba)

### W2. Guide and `help scripts` promise a rerun byte-equal to a run from `clear` without condition; the retrospective records a case where it is not — Minor

guide/scripts.md ("Whatever was kept, the model is byte for byte what the same script makes from `clear`") and ScriptsTopic.cs ("Either way the model is byte for byte the same script's run from clear") both state it without condition. The retrospective's *Known and left* says `Model.Reordered` does not restore material order (src/Carve.Core/Model.cs:321-334 reorders meshes and parts only). Failing input: a script defining materials `a` then `c`; run it; edit it to define `b` between them; rerun and save. The materials come out `a, c, b`, while a run from `clear` gives `a, b, c`, so the files differ. An agent told the run is byte-equal will trust a diff that is not.
Fix: either reorder `_materials` in `Reordered` too (the simpler and complete fix: the order list is already collected), or qualify both texts ("except a material added between others, which keeps its place").

**Outcome:** fixed

*Answer:* With P6, the guide and `help scripts` promise byte-equality including material order, except a hand-made mesh and the no-`clear()` material case (same test, first half; 9400bd95)

### W3. D-8's *Mirrored placement* and *Shared UVs against anchored UVs* are still Open, with a stale working assumption — Minor

The planning section says the mirror ruling "settles D-8's *Mirrored placement*" and the uv_offset ruling "settles D-8's *Shared UVs against anchored UVs* for M-36". docs/design/D-8-scripts-the-call-journal-and-atomic-edits.md:198-225 still marks both `Certainty: Open`. The second still gives "Working assumption: per part" (a world-anchored part is never an instance), which is the opposite of what was built: instances share one mesh and each placement carries a `uv_offset`. The M-36 diff to D-8 adds only the grammar, part functions and call key.
Fix: mark both Settled, recording the rulings (refused, naming the fix in the refusal; a per-placement `uv_offset`, with an offset instance getting its own glTF mesh until engine need 9), each with its `Enforced by` line.

**Outcome:** fixed

*Answer:* D-8's *Mirrored placement* and *Shared UVs against anchored UVs* are Settled · Rule with M-36's planning rulings, the turned-down options under `Rejected:` and the holding tests under `Enforced by:` (4920d9ba)

### W4. export's help entry does not document the result-line wording T-292 added, or that `keep` does nothing on a skinned export — Minor

GlbParts.Describe (src/Carve.Server/GlbParts.cs, end) now writes "', <n> nodes: '<file>' and the kept part(s) ...'" when some kept part does not move, and "... and a node for each part" in scene mode. ExportTool.Reference's "Returns one line" sentence (ExportTool.cs, about line 68) still documents only "and the moving part(s) '<part>'". The Reference's skinned sentence says "moves has no effect there, and export warns, naming the moving parts". T-292's As built says `keep` likewise does nothing on a skinned export, with no warning, and the text does not mention `keep`. An agent who sets `keep` on a character's part gets no node and no word about it.
Fix: add the two result-line variants to the Returns sentence. Add "keep has no effect there either, with no warning" to the skinned sentence, or make it warn as `moves` does.

**Outcome:** fixed

*Answer:* `export`'s help entry documents the "kept part(s)" and "a node for each part" result wordings, and that `keep` does nothing on a skinned export, with no warning (c8c3867f)

### W5. D-1's engine need 9 still says T-292 "confirms it", not what the probe found — Nit

docs/design/D-1 (section "Engine needs", row 9, line 223) still reads "Found from the docs ... not by a probe; T-292 confirms it with a file that carries the extension". T-292's probe (tests/Carve.Server.Tests/TextureTransformProbeTests.cs) ran, and the retrospective says it confirmed that the loader ignores `KHR_texture_transform`. The row was not updated to say so.
Fix: change the row's last sentence to the probe's finding and name the test.

**Outcome:** fixed

*Answer:* D-1's engine need 9 says the probe ran (`TextureTransformProbeTests`, T-292, M-36) and the need stands (c8c3867f)

### W6. export's pointer sentence and help entry do not name scene mode — Nit

The Reference holds scene mode in full (ExportTool.cs:71). But the description's `More: help {"tool":"export"} gives ... the piece and clips modes ...` (ExportTool.cs:33) and HelpTool's entry ("piece and clips modes", HelpTool.cs:24) still list only piece and clips. An agent reading the index cannot tell that the scene detail is there.
Fix: "the piece, clips and scene modes" in both.

**Outcome:** fixed

*Answer:* The description's "More:" pointer and the help entry say "piece, clips and scene modes"; `HelpToolTests` holds the cap (c8c3867f)

### W7. The run_script description lost what was trimmed from it, and now reads as if a `source` resolves against a folder it does not have — Nit

To make room for `place` and the parts and rebuilt/kept fields, src/Carve.Server/RunScriptTool.cs dropped two pieces of text. One is the list of file arguments ("open's path, define_target's file, ..."). The other is that `path` is relative to carve's working directory and a `source`'s files are too. What remains, "A relative file argument in a statement resolves against the script's folder", is wrong for `source`, which has no folder. `help scripts` still says it right ("with carve's working directory as its folder"), so nothing an agent needs is gone from the docs.
Fix: "...against the script's folder (a source's: carve's working directory)".

**Outcome:** fixed

*Answer:* The description says a path "resolves against the script's folder (a source's: carve's working directory)", within 3,686 characters (assertion in `RunScriptToolTests.The_worked_example_runs_as_written_and_answers_what_it_quotes`; 9400bd95)

### W8. B-23's bug file is on the milestone branch — Nit

241818b6 adds docs/bugs/B-23-... about the refine timing test, which fails the same on `main` and touches no M-36 code. It is tracker bookkeeping and harmless, but it is not part of M-36's work. It lands on `main` through this merge rather than on its own.
Fix: none needed if filing it here is intended; otherwise move it to `main` directly.

**Outcome:** no change needed: B-23 was filed on the milestone branch on purpose

*Answer:* B-23 was filed on the milestone branch on purpose, by Waystone's filter's ruling at the go, and lands with M-36 as an off-milestone bug; `cairn lint` is clean with it there

## Summary

Four reviewers, all claude-opus-5-5, in parallel, at `241818b6` (after the rebase onto main and the refactor pass). The diff (86 files, about 5,900 lines) was split by area, since the members build one stack: the Core script language (T-288); the file format, placement and rerun (T-289, T-290, T-291); the export, rendering, scenarios and acceptance kit (T-292 to T-296); and one pass over the whole diff for interfaces between members, the docs and the refactor commits. The cairn core rubric was applied; the project has none of its own.

- I read the T-288 diff to ScriptReader, ScriptInterpreter, ScriptPartKey, ScriptHost and ScriptSyntax, the ScriptPartTests, and D-8's new language text, against T-288's spec and M-36's planning decisions. I checked where part values may go (let, assign, operators, tool and fn arguments, nested scopes), self-placement, defaults, `place` detection and refusal positions, the key's canonical printer (injectivity, reached fns and parts, defaults, comments and whitespace) and its argument canonicalisation, and steps and failures across nested bodies. I proved the Infinity crash, the encoder's lossy handling of lone surrogates, the cost of recomputing the key, and the stack backstop on deep part chains with a scratch console outside the repo against the M-36 build.

- I read the M-36 diff of Part, Model (Combine and Reordered), Generated, CarveFile (v13 write and read and the key refusals), MeshUvs, ModelStore.Swap, PartTools, ScriptPlacements and RunScriptTool, the T-289/290/291 specs, D-8's rerun rules and RunScriptRerunPartTests. The file version choice, the bit-exact uv_offset, pre-13 refusal of the new keys, the finite checks (tool, file, place), the negative-scale and in-body refusals, the face budget and the store-lock thread safety look right. P1, P2 and P4 were proved by probe tests in a scratch copy outside the repo (since deleted); P3 and P5 are from reading.

- I read GlbParts/ExportTool/RenderPump's diff and tests (GlbPartsTests, ExportPartsToolTests, RenderPumpTests, TextureTransformProbeTests, PartUvOffsetRenderTests), the whole Room scenario, the Parts/Shed/Cuts changes, RoomLoad/PartsLoad tests, the T-296 kit (prepare and negatives scripts, prompts, reference script, ReferenceRound and the acceptance checks) and tests.json. Checked: zero offsets keep the old objects and keys, so default-mode bytes are unchanged; scene mode's local TRS (the owner is the parent, so nothing folds); the skin and morph refusals write nothing; the RenderPump fix and that its test fails without it; each Room break against the check it damages (all six land); the reference numbers against the brief; the --tools and --model pin; the path check; and the suites' inputs. No Blocker or Major found; the room's probes read get_mesh geometry but place it by RoomSpec and test pixels by an independent ray cast.

- I read the whole diff against origin/main, the milestone spec, its decisions and retrospective, the shared interfaces (IScriptHost.Place/ScriptPlacement into ScriptPlacements; GeneratedPlacement as written by T-290 and read by T-291's Remember; Part.Keep/UvOffset in Model.Combine, CarveFile, GlbParts and get_parts), the guide pages, tool descriptions, help entries and topics, D-8, D-1 and CLAUDE.md, and the refactor pass's three code commits. Every planning decision checked is built (keep and uv_offset on place, a negative scale refused with the fix named, instances sharing one glTF mesh with offset instances split off, rerun keys read back from the file's record). The refactor commits change no behaviour, error text or call key (the Describe they call is the same MeshToolSupport one, and the key printer's joins give the same text). The findings are where docs or design records disagree with the code, plus one side effect of the new reserved word.

