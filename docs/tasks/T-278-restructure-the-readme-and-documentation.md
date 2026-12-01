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
