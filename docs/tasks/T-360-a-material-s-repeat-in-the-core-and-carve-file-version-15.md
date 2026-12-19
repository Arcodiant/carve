---
description: >-
  A material states its texture's physical size, repeat in metres (one number or [u, v]), set by define_material, read back by get_mesh and saved as Carve file version 15
---
# T-360 — A material's repeat in the Core and Carve file version 15

**Status:** Open

**Pri:** P1

**Milestone:** M-37

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit, server-unit

## Goal

A material states how many metres one repeat of its textures covers: `repeat`, one number (square) or `[u, v]`. It is
set once by `define_material`, read back by `get_mesh`, kept through undo, and saved and opened as Carve file version 15.
A material without one counts as 1 m, so nothing made before changes.

## Scope

- **Core.** `Material` gains `Repeat` (a `Vector2`, or null for unset; unset means 1 m on each axis wherever it is read).
  `Material.Problems` refuses a component that is not finite and > 0, named `repeat` (or `repeat[0]`, `repeat[1]`).
  Add one accessor the rest of the milestone reads, `Material.RepeatOrDefault` (1, 1 when unset). Equality: two materials
  equal before this task stay equal.
- **Carve file version 15.** `CarveFile.RepeatVersion = 15`: version 14's shape (M-30's layer stacks) with a material's
  `"repeat": [u, v]` written after its last texture slot and before `layers`, **only when set**. A model with no
  material repeat is written byte for byte as before; every committed `samples/*.carve` is read and rewritten in a test
  and compared unchanged (search for every byte-comparing guard first, as M-33's retrospective asks). Read: versions 1
  to 15; `repeat` in a file of version 14 or below is refused as an unknown key, as other newer keys are. A square
  repeat is written as `[2.4, 2.4]` (one form in the file; the tool takes both).
- **define_material.** Takes `repeat`: a number or `[u, v]`, metres, each > 0. Its result and `get_mesh`'s material
  listing give `repeat` as `[u, v]`, or null when unset. Redefining a material replaces it whole, so `repeat` left out goes
  back to unset (the existing rule). The description is at **3,678 of 3,686** characters (measured on M-30's build,
  2026-12-18): first move text into `DefineMaterialTool.Reference` (served by `help {"tool":"define_material"}`) to make
  room for this sentence and for T-363's `from`. Leave at least 250 characters free for T-363, and write the free count
  in As built.
- **Script and replay.** `repeat` is an ordinary number argument, so it is journalled and replayed as written; check
  `scenario-replay`'s `EveryToolStage` still passes with `define_material` called with a repeat once (add it to the stage's
  call if the stage asserts arguments).
- **Tests.** Core: the field's rules and every refusal by name; file round trip at 15 with square and non-square repeat;
  a model without repeat writes the old version and bytes; a version 14 file with `repeat` refused. Server: the tool's
  argument forms, refusals, the result, `get_mesh`, undo, and the description length (`HelpToolTests` already holds it).
- **Docs.** `guide/materials.md` gains a short *Real sizes* section (what repeat means, the 1 m default, that
  a world projection reads it; T-362 adds the link to the uvs page). `guide/tools.md`'s define_material row if its help pointers change. CLAUDE.md's Carve file line adds
  "15 a material's repeat, version 14 with `repeat` on a material, T-360".

## Notes

- Decided at planning (the person, 2026-12-18): the size takes effect **at projection** (T-362 writes UVs in repeats);
  nothing in render, export, bake or layer masks reads `repeat`. Do not make them read it.
- Decided: `repeat` is metres per repeat, one number or `[u, v]`, unset = 1 m.
- Version 15 assumes M-30 (version 14) has landed on `main` before M-37 starts. If `main`'s `CarveFile` holds anything
  past 14 when this task starts (M-38 also adds a version), stop and ask; do not pick a number.
- This task decides a format the rest build on: design-weight, run it on the strongest model.
- Stop and ask: any committed sample's bytes change; the description cannot be brought under the cut without dropping a
  rule from the description and `help` both.
- Write down in As built: the field's position in the file, the accessor's name, the free characters left in
  define_material's description.
