---
description: >-
  A model keeps named point and spot lights and a material keeps an alpha mode, alpha and cutoff, through edits and undo and in a new Carve file version
---
# T-367 — Lights and material alpha in the Core and the Carve file

**Status:** Open

**Pri:** P1

**Milestone:** M-38

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** core-unit

## Goal

`Carve.Core` holds a model's point and spot lights and a material's alpha, keeps them through every edit and undo, and
writes them to the Carve file in a new version, read back bit-exact. Every later M-38 task builds on these types.

## Scope

- **`Light`** (`src/Carve.Core/Light.cs`), a plain immutable record: `Name`; `Kind` (`point` or `spot`); `Parent`
  (a part name, or none for the model's root); `Position` (metres, in the parent's space); `Direction` (spot only, a
  vector in the parent's space, stored normalised); `Colour` (`#RRGGBB`, as `FaceStyle` parses it); `Intensity`
  (candela, as glTF's `KHR_lights_punctual` states it for point and spot, > 0); `Range` (metres, > 0, or none for
  unbounded, as glTF); `InnerAngle` and `OuterAngle` (spot only, half-angles in degrees, 0 <= inner < outer <= 90,
  defaults 30 and 45, the engine's). A `Problems` check in the style of `Material.Problems`, each problem naming its
  field.
- **`Model.Lights`**, an ordered list, with `WithLight` (adds or replaces by name, keeping the place of a replaced
  light) and `WithoutLight`. Refused: a parent that is not a part; a 17th light (at most **16** a model, the engine's
  limit without clustered culling, the person's ruling 2026-12-18); a name already used by another light. A light's
  name may equal a part's name. Deleting or renaming a part that a light names as its parent: decide (refuse, or
  re-parent the light to the root keeping its world place) and write it down; refusing is the default unless the
  part tools make it awkward, and then it is a stop.
- **`Model.LightWorld(name)`**: the light's world position and direction through `Model.WorldTransform` of its
  parent (a scaled parent scales the position; the direction is turned only and renormalised). The renderer and the
  exporter both use this; there is no second placement.
- **Material alpha** on `Material` (`src/Carve.Core/Material.cs`): `AlphaMode` (`opaque`, `blend` or `mask`, default
  `opaque`), `Alpha` (0 to 1, default 1, multiplying the base colour's alpha and a base colour texture's alpha),
  `AlphaCutoff` (0 to 1, default 0.5 as glTF, meaningful only for `mask`). Problems: alpha out of range; a cutoff set
  on a material that is not `mask`; `Alpha` below 1 on an `opaque` material.
- **The Carve file.** The **next free version at dispatch** (13 is the highest on `main` at planning; M-30's T-265,
  M-11's T-337 and M-12's T-327 each claim one, and M-38 starts after M-11 and M-30 have landed: read `CarveFile.cs`
  and the open tasks of every Active milestone before choosing, and state the number in the task's As built). One
  version for both lights and alpha. A model with neither is written byte for byte as before; every existing sample
  and fixture stays byte-identical (the existing `CarveFile` tests and the samples' guards hold that). Lights are a
  top-level `lights` array; place it and each light's keys in the canonical order the other top-level keys follow,
  and write each key only when it differs from its default. The material keys `alpha_mode`, `alpha` and
  `alpha_cutoff` go after the existing material keys, each only when not the default. Update the version cascade,
  `ReadableVersions`, the key lists, the remarks block and `CarveFileResult.Version`'s doc, and CLAUDE.md's
  *The Carve file is versioned JSON geometry* bullet (it stops at 11: add 12, 13 and this one).
- **Undo** comes from the immutable model; show it with a test.
- **Tests** (`tests/Carve.Core.Tests/LightsTests.cs`, `MaterialAlphaTests.cs`, `unit`): every refusal; replace by
  name keeps order; `LightWorld` under a parent turned 90 degrees about y and scaled 2 (worked by hand); the round
  trip of a model with two lights (one parented, one spot with every field) and three materials (opaque, blend 0.3,
  mask 0.4), bit-exact, and the lowest-version rule (a model without them keeps its old version and bytes); a
  version-N file read by the previous build's reader refused as too new (as the other versions are); a break table
  (a wrong key order, a dropped default, the direction not renormalised) shown failing.

## Notes

- **Design-heavy: it decides a format others build on** (the `Light` record, the alpha fields and the file
  version). Plan two agents (Opus).
- Decided by the person at planning (2026-12-18): lights are a list of their own on the model with an optional parent
  part (not a kind of part); no shadows; at most 16 lights; intensity in glTF's units. Alpha is on the material, three
  modes.
- Decided by the planner, a stop if it proves wrong: alpha is a separate `alpha` field rather than an `#RRGGBBAA`
  colour, so no existing colour parser changes; angles are stored in degrees (the engine's) and converted to radians
  only by the exporter (T-372).
- Write down for T-368, T-369, T-372: the `Light` API, the parent-deletion rule chosen and the version number.
- Owns `CarveFile.cs`, `Light.cs`, `Material.cs`'s alpha fields and `Model.cs`'s lights. M-30's layer stack and M-11's
  relationships have landed in `Model.cs` and `CarveFile.cs` first: rebase onto them; never `git reset --hard` or
  `checkout -B` against an `origin/` ref.
