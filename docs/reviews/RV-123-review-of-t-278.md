---
description: >-
  Review of T-278
---
# RV-123 — Review of T-278

**Status:** Answered

**Reviews:** T-278

**Round:** 1

**Previous:** —

**Diff:** 87ba9ae1d4fa2240f90dcdeb062e2f31e8409e49 against origin/main

**Reviewer:** Claude (fresh subagent)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings: content moved and links

### "As built" understates the edits made to the moved text
docs/tasks/T-278-restructure-the-readme-and-documentation.md ("Tier 3") says only the references that said "above" or "this section" were changed to links. I compared the old README paragraph by paragraph against the pages (whitespace and heading level ignored). Every section is on the right page and nothing is lost. Four edits fall outside that rule, though:
- guide/scripts.md:3 starts with a new sentence ("For the session, carve keeps every call that made an undo step ([From an empty file to a game](modelling.md)).") because "From an empty file to a game" was split into two pages. The split itself is not mentioned as an edit either.
- guide/modelling.md:32 has a `([Scripts](scripts.md))` link that the old text did not have.
- guide/patina/README.md:6: the `.mcp.json` block and "Add it to the same `.mcp.json`, next to carve's entry:" are now one sentence pointing at the README.
- guide/building.md:14: "Those two suites" is now "The two unit suites in the [README](...)". The `scripts/verify.ps1` line at guide/building.md:32-33 was rewritten; that one is declared under "Stale or duplicated".

All four edits are reasonable. The note should say they were made, or a later reader will take the pages as verbatim.

Fix: the As built note now says the section was split in two and lists each of the four edits.

**Outcome:** fixed

### building.md suite list: two "and"s in a row, and "(the two above)" now points off the page
guide/building.md:19-21: "`patina-unit` (...) and `weathering-unit` (...) and `model-script-unit` (...)". `model-script-unit` was added without changing the earlier "and" to a comma. guide/building.md:18: "`core-unit` and `server-unit` (the two above)" was moved as written. The two commands it refers to are now on README.md, not above it on this page. Line 14 does name the README, so the meaning holds, but "(the two in the README)" or "(the two CI runs)" would read properly. The list itself matches tests.json: all 35 suite ids are present, each under the right tier, and the GPU split agrees with `resources`. The claim that `cairn ... verify` no longer runs verify.ps1 matches the cairn contract: with a tests.json, the `.cairn.yml` `verify:` hook is not used.

Fix: guide/building.md reads "(the two in the README)" and the list is joined by commas with one final "and".

**Outcome:** fixed

Links checked and fine: every relative link in README.md and guide/**.md resolves, including `../README.md#install`, `#build-and-test` and `../../README.md#install`, and each points at the intended page. The README facts check out against the code: both servers hold descriptions to 3,686 characters, CI runs the two commands shown, and Carve.slnx exists. The remaining "above"/"below" wording in the pages (dense-meshes.md:20,28; cutting.md:8) refers to text on the same page.

## Findings: quick reference, tests and rules

### The help-pointer test checks one direction only, and not per row
tests/Carve.Server.Tests/QuickReferenceTests.cs:37-45 asserts that each `HelpTool` entry and topic appears somewhere in guide/tools.md. Three things get past it: a pointer on the wrong row; a stale pointer to an entry that does not exist; and a row that leaves out a pointer its tool's description gives. The last one is already in the reference: the served descriptions of `export` and `open` both end with `help {"topic":"warnings"}`, but their rows (guide/tools.md:116-117) name only `help {"tool":...}`. The test passes only because `check`'s row names the warnings topic. A tighter check would compare each row's `help {...}` pointers with the `help {...}` references in that tool's served description, which `tools/list` already returns. That one check would cover all three cases.

Fix: new `Each_row_points_to_the_help_its_tools_description_points_to` compares each row's `help {...}` pointers with its tool's served description; it failed on `open` and `export` as found, and their rows now name `help {"topic":"warnings"}`.

**Outcome:** fixed

### render_glb's `path` is bold but the served schema does not require it
guide/tools.md:60 shows `path` in bold. The served schema has `path` as `["string","null"]`, default null, with no `required` (src/Carve.Server/RenderGlbTool.cs:67 `string? path = null`). A call without it fails at run time through `ToolPaths.Resolve`. So the bold is right in practice, but As built says "required in bold, taken from the served schemas". Either word As built as "required in practice", or make the parameter required in the schema (that is out of scope here). Every other row's bold matches the schema's `required` exactly, and no required argument is left unbolded (I compared the dumped `tools/list` of both servers).

Fix: As built now says bold is the schema's `required` plus `render_glb`'s `path`, required in practice; making it required in the schema is out of scope.

**Outcome:** fixed

### One test name still says README
tests/Carve.Server.Tests/MergeBridgeToolDefinitionTests.cs:137 `Each_README_cutting_example_works_on_the_input_it_names` now reads guide/cutting.md. Commit e82e7f81 renamed the helpers (`GuideExample`) but not this test.

Fix: renamed to `Each_guide_cutting_example_works_on_the_input_it_names`.

**Outcome:** fixed

### The link test does not check `#fragment` anchors
QuickReferenceTests.cs:55 drops everything after `#`. The test also misses reference-style links and inline links that have a title, because of the regex at :62. The three links that have anchors today (guide/building.md:14, guide/modelling.md:3, guide/patina/README.md:6 → `README.md#install` / `#build-and-test`) do resolve. If README's `## Install` or `## Build and test` were renamed, the links would break and the test would not notice. Otherwise the test does real work: its regex matches about 108 links. In a deliberate break, a bad link in tools.md, a removed `detach` row and a removed `help {"tool":"bake"}` each failed their test. I reverted the break.

Fix: the link test now checks each `#anchor` against the target file's headings (GitHub slugs), shown failing on a broken `#instal`; reference-style links are not checked, and the docs use none (noted in As built).

**Outcome:** fixed

### The CLAUDE.md rule names the row but not the help pointer
CLAUDE.md:278-284 says a new tool adds a row to guide/tools.md "or `QuickReferenceTests` fails". The test also fails when a tool gains a `HelpTool` entry or a new topic is added and no `help {...}` pointer for it is added to guide/tools.md. The rule should say so, so that the next person adding a help entry is not surprised by the failure. Everything else matches what was built: the planning rule, the Layout row (CLAUDE.md:155) and the tests.json inputs (`server-unit` has `README.md` + `guide/**`, `patina-unit` has `guide/tools.md`). No other test or script reads README.md or guide/.

Fix: CLAUDE.md's rule now names every way `QuickReferenceTests` fails, the help pointers included.

**Outcome:** fixed

## Summary

Two fresh reviewers: content moved and links (2 findings), quick reference, tests and rules (5 findings). All seven fixed in one commit; nothing blocking was found.
