---
description: >-
  RV-191's findings: export's overlap warning reason and check's description
---
# B-54 — RV-191's findings: export's overlap warning reason and check's description

**Status:** In Progress

**Severity:** Minor

**Milestone:** M-12

**Verify:** lods-unit, server-unit

## Symptom

RV-191 (round 2 of the M-12 review) found these in B-52's wording. Each finding's text, with file and line, is in
docs/reviews/RV-191-review-of-m-12-round-2-checking-rv-189-s-answers.md.

- *The widened overlap warning still gives "a game that moves a part" as the cause, for parts nothing moves* (Minor):
  src/Carve.Server/ExportTool.cs:357, export's description at ExportTool.cs:59, guide/parts.md:55.
- *check's served description does not list the new inward warning, and still defines "not convex" by the one-sided
  rule* (Minor): src/Carve.Server/CheckTool.cs:19 and :60. The docs reviewer's Nit (`help {"tool":"check"}` does not name
  it) is the same gap.

## Cause

## Fix

- The overlap warning, export's description and guide/parts.md:55 say the levels overlap under a ModelParts load
  whether or not the part moves (D-1's engine need 14), not only when a game moves it. Check whether a ModelParts load
  also splits the root node's own `_LODn` levels; if it does, the warning names it too.
- check's description names the inward warning (LodTools.cs:61's text) and defines "not convex" as not convex in
  either winding, matching Hull.Convex and guide/parts.md:54.
- Tests that pin the old text move with it; description budgets hold.

## Verified by

- Overlap warning (RV-191 finding 1), on claude-sonnet-5-5: the warning, export's description and guide/parts.md now say a ModelParts load draws the levels at once whether or not a game moves the part (engine need 14), and name the root's own levels. Held by ExportLodToolTests (both warning assertions moved with the text). The root's levels: read in the engine source (Empyrean.Geometry GltfModelParser.Parts.cs PlanParts keeps every node with a mesh, so the root's `_LODn` children are split as parts too). The warning's scope is unchanged (it still fires only when a part has a node of its own); not checked: a real ModelParts load of a root-only chain, and whether a root that holds no geometry has levels.
- check's description (RV-191 finding 2 and the docs Nit), on claude-sonnet-5-5: names the inward warning, and defines "not convex" as not convex in either winding. No test pins the description text beyond its budget (server-unit passes); not checked: the served `help` output by eye.
