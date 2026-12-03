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

- [x] [T-283](../tasks/T-283-a-mesh-s-interior-flag-in-carve-file-version-12.md) — A mesh may be marked interior, a closed shell wound inward to be seen from inside, which check accepts and Carve file version 12 keeps
- [x] [T-284](../tasks/T-284-the-wall-tool.md) — wall builds a wall with rectangular openings at the origin, wound outward, with UVs in metres, as a tool and a script statement
- [x] [T-285](../tasks/T-285-the-prism-tool.md) — prism pushes a flat outline with holes out to a depth, wound outward or inward, with UVs in metres, as a tool and a script statement
- [x] [T-286](../tasks/T-286-the-sweep-tool.md) — sweep carries an outline along a path, open or closed, wound outward or inward, with UVs in metres, as a tool and a script statement
- [x] [T-298](../tasks/T-298-should-check-treat-uv-overlap-differently-on-metre-repeating-uvs.md) — Should check treat UV overlap differently on metre (repeating) UVs
- [x] [T-287](../tasks/T-287-generators-acceptance-run.md) — Fresh agents build a doorway, a beam and a niche from a brief with wall, prism and sweep alone, and recover from a planted fault

## Retrospective

Written 2026-12-02, before the person's go. The rebase onto `main`, the refactor pass and the review come after it.

**As planned.**

- **The three generators are tools and script statements.** `wall`, `prism` and `sweep` (T-284, T-285, T-286) each
  build a closed piece in one call, wound outward or (`prism`, `sweep`) inward with the `interior` flag. UVs are in
  metres, part-local and never mirrored. Each has a `help` entry with a worked example that a test runs as written,
  a section in `guide/meshes-colours-and-surfaces.md` and a row in `guide/tools.md`. `EveryToolStage` replays them.
- **`interior` and Carve file version 12** (T-283): on `define_mesh`, kept by every edit, read by `check`
  (`interior-outward`), and written only when true, so every older file saves byte for byte as before.
- **Content**: `WallStage`, `PrismStage` and `SweepStage` in scenario-shapes, among them the inward box seen from
  inside. Each probe is worked from the geometry, and each stage has two breaks that fail it. The members checked
  every corner's metre UV numerically against the description.
- **The acceptance round** (T-287, the fresh agent pinned to Sonnet 5.5) built the doorway wall, a lintel,
  a handle (`sweep`) and an inward niche (`prism`). Round 1 passed all 10 checks but may have been led: the guard
  fact (no description or help text names a piece of the round) held backspace characters (0x08) where a word
  boundary was meant, so it could never fail, and `define_mesh`, `prism` and `sweep` texts did name a niche, a beam
  and a handle. It did not catch `define_mesh`'s "a room or niche" (that was found by reading). RV-136 found it; the
  regex was fixed, the texts made neutral, the fact now runs in suite `generators-unit`, and round 2 (Sonnet 5.5,
  same brief and plant) is the result: all 10 checks passed, `wall` refused the window as `openings[1]` and the agent
  moved it to x = 2.0 and said so. Four negatives each fail exactly the checks they name. Description gaps fixed in
  the task: `wall`'s "leaves the wall" wording, and the negative volume stat of an interior mesh (`prism` only;
  `define_mesh` is at its description cap).
- **The order held** for the planned members: T-283 beside T-284, then T-285 beside T-286. Their conflicts in the
  shared registration files were settled by keeping both sides.
- **`cairn milestone M-43 verify`** (2026-12-02): every check passes but `review`, which is written after the go.
  6 of 6 members are done and merged; 36 suites pass, 30 ran and 6 carried.
- **A whole-milestone frame check** (Sonnet 5.5, on contact sheets of the 27 wall, prism and sweep frames) found no
  defect.
