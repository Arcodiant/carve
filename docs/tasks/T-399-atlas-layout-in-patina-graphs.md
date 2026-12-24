---
description: >-
  Patina.Graphs packs named entries into one square texture: deterministic cell rectangles for a size, cell and padding, and every entry that does not fit named in a fault
---
# T-399 — Atlas layout in Patina.Graphs

**Status:** In Progress

**Pri:** P1

**Milestone:** M-49

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** patina-unit

## Goal

The atlas's layout as its own engine-free code in `Patina.Graphs`. A list of named entries, a size, a cell and a
padding give each entry a cell rectangle, in texels and in UV, the same on every machine. Entries that do not fit
and duplicate names are faults that name each entry. Both the `atlas` node (T-400) and Carve (T-402) read the
layout from here.

## Scope

- **`AtlasLayout`** (a new file under `src/Patina.Graphs/`, for example `Imaging/AtlasLayout.cs`): public, pure,
  no evaluation.
  - In: `size`, `cell` and `padding` in pixels of `size`, and the entry names in order.
  - Out: for each entry, its cell in texels `(x, y, cell, cell)`, its padded block, and its UV rectangle
    `[u0, v0, u1, v1]` = cell / size. Also `Find(name)` and the faults.
- **Packing: a row-major grid.** Every entry is one square cell (graph outputs are square), so no skyline is needed.
  - The stride is `cell + 2 * padding`, and `n = floor(size / stride)` cells fit across.
  - Entry `i` is in column `i % n`, row `i / n`. Its cell starts at `col * stride + padding`, `row * stride + padding`.
  - Rows run down the image as texel rows run, with v down (M-48's frame).
  - Capacity is `n * n`. Entry order is the only input to placement, so appending an entry never moves an earlier
    one.
- **Faults** (each a `GraphFault` worded as the node faults are, naming the node and the parameter):
  - every entry past capacity, named, with the capacity and the size that would hold them all
    ("entries 'F11', 'F12' do not fit: 2048 holds 196 cells of 128 + 2×8; 4096 holds all");
  - duplicate names, each named;
  - an empty name, or one over 32 characters;
  - `cell` not a power of two from 8 to 2048;
  - `padding` outside 0..64;
  - `size` not a power of two from 64 to 8192;
  - more than 1024 entries;
  - no entries.
- **Scaling to an output size** (the person's ruling, below). `ScaledTo(outputSize)` gives the same UV rectangles
  with texel cells and padding times `outputSize / size`.
  - It is a fault when a cell or its padding is not a whole number of texels at that size. For example, 128 + 8 at
    2048 is fine at 256 (16 + 1) and refused at 128 (padding 0.5).
  - The fault names the smallest output size that is allowed.
- **Tests** (`patina-unit`, `Tier` unit), in a new `AtlasLayoutTests`:
  - the worked numbers for the content: 82 entries, cell 128, padding 8, size 2048 give stride 144, 14 across,
    6 rows (the last holds 12), entry 0 at texel (8, 8), entry 14 at (8, 152), and UV
    `[8/2048, 8/2048, 136/2048, 136/2048]` for entry 0;
  - 196 fit at 2048, and the 197th is named;
  - appending an entry keeps every earlier rectangle bit for bit;
  - duplicate names and each bounds fault;
  - scaling to 512, 256 and 128 (the last a fault);
  - no two padded blocks overlap, and each lies inside the image (checked over a range of cases with a fixed
    seed or an exhaustive small grid).

## Notes

- **Ruled by the person at planning (2026-12-23):**
  - the atlas is a graph output, an `atlas` node (T-400), not a new file;
  - `cell` and `padding` are pixels **at a declared `size`**, so UV rectangles hold at every output size, and an
    output size that would make a cell or its padding fractional is a fault;
  - an entry that does not fit, and a duplicate name, are faults that name every entry, and a fault refuses
    `define_material` as M-47's overflow rule does.
- **This decides a format that T-400 and T-402 build on.** It is design-heavy in what it fixes, small in code:
  Sonnet, with these numbers to hold.
- **Write under `### As built`, for T-400 and T-402:**
  - the public API's names and signatures;
  - the UV convention (v down, `[u0, v0, u1, v1]`), and whether a UV rectangle is the cell exactly (it should be:
    the padding is dilated, so no inset is needed);
  - the exact fault wordings.
- Do not copy or move Carve's `UvPackSkyline`. A grid is all equal square cells need.
- No tool, node or doc changes here. The `nodes` text and the guide page come with the node in T-400.

### As built

Model: Sonnet 5.5. User docs: nothing needed to change (no tool, node or doc changes in this member).

- File `src/Patina.Graphs/Imaging/AtlasLayout.cs`, namespace `Patina.Graphs.Imaging`. Tests: `tests/Patina.Graphs.Tests/AtlasLayoutTests.cs`.
- API:
  - `AtlasLayout.Create(int size, int cell, int padding, IReadOnlyList<string> names, string node = "atlas") : AtlasLayoutResult`
  - `AtlasLayoutResult(AtlasLayout? Layout, IReadOnlyList<GraphFault> Faults)`: Layout is null iff there are faults.
  - `AtlasLayout`: `Size`, `Cell`, `Padding`, `Across`, `Capacity` (= Across²), `Entries` (`IReadOnlyList<AtlasEntry>`), `Find(string name) : AtlasEntry?` (ordinal), `ScaledTo(int outputSize, string node = "atlas") : AtlasLayoutResult`, consts `MaxEntries = 1024`, `MaxNameLength = 32`.
  - `AtlasEntry(string Name, TexelRect Cell, TexelRect Block, double[] Uv)`.
- Convention: texels y down, v down; `Uv = [u0, v0, u1, v1]` = the cell exactly / size (no inset, since the padding is dilated). `Block` is the cell grown by padding. After `ScaledTo(n)` the layout's Size/Cell/Padding are at n and the UVs are unchanged.
- Faults are `GraphFault(node, null, parameter, message)`, message starting `node 'atlas': `:
  - `parameter 'size' is N; it must be a power of two from 64 to 8192` / `parameter 'cell' is N; it must be a power of two from 8 to 2048` / `parameter 'padding' is N; it must be from 0 to 64`
  - `parameter 'entries' has no entries; give at least one` / `parameter 'entries' has N entries; the most is 1024`
  - `an entry has an empty name` / `entry 'X' has a name of N characters; the most is 32`
  - `entry 'X' is named N times; names must be unique` (one fault per duplicated name)
  - `entries 'F11', 'F12' do not fit: 2048 holds 196 cells of 128 + 2×8; 4096 holds all` (parameter `size`; ends `no size up to 8192 holds all` if none does)
  - `a cell of C + 2×P is wider than size S; no cell fits`
  - scaling: `at output size N the cell (C) or padding (P) of size S is not a whole number of texels (a and b); the smallest output size allowed is M` (parameter `size`).
- Range faults (size/cell/padding) suppress the fit check. Not checked: the nested-graph node wording T-400 will wrap these in.
- Note: `cairn task verify` waited ~55 min in the shared queue behind other jobs; not a code issue.
