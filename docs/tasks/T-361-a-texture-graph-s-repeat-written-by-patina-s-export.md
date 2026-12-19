---
description: >-
  A .texgraph states its physical size as a top-level repeat (format version 3), patina's define_graph, get_graph and export carry it, and export writes material.json beside the PNGs
---
# T-361 — A texture graph's repeat, written by patina's export

**Status:** Open

**Pri:** P1

**Milestone:** M-37

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** patina-unit, scenario-patina, scenario-patina-library-1, scenario-patina-library-2

## Goal

A texture graph says how many metres one repeat of it covers. It is metadata on the graph, not a parameter: no texel
changes. patina's `export` writes it beside the PNGs in `material.json`, which T-363's `define_material from` reads.

## Scope

- **Format.** `.texgraph` gains a top-level `repeat`, `[u, v]` metres, each finite and > 0, written after `seed` (before
  `parameters` and `nodes`) and **only when set**, in **format version 3**, through `TexGraphFormat`'s field mechanism
  (the lowest version that holds the graph; a graph without it writes as before, byte for byte). Read: versions 1 to 3;
  `repeat` in a version 1 or 2 file is refused as an unknown key, as other fields are. A nested graph's (`graph` node's)
  own `repeat` is read and ignored: only the top-level graph's counts.
- **Tools.** `define_graph` takes `repeat` (a number or `[u, v]`); `edit_graph` can set or clear it (follow how it sets
  other top-level fields; if it sets none, add the smallest op that fits its existing shape); `get_graph` and `open`
  report it (`[u, v]` or null). `swatch` is unchanged.
- **export.** Writes `<folder>/material.json` beside the PNGs on every export: `{"repeat": [u, v] or null, "slots":
  {"base_colour_texture": "base_colour.png", ...}}`, the slots being exactly those its result already names (base_colour,
  normal, roughness as `metallic_roughness_texture`, occlusion), for the outputs written in this call. Fixed key order,
  LF, invariant culture, the same bytes every time. The result lists it among the files (`replaced` as for a PNG).
  Write the format in the export description's `Reference` (help/nodes, whichever patina's export uses) and in
  `guide/patina/outputs.md`; `define_material from` (T-363) is its reader.
- **Samples.** `samples/graphs/old-wall.texgraph` gets repeat 1.2 and `samples/graphs/planks.texgraph` repeat 0.8 (the
  stone corner's numbers, agreed). Their PNGs do not change. `tools/Patina.SampleGraphs` writes `material.json` into
  each sample folder as export does; commit them. Every test that compares a sample's text or folder listing is found by
  search first and updated only for these two files and the new json.
- **Descriptions.** patina's are held at 3,686 by `NodeToolTests`; measure `define_graph`'s and `export`'s before adding
  and move text to their reference if needed.
- **Tests.** Round trip at 3, old files unchanged, refusals by name, nested repeat ignored, the json's bytes for a graph
  with and without repeat, and export's listing. `scenario-patina`'s export stages read folder contents: run all three
  patina scenario suites.
- **Docs.** `guide/patina/outputs.md` (material.json), `guide/patina/samples.md` (the two repeats), the D-7 entry below.

## Notes

- Decided at planning (the person, 2026-12-18): a physical size is **metadata on the graph, not a parameter**, so D-7's
  rule that every parameter is relative to the image stands. Add a short decision to D-7 recording that reading
  (Certainty Settled, Strictness Rule), with M-37 as where it was settled.
- Decided: a graph slot (M-29) gets its repeat live from its graph (T-363 reads it); export carries it to a folder.
- Files: Patina.Graphs, Patina.Server, the patina tests, two sample graphs and their folders, the patina guide, D-7.
  It touches no carve file, so it runs beside T-360.
- This task decides two formats others read (`repeat` in .texgraph and `material.json`): design-weight.
- Stop and ask: any committed PNG changes; a check would need loosening.
- Write down in As built: material.json's exact shape and an example, the field's key and version.