- **Models:**

  | Member | Model | Agents (calls) |
  |---|---|---|
  | T-283 | Sonnet 5.5 | 1 (63) |
  | T-284 | Sonnet 5.5 | 2 (62, 39): one hand-off at the call checkpoint |
  | T-285 | Sonnet 5.5 | 1 (67) |
  | T-286 | Sonnet 5.5 | 1 (58) |
  | T-298 | Opus 5.5 for the options, Sonnet 5.5 to build | 2 (25, 33) |
  | T-287 | Sonnet 5.5 | 1 (44) |

  Sonnet held on every concrete member, with no rework. Three agents ran a few calls past the 60-call checkpoint
  without handing off.

**Not as planned.**

- **T-298 was added mid-milestone** (the person, 2026-12-02). Metre UVs share ranges between faces, so `check` warned
  that every face overlapped another and `bake` refused the pieces. T-284 found this, and Waystone's filter first
  ruled that overlap alone could count as silent. The person overturned that: fix it in M-43. An Opus pass found that
  metre UVs can never be a bake layout, since `bake` fills only [0,1] and textures repeat. The person chose a `tiling`
  flag beside `interior`, set by the generators only. With it, `check` skips the overlap test, `bake` refuses with
  "unwrap first", and `unwrap` clears it. T-287 then waited on T-298.
