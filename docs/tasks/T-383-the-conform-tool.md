---
description: >-
  conform {vertices|edges|faces, target, direction|nearest, max_distance, offset, allow_misses} lays a selection onto another mesh in one undo step, with its help entry, guide section, script statement and the samples/crt-trim.carve sample
---
# T-383 — The conform tool

**Status:** Open

**Pri:** P1

**Milestone:** M-50

**Batch:** — (standalone)

**Depends on:** T-382

**Verify:** core-unit, server-unit, scenario-replay

## Goal

An agent can lay a strip or a film onto another mesh in one call. It gives a direction or asks for the nearest
point, and states the gap. Missed vertices are named, and the model is left unchanged unless the agent allows
misses. The call, its help, its guide section and a committed sample are reachable from a plain launch of `carve`.

## Scope

- **The tool.** `conform {vertices | edges | faces, target, direction | nearest, max_distance, offset, allow_misses?,
  mesh?, verbosity?}` in `src/Carve.Server/ConformTool.cs`. It runs on T-381 and T-382's `Conform.Apply`; read
  their `### As built` first. Register it beside `bulge` (M-45), or beside `displace` if `bulge` is not on `main`.
  - **The selection** is taken as `move` takes it: any mix of `vertices`, `edges` and `faces`. Every vertex they
    touch is conformed once. `vertices {"where":"all"}` takes the whole mesh. Reuse `move`'s argument parsing; do
    not copy it.
  - **`target`** names the mesh or part projected onto. It is never changed.
  - **`direction`** is `[dx, dy, dz]`, in `mesh`'s local space, like every coordinate (`PartSpaceText`). The line
    through each vertex is used both ways. Exactly one of `direction` and `nearest: true` is given.
  - **`max_distance`** and **`offset`** are world metres. `offset` is signed and taken along the target's shading
    normal at the hit. A positive offset is on the side the target faces.
  - **`allow_misses`** defaults to false.
- **The answer** is the usual edit fields, with:
  - `moved`, as `{count, first}` at `summary` and the whole list at `full`, as `displace` and `bulge` give it;
  - `misses`, the same way;
  - `gap: {min, max}`;
  - `sag: {max, at}`;
  - `warnings` (T-382's sag warning among them).
- **Refusals.** Every refusal is a tool error naming its argument, as T-381 words it, and changes nothing. With
  misses refused, the error lists every miss by `vertices[i]` (count and first 10 past 10). The call is one undo
  step.
- **The description.**
  - It is at most 3,686 characters (`HelpToolTests`). Measure it and write the length under `### As built`.
  - It ends `More: help {"tool":"conform"} gives ...`.
  - It says what the tool does and every argument. It also says:
    - the line is used both ways;
    - the offset follows the target's shading normal (smooth: interpolated corner normals; flat: the face normal);
    - misses refuse unless `allow_misses`;
    - the tool moves vertices only, so `sag` tells when to add vertices first.
  - **One worked example** that a test runs as written. Use neutral pieces (a plate and a bar), never the content's
    words. Example: a 4-segment bar above a sphere primitive, conformed along −y at offset 0.001.
  - `public const string Reference` holds the rest:
    - every result field;
    - how sag is sampled;
    - the miss rules;
    - a nearest example;
    - every refusal.
  - `HelpTool.Entries` gets the entry.
- **Script and replay.**
  - `conform` is a statement of the exported script (D-8), with `target` a name.
  - Add it to `scenarios/Carve.Scenario.Replay/EveryToolStage.cs`'s `ModelChanging` list. Give it one call on that
    stage's small models: a bar onto a plate along −y. That stage's invariant must still hold: the script replayed
    from `clear` gives the same file byte for byte.
- **Docs (content, in this task).**
  - A `conform` section in `guide/meshes-colours-and-surfaces.md`, beside `bulge`. It is worked through the trim
    sample by name, and has a sag note with the probe's numbers. The guide may name the sample; help texts may not.
  - A row in `guide/tools.md`, with the same `help {...}` pointers as the description (`QuickReferenceTests`).
  - The new sample in `CLAUDE.md`'s `samples/` row.
- **Pins to move, by search, not from memory** (the M-33 and M-39 lesson):
  - `HelpToolTests`, `QuickReferenceTests`, `VerbosityToolTests` (a row);
  - the tool-count pin and any tools/list digest;
  - `ToolFamiliesThroughProcessTests` if it lists the edit family.
  - Ask before re-taking any other pin or byte baseline that moves.
- **The sample (content, in this task): `samples/crt-trim.carve`.**
  - Build it through Core in `tests/Carve.Core.Tests/ConformSampleTests.cs`, step for step as T-384 will through
    the tools. `CARVE_WRITE_CONFORM_SAMPLE=1` rewrites it, as `ShapeSamplesTests` does. The test holds the
    committed file equal to what it builds, by content.
  - **Steps:**
    1. Start from `samples/crt-face.carve` (M-45, T-357), read as it is.
    2. Add a second mesh, `trim`: a box 0.24 × 0.012 × 0.003 m, x from −0.12 to 0.12, y from 0.054 to 0.066, z
       from 0.03 to 0.033.
       - It has 24 segments along x, so a vertex every 10 mm along both long top edges and both long bottom edges.
       - It is orange (0.95, 0.55, 0.10), with its −y side dark orange (0.55, 0.30, 0.05) so a mirrored view is
         caught.
       - Its +z faces are group `trim_top`, its −z faces `trim_bottom`.
       - It has box-projected UVs (`project_uvs box`).
    3. Conform `trim_bottom`'s vertices along [0, 0, −1], max 0.05, offset 0.0002.
    4. Conform `trim_top`'s vertices along [0, 0, −1], max 0.05, offset 0.0032.
  - **In the test:**
    - every conformed bottom vertex is 0.0002 from the glass and every top vertex 0.0032, within 1e-6 m, by an
      exact nearest-surface distance worked in the test, not by `Conform`'s own;
    - x and y of every trim vertex are unchanged;
    - the glass mesh is bit for bit `crt-face.carve`'s;
    - UVs and colours are as before the conform;
    - `sag.max` is under 0.00001 (10 mm edges: about 0.0044 mm by the planning probe), and there is no warning;
    - `check` is silent;
    - after `CarveFile.Write` and read back, the same holds.
- **Tests,** `tests/Carve.Server.Tests/ConformToolTests.cs`, unit, on `ToolHarness`:
  - the worked example as written;
  - each refusal;
  - misses listed and allowed;
  - one undo step;
  - `summary` against `full`;
  - the target unchanged.

## Notes

- **Ruled by the person at planning (2026-12-20):**
  - the tool is named `conform`, with the arguments and spaces above;
  - no fresh-agent acceptance round;
  - the content as sketched in M-50.
- **The tool's argument names and result fields are a public API.** Keep them as above. A change goes back to the
  person.
- **No word of the content in description, help text or examples** (CRT, glass, trim, film, terminal). This is the
  M-35 and M-43 lesson, kept even without a round.
- **If `samples/crt-face.carve` is not on `main`**, M-45 has not landed: stop and say so. Do not build a stand-in.
- This is concrete work on a settled Core: use Sonnet. A Done-when test may not be replaced by a proxy without
  asking.
- **Shared files.** None with T-384 or T-385, which run after this task. `EveryToolStage.cs` and the help table
  are this task's alone in the wave.
- **Write under `### As built`, for T-384 and T-385:**
  - the exact call sequence that builds the sample (face and vertex ids or the `where` used), so the scenario can
    make the same calls and compare by content;
  - the description's length;
  - the answer's field names as served.
