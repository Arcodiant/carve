---
description: >-
  Review the dense 564-line README and split the docs into a short README, a tool quick reference, and detailed specs
---
# T-278 — Restructure the README and documentation

**Status:** In Progress

**Pri:** P2

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

## Goal

The README has become a 564-line wall covering setup, build, a modelling
walkthrough, every feature area (cutting, UVs, materials, baking, characters,
morph targets) and all of patina. It is hard to skim. And no one place gives a
quick reference for the tools: you get either the short tool descriptions or the
long `help` entries and README sections. Restructure the docs into tiers so a
reader can find the level of detail they need:

1. **README**: what carve and patina are, how to install them (`.mcp.json`,
   .NET 10, Vulkan), build and test, and links to everything below. Short
   enough to read in one sitting.
2. **Tool quick reference**: one table or list per server (carve, patina)
   giving each tool with its one-line purpose and key arguments, grouped by
   area (shape, cut, select, UVs, materials, rigging, export, …). It should
   point to the detailed page and to `help {"tool":…}` where one exists.
3. **Guides / detailed specs**: the current narrative sections ("From an empty
   file to a game", Dense meshes, Cutting, Parts, UVs, Materials, Baked maps,
   Characters, Morph targets, patina nodes, outputs, swatch, check, samples,
   limits), each moved into its own page under a user-facing docs folder.

## Scope

- Review the current README section by section. Decide where each part goes,
  and flag anything stale or duplicated in the tool descriptions or `help`
  entries.
- Choose a home for user docs that is separate from the tracker. `docs/` and
  `mkdocs.yml` currently serve the cairn tracker site. Decide whether user docs
  get their own folder (e.g. `guide/`) or a section of that site, and record
  the choice in Notes.
- Write the quick reference. Check it against the real tool list so it does not
  drift: carve `help {}` lists the entries, and both servers' registered tools
  are the source of truth.
- Slim the README to the tier-1 content and fix the links that pointed into it,
  including CONTRIBUTING, CLAUDE.md, the tool descriptions and the `help` text.
- Out of scope: rewriting tool descriptions or `help` content beyond fixing
  links and stale facts.

## Notes

- Current README outline: Use, Build and test, From an empty file to a game,
  Asking the mesh, Dense meshes, Cutting, Several meshes/colours/smooth
  surfaces, Parts and levels, UVs, Materials and textures, Baked maps,
  Characters, Morph targets, patina (Nodes, Outputs and export, Exposed
  parameters, swatch, check, Samples, Worked example, What is slow or
  bounded), License.
- Consider a test or lint that fails when a registered tool is missing from the
  quick reference, so the reference stays complete.

### As built

**Where the docs live (the Scope's open choice).** User docs are a top-level
`guide/` folder beside `README.md`, not a section of the tracker's mkdocs site:
`mkdocs.yml` serves `docs/` only, so the tracker site is unchanged, and the
guide reads as plain markdown on GitHub and in an editor. Putting it in the site
later is one `nav` change, not a move.

**Tier 1, `README.md`** (564 lines to about 75): what carve and patina are, the
`.mcp.json` entry for both servers, .NET 10 and Vulkan, the `help` tool in one
paragraph, the two CI test commands, and links to the guide and the quick
reference.

**Tier 2, `guide/tools.md`**: every tool of both servers, one table row each,
grouped by area (carve: making meshes, editing, cutting, asking and looking,
groups/colours/shading, UVs, materials and bakes, parts, characters and morph
targets, files and scripts; patina: one table), with its purpose, key arguments
(required in bold: the served schemas' `required`, and `render_glb`'s `path`,
which its schema leaves optional but a call fails without; `mesh` and
`verbosity` said once), the guide page and the `help {...}` entry or topic where there is one.

**Tier 3, the pages**: each README section moved as written (headings raised a
level) to `guide/building.md`, `modelling.md`, `scripts.md`,
`asking-the-mesh.md`, `dense-meshes.md`, `cutting.md`,
`meshes-colours-and-surfaces.md`, `parts.md`, `uvs.md`, `materials.md`,
`baking.md`, `characters.md`, `morph-targets.md`, and `guide/patina/README.md`
(the overview, with a page list), `nodes.md`, `outputs.md`,
`parameters-and-nested-graphs.md`, `swatch.md`, `check.md`, `samples.md`,
`worked-example.md`, `limits.md`; `guide/README.md` is the index. "From an
empty file to a game" was split in two, `modelling.md` and `scripts.md` (which
gained an opening sentence to say what "that list" is). The other edits to the
moved text: the references that said "above" or "this section" became links,
`modelling.md` links to the Scripts page, patina's page points at the README's
`.mcp.json` block in place of its own copy, and `building.md` names the README
for the two CI suites.

**Tests.** `QuickReferenceTests` (unit): in `tests/Carve.Server.Tests`, the carve
tables name every tool `tools/list` serves, once, and no other; each row's
`help {...}` pointers are exactly those in its tool's served description; every
`HelpTool` entry and topic is named in the reference; every relative link in
`README.md` and `guide/**.md` reaches a file, and its `#anchor` a heading there
(GitHub's slug: lower case, punctuation dropped, spaces as hyphens). Reference-
style links are not checked; the docs use none. In
`tests/Patina.Server.Tests`, the same for patina's table. The three tests that
read README sections now read the pages: `MergeBridgeToolTests` and
`MergeBridgeToolDefinitionTests` the cutting examples in `guide/cutting.md`,
`RunScriptToolTests` the worked call in `guide/scripts.md`. `tests.json`:
`server-unit` gains `guide/**`, `patina-unit` `guide/tools.md`.

**Links fixed.** No `CONTRIBUTING` exists, and no tool description or `help`
text points into the README (searched `src/`), so nothing there changed.
`CLAUDE.md`: the planning rule and the working rule now name the user docs
(`README.md` and `guide/`), saying a new tool adds its row to `guide/tools.md`;
the Layout table has a `README.md`, `guide/` row. D-1's mention of "the README's
`.mcp.json` entry" is still true.

**Stale or duplicated, found in the review.**
- Fixed: the suite list missed `model-script-unit`, `scenario-shapes`,
  `scenario-stairs` and `scenario-replay`; it said `scripts/verify.ps1` was the
  run, which the gate no longer uses (now in `guide/building.md`).
- Fixed: the README's `help` paragraph listed the entries by hand (eleven), a
  copy of `help {}` that would drift; it now points at `help {}`.
- Left, flagged: `guide/dense-meshes.md`'s two lists of the tools that take
  `verbosity` repeat what each tool's schema says and will drift; its budget
  table's "Planning (`main`)" column is a historical measurement. The patina
  overview's list of `edit_graph` operations repeats that tool's description.
  Rewriting these is outside this task.

**Not verified.** The guide is not rendered anywhere but GitHub-flavoured
markdown; no mkdocs build includes it. The pages' prose was moved, not
re-checked against the tools' current behaviour beyond the tests above.