- **The person ruled** at that point: the split from M-36 stands; v runs as -y (-z on a prism's sides), as T-284 found
  glTF needs, so the spec's "v = y" reads that way; the plant confirmed; the round on Sonnet 5.5.
- **Rulings from Waystone's filter, not the person, for the person to confirm or overturn:**
  - an opening touching either end of a wall is refused, stricter than the spec's text.
- **Choices members made that the spec did not settle**, reported to the person and not yet ruled:
  - T-298: defining a name again by hand (`define_mesh`, `primitive`) clears `tiling`;
  - T-285: the L-shape's wireframe is taken head-on, because from the usual front the cap hides the edges on each
    hole's floor and the shared wireframe rule demands them;
  - T-286: the picture frame lies flat with its lip outward, because upright it broke the same rule on a hidden
    crease. That rule, every edge of a front-facing face counted as visible, has now bent two stages.
- **T-283 moved `define_mesh`'s holed-face example into its `help` entry**, to stay under 3,686 characters, and three
  tests now read the description's first line for the cube example.
- **T-286's first rebase resolution committed conflict markers**; a second commit removed them. None are on the
  milestone branch.

**Never verified.**

- **Export of an interior mesh** through the engine's loader, and of any generator's piece. Only scenario-export and
  server-regression as they were ran.
- **`bake` after `unwrap` on a generated piece** is held by one server test (T-298); no bake frame was looked at.
- **A sweep corner near the 135-degree limit**: the scenario's corners are 90, 63 and 27 degrees. No inward sweep was
  framed. A corner that turns and pitches gives a slightly non-planar quad, which nothing refuses.
- **The inward box is shaded only**, with no checker, so its UVs from inside were checked by numbers alone.
- **Cell size across the three tools** was judged by eye on the frames; each stage checks its own UVs by numbers.
- **The round's scripts** (`prepare-generators-round.ps1`, `run-generators-negatives.ps1`) are covered by no suite
  (`verify` warns `uncovered`); they were run by hand once, and the negatives' reference rounds are scripted.
- **The `NullReferenceException`s in `MeshReport.Create` after `clear`** logged by scenario-shapes were not traced;
  they appear without the breaks too, and may predate M-43.

**Known and left.**

- [B-22](../bugs/B-22-move-cannot-translate-a-whole-mesh-without-listing-every-vertex.md): `move` cannot place a whole
  mesh without listing every vertex, so a generated piece cannot be moved simply. For the person: an "all" selection, a
  mesh-level translate, or leave it.
- [T-302](../tasks/T-302-runscriptlanguagetests-face-budget-tests-time-out-under-load.md) (P3, off-milestone): two
  `RunScriptLanguageTests` face-budget tests timed out under load, in T-283's and T-284's `verify`.
- `bake` on any mesh whose UVs leave [0,1] bakes only the part inside, with no warning (found by T-298's research);
  not filed, for the person.
- **Test report** (`cairn test report --since 1d`): `server-unit` 2 flaky (filed as T-302); `core-regression` and
  `server-regression` each 1 flaky, and nothing in their logs here tied to M-43. `patina-regression` is the costliest
  suite (1,106 s) and caught nothing in this span, but M-43 did not touch patina; nothing else to file.

**For the next plan.**

- **Check a promise of "check silent" against the UV rule before planning.** Metre UVs and a silent overlap check
  contradicted each other in the spec; the planner could have caught it, and it cost a member mid-milestone.
- **The shared wireframe rule** (every edge of a front-facing face visible) twice made a stage change its shape or
  view. Worth a task to make it occlusion-aware before more stages meet it.
- **Name the generators' placement in the plan.** The acceptance round found the pieces cannot be moved simply (B-22);
  M-36, which places them in a room, will meet it first.

**After the go** (2026-12-02 to 2026-12-03).

- **Rebase onto `main`** twice (Sonnet 5.5), both with no conflicts: over T-282 and 0.25.1, then over T-300 and 0.25.2
  after the review. The second left the review's patch-id unchanged, so RV-139 stayed current.
- **Refactor pass** (Sonnet 5.5): `MeshToolSupport.NameArgument`/`DefineGenerated` shared by `wall`, `prism`, `sweep`
  and `primitive`; `GeneratorSupport` (the formatter and `WithSeamedUvs`); `ShapesChecks.CheckerSample` for the three
  stages. No bug found.
- **Review**: four rounds, every reviewer Opus 5.5.
  - RV-136 (three reviewers, by area: the flags and file format, the generators' geometry, the whole diff): 17
    findings, all fixed. The serious one: T-287's guard against texts naming the round's pieces held backspace bytes
    where word boundaries were meant, so it could never fail, and `define_mesh`, `prism` and `sweep` did name a niche,
    a beam and a handle. The guard was fixed and now runs in a new required suite, `generators-unit`; the texts were
    changed; **round 2** of the acceptance run (Sonnet 5.5, same brief and plant) passed 10 of 10 and replaces round 1,
    which is kept as possibly led. Other fixes: `wall` and `primitive` clear `interior` on define; `bake` lists every
    error with the tiling refusal; near-degenerate input refused naming its argument, with `TryBuild` as backstop; the
    sweep's end cap reads upright; non-planar sweep side quads split into triangles; sweep outline capped at 1,024
    and 200,000 vertices; seams tested; the 135-degree limit measured; docs gaps.
  - RV-137 (one reviewer): the short-segment refusal missed folds where a corner also pitches. A twist rule was added
    (Opus 5.5); its randomized check showed the length rule also refuses pitched paths that would build, most of them
    folded inside out. Plus three nits.
  - RV-138: two nits, fixed. RV-139: no findings.
- **Rulings from Waystone's filter after the go**, not the person, for the person to confirm or overturn: re-run the
  round once; split non-planar sweep quads into triangles; the sweep outline cap at 1,024 plus 200,000 vertices;
  `wall`/`primitive` clear `interior`; refuse a too-short segment naming `path[i]`; and "refuse folds, including those
  `check` cannot see; refuse nothing on a margin" (T-307 to make it exact).
- **Filed after the go**: [T-307](../tasks/T-307-sweep-refuse-a-pitched-segment-only-where-a-side-face-turns-inward.md)
  (P3, off-milestone).
- **`RefineTimingTests.A_refine_near_the_budget_takes_well_under_a_minute`** (core-regression, not M-43's code)
  timed out under load twice (68.5 s with 36 jobs running) and passed on rerun each time; it belongs with T-302's kind.
- **Never verified after the go**: the sweep's end cap upright by eye (a numeric test holds it; no frame shows it
  large); `run-generators-negatives.ps1` after the guard and text changes; round folders are under the worktree's
  ignored `artifacts/`, as `G:\My Drive` was not present on this machine.
