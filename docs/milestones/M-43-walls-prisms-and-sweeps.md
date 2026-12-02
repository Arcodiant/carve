---
description: >-
  The wall with openings, the prism and the sweep as tools and script statements, winding outward or inward where asked, with UVs in metres, and an interior flag that check accepts
---
# M-43 — Walls, prisms and sweeps

**Status:** Active

**Depends on:** M-35, M-10

**One-liner:** *The wall with openings, the prism and the sweep as tools and script statements, winding outward or inward where asked, with UVs in metres, and an interior flag that check accepts*

## What this milestone delivers

An agent makes flat-sided building pieces in one call each, without working out winding or UVs by hand. Each is a
tool, and so a script statement (D-8).

- `wall`: a wall with rectangular openings (windows; doors at the floor), built at the origin.
- `prism`: a flat outline with holes, pushed out to a depth.
- `sweep`: an outline carried along a path, open or closed.
- Each winds outward, or (`prism`, `sweep`) inward where asked. Their UVs are in metres, part-local, and never
  mirrored.
- A mesh's `interior` flag: a closed shell wound inward, meant to be seen from inside, which `check` accepts. It is
  kept in Carve file version 12.

Content: scenario-shapes stages for each generator, among them an inward box seen from inside. The worked examples in
each tool's `help`, and the guide's section beside `primitive`.

Plans against [D-8](../design/D-8-scripts-the-call-journal-and-atomic-edits.md). [M-36](M-36-parts-written-once.md)
builds its stone room on these.

## Why

Split from M-36 at its planning, 2026-12-02. The stone-room project's script had to get winding and UVs right by hand
(its feature request, 2026-11-22). The split follows CLAUDE.md's *Size by feedback* rule: M-36 had come to 12 tasks,
and the generators alone can be tried, reached as MCP tools from a plain launch.

**Decided at planning (2026-12-02).**

- **The split** is Waystone's filter's answer, not yet the person's, for them to confirm or overturn.
- **Ruled by the person** at M-36's planning: generators wind inward where asked, with the mesh's `interior` flag that
  `check` reads; UVs part-local in metres, never mirrored (M-36 adds a per-instance offset).
- **Planner's defaults**, open to loosening, each in its task's Notes:
  - `wall` is centred on its thickness, has no `inward`, and openings may not reach its top;
  - `sweep` frames its outline by a fixed `up`, not a rotation-minimising frame, and refuses corners past 135 degrees;
  - the new `check` problem is named `interior-outward`.
- **The acceptance plant** (a window running past the wall's end) is the planner's proposal, to confirm before the
  round.
- **Version 12** is this milestone's, and M-36's version 13 builds on it.
- **Order**:
  - Wave 1: T-283 (the flag and version 12) beside T-284 (wall).
  - Wave 2: T-285 (prism) beside T-286 (sweep), both after T-283.
  - Wave 3: T-287 (acceptance).
  - The three generator tasks only add to the shared registration files (`ShapesStages.cs`, `EveryToolStage.cs`,
    `HelpTool.Entries`, `guide/tools.md`), so a conflict is settled by keeping both sides.

**Ruled by the person, 2026-12-02, mid-milestone.**

- The split from M-36 stands, and UV v runs as -y (-z on a prism's sides), as T-284 found glTF needs.
- The acceptance plant is confirmed, and the round is pinned to Sonnet 5.5.
- The UV overlap `check` reports on the generators' metre UVs, which makes `bake` refuse them, is fixed in this
  milestone: T-298 is pulled in, and T-287 waits on it.

## Required tasks

- [ ] [T-283](../tasks/T-283-a-mesh-s-interior-flag-in-carve-file-version-12.md) — A mesh may be marked interior, a closed shell wound inward to be seen from inside, which check accepts and Carve file version 12 keeps
- [ ] [T-284](../tasks/T-284-the-wall-tool.md) — wall builds a wall with rectangular openings at the origin, wound outward, with UVs in metres, as a tool and a script statement
- [ ] [T-285](../tasks/T-285-the-prism-tool.md) — prism pushes a flat outline with holes out to a depth, wound outward or inward, with UVs in metres, as a tool and a script statement
- [ ] [T-286](../tasks/T-286-the-sweep-tool.md) — sweep carries an outline along a path, open or closed, wound outward or inward, with UVs in metres, as a tool and a script statement
- [ ] [T-298](../tasks/T-298-should-check-treat-uv-overlap-differently-on-metre-repeating-uvs.md) — Should check treat UV overlap differently on metre (repeating) UVs
- [ ] [T-287](../tasks/T-287-generators-acceptance-run.md) — Fresh agents build a doorway, a beam and a niche from a brief with wall, prism and sweep alone, and recover from a planted fault

## Retrospective
