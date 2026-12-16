---
description: >-
  Attachment points and rotation axes on parts, carried through export to an Empyrean game
---
# M-13 — Sockets and pivots

**Status:** Planned

**One-liner:** *Attachment points and rotation axes on parts, carried through export to an Empyrean game*

## What this milestone delivers

An agent marks the points and axes a game uses: a turret's rotation axis, a muzzle socket, wheel axles, a seat. Each is named and attached to a part, kept in the Carve file, exported to the `.glb`, and readable by an Empyrean game.

Content: M-9's sample vehicle with its sockets and pivots marked, and the viewer showing them after import.

Plans against [D-4](../design/D-4-sockets-and-pivots.md).

**Depends on:** M-3 (export) and M-9 (parts, whose origin is their pivot).

## Open at planning

- ~~How a socket is exported: an empty glTF node named by convention, `extras`, or both.~~ Answered below: both.
- ~~What Empyrean reads of either, and whether that raises an engine need.~~ Answered below: neither. This is engine
  need 11.
- ~~Whether a pivot carries limits (a gun's elevation range), or only an axis.~~ Answered below: an axis and optional
  limits.
- ~~How a render shows sockets and axes.~~ Answered below, with the sketch.

**Decided at planning (2026-12-15).**

**What the engine reads, probed at planning.** A `.glb` was written with SharpGLTF and split-loaded on Empyrean
0.129.0, the pinned version, and on 0.140.0, the newest in the cache. The probe is in `artifacts/probes/m13/`. The file
had a mesh node `Turret` holding empty child nodes `Muzzle` and `Seat`, with node `extras` on each.

- The split load kept only `rover` and `Turret`. A meshless leaf node is dropped, and `FindNode("Muzzle")` throws.
- No parsed type carries `extras`.
- The engine docs agree, in `ParsedParts` and `ModelParseOptions.SplitParts` ("every mesh node, every node an
  animation channel moves, and all of their ancestors"). The Geometry `AGENTS.md` also says "glTF node `extras` ...
  aren't read".

So no export form reaches an Empyrean game's API today. **Engine need 11** is in D-1, recorded at planning, and by the
person's go filed as [Empyrean-Issues#95](https://github.com/Arcodiant/Empyrean-Issues/issues/95).

**By the person, each put to them with a recommendation:**

- **Export: an empty node plus extras.**
  - A socket is an empty glTF node named exactly as the socket, carrying `extras: {"carve": {"socket": true}}`. It sits
    under its part's node, or under the nearest kept ancestor or the root with the static chain composed in.
  - A pivot is `extras: {"carve": {"pivot": {"axis": [...], "min": d, "max": d}}}` on its part's node.
  - Engine need 11: the split load should keep empty leaf nodes and expose node extras. Until then, a game, Carve's
    checks and the viewer read the `.glb`'s JSON themselves.
  - Declined: a naming-convention prefix with no extras; extras only, with no nodes; holding the game half back.
- **A pivot is an axis plus optional limits.**
  - The axis is in the part's local space, normalised. `min` and `max` are in degrees, both or neither, `min <= max`,
    each within -360..360.
  - A pivot needs the part marked `moves`.
  - Declined: an axis only.
- **The render look is the sketch below**, an overlay on `render` by `sockets: true`, drawn depth-free as `bones` is.
  Declined: tripods only; a look of its own.
- **The Carve file version is the next free one at dispatch** (T-320 reads `main` and M-30's live branches first).
  Declined: fixing M-30 at 14 and M-13 at 15 now; holding M-13 until M-30 finishes.
- **Tools: `define_socket` and `delete_socket`**, as `define_clip` and `delete_clip` are, and a `pivot` argument on
  `define_part`.
  - A socket belongs to one part and is not inherited by that part's instances.
  - Socket names are unique across every part and socket, because the engine finds a node by exact, unique name.
  - Declined: everything on `define_part`.
- **The rover's marks:**
  - sockets `Lamp_Beam` (the Lamp's front), `Seat` (in the Cab, offset to +z, so the frames are asymmetric) and
    `Hitch` (the Chassis' rear);
  - pivots on `Mast` (+y, free), the four wheels (+z local, free) and `Lamp` (z, -30 to 45 degrees; `Lamp` becomes
    `moves`);
  - saved as a new `samples/rover-marked.carve`, with `samples/rover.carve` left byte for byte.
- **A skinned or piece export** writes no sockets or pivots, and its result names what was left out. Declined: refusing
  the export.
- **One acceptance round**, a fresh agent (Sonnet 5.5, carve only) given a turret brief, checked by numbers.

**By Waystone's filter, not the person, for the person to confirm or overturn:**

- **The 8 rover frames** in T-324's scope, all on the shaded look.
  - Frame 7 compares the marked rover rendered without `sockets` byte for byte with the unmarked rover from the same
    view, instead of with itself.
  - Every marker's projected position is worked out before a check is written. Any overlap goes to the person in one
    question, and no view is moved to dodge one.

**The agreed sketch** (`render {view: 'front', sockets: true}` on the rover):

```
                    Lamp_Beam
                    y|
                     +--x        <- RGB tripod at the socket,
               (    /z              its name beside it
          ~~~~~ arc -30..+45 (cyan)
         .-[Lamp]=====o----       <- cyan pivot axis (z) through
         |  M |                      the Lamp's origin, cyan dot
         |  a |                      at the origin
         |  s :  <- cyan axis (y),
         |  t :     no arc: turns freely
   +-----+----o-----+----------+
   |  Chassis    Seat:+--x    Cab|   <- Seat: offset to one side
   |                y|  /z     |      (asymmetric, so a mirrored
 Hitch +--x          |         |       camera fails)
   +--(O)======o==========(O)--+
      Wheel_RL  ^ cyan z axis  Wheel_FL
                  through each wheel hub

 Legend: tripod arms red x / green y / blue z
         cyan = pivots; names drawn as bone_labels are
```

The checker look uses the same hues among its columns, so the overlay is checked on the shaded look only.

**Order:**

| Wave | Members | Model | Notes |
|---|---|---|---|
| 1 | T-320 | Opus 5.5, two agents | design-heavy: the types and the format the rest build on |
| 2 | T-321, T-322, T-323 side by side | Sonnet; Opus; Opus with a frame-review agent | file owners: T-321 tools and scripts, T-322 export, T-323 render |
| 3 | T-324, T-326 side by side | Sonnet, two agents each | the content scenario; the acceptance round |
| 4 | T-325 | Sonnet | the viewer step, on T-324's run folder and script |

- M-30 runs alongside. It touches `CarveFile.cs` (T-265), `RenderTool.cs` (T-269) and export materials (T-268).
  Whichever lands second keeps both sides.
- No sound or motion is added, so there is no listening or real-time pass. The person's look is at the frames.

## Required tasks

- [ ] [T-320](../tasks/T-320-sockets-and-pivots-in-the-core-and-the-carve-file.md) — A part holds named sockets (a point and a rotation) and a pivot (an axis with optional limits), kept through edits and undo and saved in the next free Carve file version
- [ ] [T-321](../tasks/T-321-define-socket-delete-socket-and-define-part-s-pivot.md) — define_socket and delete_socket mark and remove a part's sockets, define_part's pivot sets its axis and limits, get_parts lists both, and scripts replay them
- [ ] [T-322](../tasks/T-322-sockets-and-pivots-exported-to-the-glb.md) — export writes each socket as an empty glTF node and each pivot as node extras, skipping both with a warning on skinned and piece exports, the interim for engine need 11
- [ ] [T-323](../tasks/T-323-render-draws-sockets-and-pivots.md) — render's sockets argument draws each socket as a named RGB tripod and each pivot as a cyan axis with its limits arc, through the model
- [ ] [T-324](../tasks/T-324-the-marked-rover-and-its-scenario.md) — The rover marked with its sockets and pivots through the tools, seen in the agreed frames, saved as samples/rover-marked.carve, exported and read back
- [ ] [T-325](../tasks/T-325-the-viewer-shows-sockets-after-import.md) — The model viewer reads the exported rover's socket nodes and pivot extras from the .glb and draws them, the interim until engine need 11
- [ ] [T-326](../tasks/T-326-sockets-and-pivots-acceptance-round.md) — A fresh agent builds, marks and exports a turret from a brief, checked by numbers on the saved file and the .glb's JSON, with negatives that fail

## Retrospective
