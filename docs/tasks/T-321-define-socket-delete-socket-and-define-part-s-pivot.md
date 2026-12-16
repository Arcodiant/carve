---
description: >-
  define_socket and delete_socket mark and remove a part's sockets, define_part's pivot sets its axis and limits, get_parts lists both, and scripts replay them
---
# T-321 — define_socket, delete_socket and define_part's pivot

**Status:** Open

**Pri:** P1

**Milestone:** M-13

**Batch:** — (standalone)

**Depends on:** T-320

**Verify:** server-unit, scenario-replay

## Goal

An agent marks sockets and pivots through carve's own tools, reads them back, and gets them replayed by a script.

## Scope

- **`define_socket {name, part, position, rotation}`**:
  - `position` is in metres and `rotation` is `[x, y, z, w]`, both in the part's local space. `rotation` defaults to
    the identity.
  - It replaces a socket of the same name, which may move it to another part.
  - It refuses as T-320's rules do, naming the argument.
- **`delete_socket {name}`**: refuses an unknown name, and lists the sockets that do exist.
- **`define_part` gains `pivot`**: `{axis: [x, y, z], min?, max?}` in degrees, or `null` to clear it. It refuses a
  part that is not `moves`, saying so.
- **`get_parts`** lists each part's sockets (name, position, rotation) and its pivot (axis, limits). Model space is
  shown only where `get_parts` already reports world placement.
- **Undo, journal and scripts:**
  - both new tools are model-changing and undoable;
  - both are journalled and written by `save_script`, and are statements `run_script` runs;
  - add both to `EveryToolStage`'s `ModelChanging` list, with a pivot on a `define_part` there.
- Register the tools where `CarveServer.AddTools` registers tools.
- **Descriptions and help:**
  - Each description says what the tool does, every argument, the rules and one worked example. Every description
    stays at 3,686 characters or less. At planning `define_part` was about 990 under the cap and `get_parts` about
    1,770 under.
  - The rest goes in each tool's `Reference`, served by `help`.
  - Worked examples use the rover's names (`Lamp_Beam`, `Seat`, `Hitch`, the `Mast` pivot). Never use turret,
    muzzle, gun, cannon or barrel-as-gun: T-326's guard forbids its round's words in any description or help text.
- **User docs:**
  - a section on sockets and pivots in the `guide/` page on parts;
  - rows for `define_socket` and `delete_socket` in `guide/tools.md`;
  - `define_part`'s and `get_parts`' rows updated.
- **Tests (`server-unit`, on `ToolHarness`):**
  - every worked example run as written;
  - every refusal;
  - replace and move a socket between parts;
  - delete;
  - pivot set, changed and cleared;
  - undo of each;
  - a `save_script` of a session with sockets, run from `clear`, gives the same model.

## Notes

- **Concrete work on T-320's types:** Sonnet 5.5 can build it. It runs beside T-322 and T-323.
- **File ownership in its wave:**
  - It owns `PartTools.cs`, the new socket tool file, the journal and script-statement files, `EveryToolStage`, the
    tool registration, `HelpTool.Entries` rows for its own tools, the parts guide page, and its own `guide/tools.md`
    rows.
  - T-322 owns the export files and T-323 the render files.
  - A conflict in a shared table (`guide/tools.md`, `CLAUDE.md`) is settled by keeping both sides.
- **Decided at planning** (the person, 2026-12-15):
  - two new tools, as `define_clip` and `delete_clip` are;
  - the pivot is an argument on `define_part`;
  - sockets are not inherited by instances;
  - names are unique across parts and sockets.
- **Pins this task will meet. Ask before re-taking any of them:**
  - `PartToolsListTests`' tools/list digest. Check that only your own tools moved, and report it.
  - `HelpToolTests`' cap.
  - `QuickReferenceTests`.
  - `EveryToolStage`'s lists, which must together equal tools/list.
- A refusal's text must not hand the fix to an agent in a way that pre-empts T-326's plant (M-36's lesson). Keep
  refusals to the rule broken and the argument named.
