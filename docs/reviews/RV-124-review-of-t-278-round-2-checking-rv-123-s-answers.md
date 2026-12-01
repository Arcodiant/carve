---
description: >-
  Review of T-278 round 2: checking RV-123's answers
---
# RV-124 — Review of T-278 round 2: checking RV-123's answers

**Status:** Answered

**Reviews:** T-278

**Round:** 2

**Previous:** RV-123

**Diff:** e2facceb8545cdfd40ca228591d3996bd7c9e6c7 against origin/main

**Reviewer:** Claude (fresh subagent)

<!-- Diff: `<patch-id> against <base>`, the `git patch-id --stable` of `git diff <base>...HEAD`
     with the tracker's docs/ left out (reviews.diff_patch_id computes it). Reviewer: the model
     or agent that reviewed. The reviewer writes one ### per finding under ## Findings, saying
     what was found and where, with an **Outcome:** line left as —; the implementer fills each
     with `fixed`, `skipped: <reason>` or `no change needed: <reason>`, then sets
     **Status:** Answered. Several reviewers in one round write into this one file, each under
     its own `## Findings: <its part>` heading in place of ## Findings; every ### under any of
     them is a finding. See the cairn skill's references/artifacts.md and orchestration.md. -->

## Findings

### CLAUDE.md's rule leaves out one of the checks, and one line is not wrapped
CLAUDE.md:281-285. RV-123's answer says the rule now "names every way `QuickReferenceTests` fails". It names three: no row, row pointers that differ from the description, and a broken link or anchor. It leaves out a fourth, `Each_help_entry_and_topic_is_named_in_the_quick_reference`, which fails when a `HelpTool` entry or topic has no `help {...}` in guide/tools.md. The parenthetical "(so a new `help` entry or topic is added to its tools' rows)" covers this only when some tool's description points to the new entry. Also, line 285 ("is added to its tools' rows), or when a link or anchor ... Its `### As built` says what changed in the docs, or that") runs to about 130 characters, while the rest of the paragraph wraps at 80. This is minor and blocks nothing.

Fix: CLAUDE.md's rule now also names a `help` entry or topic named on no row, and the paragraph is wrapped at 80.

**Outcome:** fixed

## Summary

I checked each of RV-123's seven answers against d1594393. They are true. The As built note now names the split of "From an empty file to a game" and the four edits (guide/scripts.md:3 does open with the new sentence). It also words the bold rule as the schema's `required` plus `render_glb`'s `path`. guide/building.md reads "(the two in the README)" with one final "and", which matches README's two `Tier!=regression` commands. The test is renamed to `Each_guide_cutting_example_works_on_the_input_it_names`. The `open` and `export` rows now name `help {"topic":"warnings"}`. No docs use reference-style links or titled links, so the As built caveat holds. The new tests are not vacuous. Every carve description writes its pointers in the one form `HelpPointer` matches. As a deliberate break I dropped `export`'s warnings pointer, added a stale `help {"tool":"bake"}` to `detach`'s row and changed `#build-and-test` to `#build-and-tst`. The per-row test failed on both rows with a clear message and the link test failed on the anchor. I then reverted with `git checkout`. The slug rule is right for the headings in use. No fenced code line starts with `#`, so no false anchors get in. The filtered Carve.Server (22) and Patina.Server QuickReference (1) tests pass. `Rows`' new tuple return has no caller outside its file, since Patina has its own. Apart from the one CLAUDE.md wording nit above, the fixes broke nothing I could find.
