---
description: >-
  render mode 'uvs' takes meshes: [...] and draws every listed mesh's islands in one tile, each mesh in its own tint with a legend, overlaps between meshes hatched
---
# T-351 — The uvs look draws several meshes in one tile

**Status:** Done

**Pri:** P1

**Milestone:** M-44

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** server-unit, server-regression, scenario-uvs

## Goal

An agent can see a shared UV tile: `render {"mode":"uvs","meshes":["housing","deck","door"]}` draws every listed
mesh's layout in one frame, tells the meshes apart, and shows where two meshes overlap.

## Scope

- **`render`, mode `uvs`**, in `src/Carve.Server/RenderTool.cs` (`RunUvs`) and the uvs-look drawing it calls:
  - a new argument `meshes`, a list of 1 to 16 mesh names, not with `mesh`;
  - unknown, repeated or empty names are refused by name;
  - every other mode refuses `meshes`.
- **The drawing**:
  - Each listed mesh fills its faces in its own tint, from a fixed palette of 8 picked with the existing look colours
    (white edges, yellow seams, the dim empty background). Names past 8 cycle the palette.
  - Edges and seams are drawn as today.
  - A strip along the bottom is the legend: each tint's swatch and the mesh's name, in the existing label font.
  - A pixel covered by faces of two or more meshes is hatched (diagonal lines in the existing highlight colour).
    Overlap within one mesh is drawn as today.
  - `labels: "faces"` labels each face `mesh:face`.
  - `image` (the picture under the layout) works as with `mesh`.
- **`mesh` alone keeps its frames byte for byte.** Every existing uvs frame (scenario-uvs, scenario-shapes,
  scenario-crate) is unchanged, held by their suites.
- **Description budget**: `render`'s description is at 3,609 of 3,686 characters (measured at planning). `meshes` is
  documented in its parameter's schema description. The full rule goes into `RenderTool.Reference` (`help
  {"tool":"render"}`), and the tool description gains at most a few words if any; re-measure it.
- **Tests**: tool tests in `tests/Carve.Server.Tests` for each refusal and for the hatched pixel count on two
  overlapping fixtures. A regression test frames a two-mesh tile at 256, 512 and 1024, its tints and hatch probed
  from the UVs (`UvLayoutPixels`' method).
- **Docs**: a paragraph in `guide/uvs.md` under the uvs look, and `render`'s row in `guide/tools.md` lists
  `meshes`.

## Notes

- Decided at M-44's planning (2026-12-18), by the person: the uvs look takes `meshes`, each mesh its own tint, with a
  legend, cross-mesh overlaps hatched.
- **Frame-heavy**: Opus to build. Plan the frame review as a second agent that opens every new frame at all three
  sizes itself. Name the tint palette and the hatch rule in As built, since T-354's probes use them.
- The legend strip must not cover the tile. Choose whether the tile shrinks or the frame grows, and put that choice
  to the person with a frame of each before landing.
- Shared files: `guide/uvs.md` (T-350, T-352) and `guide/tools.md` (T-352). Only add, and keep both sides in a
  conflict. Do not touch `RenderGlbTool.cs`.
- Pins this will likely trip: the `tools/list` digest (`PartToolsListTests` or its kin) when the schema changes, and
  `HelpToolTests`' length check. Ask before re-taking a digest, and say which schema text moved.

### As built

Built by an agent on Opus 5.5 (2026-12-20); the frames were checked by a second agent on Sonnet.

- **`meshes`** on `render`, mode `uvs`: 1 to 16 names, each once, not with `mesh`. Refused by name: an unknown, repeated or
  empty name, a mesh with no UVs, a list of 0 or over 16, `highlight` with `meshes`, and `meshes` in every other mode.
  An instance or an empty part is refused in `render`'s own words, naming its source to list (`meshes['door_b']: 'door_b' is an
  instance of 'door_a'; list 'door_a', whose layout it draws`); `mesh` and `highlight` are refused with a malformed `meshes` too.
- **The person's review** (2026-12-20, through Waystone, frames in `G:\My Drive\artifacts\carve\M-44\T-351\round-1`):
  the **tile shrinks** for the legend and the image stays size x size; with `image`, the islands show the **picture plain**,
  not tinted. The review also stated two rules the spec left open, and no note came back on them: `highlight` is refused
  with `meshes`, and with more than one mesh an `image` that is a layer, or a graph that reads the mesh, is refused, since
  it differs from mesh to mesh. A PNG, or a graph that reads no mesh, works.
- **Tint palette** (`UvTile.Tints`), in the order listed, as shown in the frame (probe to 2 a channel); the ninth mesh is
  the first tint again. A face is solid, no checker; a later mesh is drawn over an earlier one.

  | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 |
  |---|---|---|---|---|---|---|---|
  | blue #2E70E0 | red #C2352A | green #2E9E4F | purple #8A40C0 | teal #32C0C8 | pink #C8408A | brown #6E4522 | slate #56607A |

- **Hatch rule** (`UvTile.Hatched`): a frame pixel (x, y from the top-left, 0-based) whose centre lies in faces of two or
  more listed meshes is the highlight's orange, shown (255, 196, 89), where `(x + y) mod 8 < 3`; the other pixels there keep
  the topmost mesh's tint. Same rule in pixels at every size. Meshes that only meet along an edge are not hatched, nor is
  overlap within one mesh. Edges, seams and labels are drawn over the hatch.
- **Legend**: a strip along the frame's bottom, `strip = 8 + 18 * rows` px (26 for one row), opaque. An entry is a 12 px
  swatch, then the name 16 px from the entry's left, 8 px a character; 12 px between entries, the first at x = 4. An entry
  that would pass `size - 4` starts a new row. Row r's swatch has its top at `size - strip + 7 + 18 r`. A name longer than
  `(size / 2 - 32) / 8` characters (12, 28, 60 at 256, 512, 1024) has `..` for its middle (`a_ver.._name`).
- **Tile geometry**: with `T = size - strip` and `S` the one-mesh window's side (8/7 when every UV is in the unit square), a
  pixel is `S / T` of UV. The window is centred at `(size / 2, T / 2)`, so for the unit square
  `x = size/2 + (u - 0.5) * T * 7/8` and `y = T/2 + (v - 0.5) * T * 7/8`. The dimmed checker fills the sides.
- `labels: "faces"` writes `mesh:face`. The caption is `512x512, uvs housing + deck + door, 24 vertices, 18 faces`, the
  counts summed over the listed meshes.
- **Code**: `src/Carve.Server/UvTile.cs` (tile, tints, hatch, legend layout), `UvLayout.Compose` and `UvWindow.Above`,
  `RenderSystem` (the hatch is drawn in the orange lines' slot, the legend on the overlay), `RenderTool.RunUvs`.
- **Tests**: `UvTileTests` (unit: refusals, hatch count, legend, window), `UvTileLookTests` (regression: the face interiors
  of a two-mesh tile at 256, 512 and 1024 worked from the UVs, labels, image, seam, 16 long names, a one-mesh frame
  byte-equal before and after a tile, and the refusals that need the model).
- **Docs and schema**: a paragraph in `guide/uvs.md`, `meshes` in `render`'s row of `guide/tools.md`, `meshes`' schema text,
  and a paragraph in `RenderTool.Reference`. `render`'s own description is unchanged. No `tools/list` digest exists any
  more (T-197 deleted it), so none was re-taken; `EditToolDefinitionTests`' list of `render`'s arguments gained `meshes`.
- **Known**: labels of faces whose centres coincide pile up; the hatch is faint over a white picture; at 256 with 16 long
  names the tile's area is 104 px high.
