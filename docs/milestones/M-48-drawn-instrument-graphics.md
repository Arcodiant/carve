---
description: >-
  Polylines, Bézier paths, arcs and rounded rectangles drawn into a mask and clipped to a rectangle, for dials, orbits and screen overlays
---
# M-48 — Drawn instrument graphics

**Status:** Active

**Depends on:** M-28

**One-liner:** *Polylines, Bézier paths, arcs and rounded rectangles drawn into a mask and clipped to a rectangle, for dials, orbits and screen overlays*

## What this milestone delivers

Antialiased line art drawn straight into a mask, beside [M-28](M-28-a-node-library.md)'s patterns. Today `shape`
draws one shape in every cell of a grid; this draws one mark where it is placed.

- Polylines, Bézier paths, elliptical arcs and rounded rectangles, with stroke width, fill and rotation.
- A mask placed and clipped inside a pixel or normalized UV rectangle: a mark crossing one edge stays clipped there
  and does not wrap to the opposite edge.

Content: a tilted ring partly hidden behind a planet, the same graph at 512 and 2048 with the normalized layout
matching, and a phosphor halo made with the existing `blur` and an additive `blend`.

## Why

From the VT-82 terminal build's revised requests (2026-12-20, draft 2). The CRT's rings and orbital lines were swept
meshes. The engine's overlay shapes (lines, circles, rings) draw on the GPU over a frame and give no pixels a graph
can keep, so Patina draws these itself.

## Open at planning

**Decided at planning (2026-12-20).** The person decided the first four points. The rest are defaults the plan
binds.

- **How a path is written.** A `path` node whose `d` is SVG path data (`M L H V C S Q T A Z`, absolute and
  relative). It covers polylines, Béziers and multi-part marks such as tick sets. Beside it are `arc` and
  `rounded_rect` nodes with plain numeric parameters, so an exposed parameter can drive a needle's angle or a gauge's
  sweep. All three share one drawing core.
- **Units.** UV only. A stroke's `width`, the clip `rect` and every point are in 0..1 image units, so a graph keeps
  its layout at every size. The rule in `NodeType`, that every parameter is relative to the image, stands.
- **Frame.** Coordinates are the image's own UV, with u right and v down as texel rows run. `rect` only clips: it does
  not move or scale the mark.
- **Scalar operations on the U/V gradients** are left for later: not in M-48, planned when VT-82 asks for them.
- **Coverage and clip (default).** Texel-centre sampling, a half-texel ramp at stroke and fill edges, and the nonzero
  fill rule. A texel outside `rect` is exactly 0, and nothing wraps.
- **Size agreement (default).** 2048 box-filtered 4 x 4 lies within 4 levels of 512, the export rule's figure (RV-68).
  If it does not hold, the measured worst texels go to the person and the figure is not widened.
- **Room in `define_graph`.** It was measured at 3,675 of its 3,686 characters on 2026-12-20. T-376 makes at least
  400 characters of room, enough for this milestone's three node types and M-47's text node.
- **The halo's wrap.** `blur` wraps, so the halo samples keep their marks clear of the image's edge. `blur` is not
  changed.

**The agreed sketches** (the person agreed all four, 2026-12-20). All are 512 square.

```
phosphor-trace (T-376)                 orbits (T-377)
+--------------------------------+     +----------------------+
|  +--------------------------+  |     |  +-------------\--+  |
|  |..:....:....:....:....:...|  |     |  |   .-~~~~-.    \ |  |
|  |  :  /\ :    :  /\:    :  |  |     |  | /  .--.   \    \|  |
|  |..:./..\:....:./..\....:./|--+     |  || ( () )  |     |\ clipped
|  |  :/   :\    : /  :\   :/ |  |     |  | \  '--'   /    /|  |
|  |  /    : \  _:/   : \  /  |  |     |  |   '-~~~~-'   _/ |  |
|  |..:....:..\/:....:..\/:...|  |     |  +-----------------+  |
|  +--------------------------+  |     +----------------------+
+--------------------------------+     circles by A round a filled
graticule w 0.002, waveform w 0.006    planet; a transfer Bézier
clipped at rect's right edge; blur     leaves the top-right edge
+ add halo, gradient_map to #40ff80

ringed-planet (T-378)                  bezel (T-379)
+----------------------+               +--------------------------------+
|       .-""""-.       |               |  .--------------------------.  |
|     .'########'.     |               | /                            \ |
|  .--/##########\--.  |               ||                              ||
| (   |##PLANET##|   ) |               | \                            / |
|  '--=============--' |               |  '--------------------------'  |
|     '.########.'     |               |  |  |  |  |  |  |  |  |  |  |  |
|       '-....-'       |               |  .----.  .----.  .----.  .--.  |
+----------------------+               |  '----'  '----'  '----'  '--'  |
planet r 0.22; ring rx 0.42 ry 0.12,   +--------------------------------+
tilt -15, w 0.012; back half under     bezel radius 0.06 w 0.01; ticks one
the planet, front half over it         path; four filled keys, one turned
                                       8 deg and clipped at rect's bottom
```

**Order.**

1. Wave 1: T-376, the core, the path node's lines and the room in the descriptions.
2. Wave 2, side by side: T-377 (path curves), T-378 (arc) and T-379 (rounded_rect). Each owns its node's files and
   only adds to the catalogue and the guide pages. Only T-376 and T-380 edit `CLAUDE.md`.
3. Wave 3: T-380, the scenario stage and suite `scenario-patina-drawing`.

The person looks at each sample's PNG before it is committed, and at T-380's first frames before their thresholds are
set.

## Required tasks

- [ ] [T-376](../tasks/T-376-drawing-core-and-the-path-node-s-lines.md) — Patina draws antialiased lines and filled shapes into a mask clipped to a UV rectangle: the path node's line commands, with the phosphor-trace sample
- [ ] [T-377](../tasks/T-377-curves-in-a-path.md) — The path node draws cubic and quadratic Béziers and elliptical arcs, with the orbits sample
- [ ] [T-378](../tasks/T-378-the-arc-node.md) — An arc node draws a tilted elliptical arc or filled ellipse by centre, radii, tilt and sweep, with the ringed-planet sample
- [ ] [T-379](../tasks/T-379-the-rounded-rect-node.md) — A rounded_rect node draws a stroked or filled rounded rectangle, turned about its centre, with the bezel sample
- [ ] [T-380](../tasks/T-380-drawn-graphics-seen-in-patina-s-scenario.md) — Patina's scenario draws the four drawing samples in every swatch view, and holds 512 and 2048 to one layout

## Notes

### Refactor pass

Edited: the 2048-box-filtered-4x4-against-512 check (RV-68) was written out five times, in `PathNodeTests`, `PathCurvesTests`, `ArcNodeTests` and twice in `RoundedRectNodeTests`. The loop now lives once in `tests/Patina.Graphs.Tests/BoxFilter.cs` (`BoxFilter.Diffs`), and each test keeps its own channels, its own clip-edge accounting (`PathNodeTests`), its own over-count (`PathCurvesTests`) and its own 4-level threshold, so no tolerance or target moved. Looked at and left: `DrawingCore.Evaluate`'s `turnsAboutRect` is still needed (`RoundedRectNode` turns its own mark about its centre), `DrawingParameters` already holds the shared parameter list, check and frame once, and the three nodes' own `CheckParameters` and marks differ. Re-run: `cairn milestone M-48 verify`.

## Retrospective

Written 2026-12-22, before the person's go. The rebase onto `main`, the refactor pass and the review come after it.

**As planned.**

- **Three node types on one drawing core.** `path` (SVG path data, lines in T-376, `C S Q T A` in T-377), `arc` (T-378)
  and `rounded_rect` (T-379) share `src/Patina.Graphs/Nodes/Drawing/`: the shared `rect`, `width`, `fill` and
  `rotation`, `Flattening.Arc`, and `DrawingCore.Evaluate`. A texel outside `rect` is exactly 0 and nothing wraps.
- **Room in `define_graph`** (T-376): its index is the type names alone, and `nodes` gives each type's gist. It is
  3,098 of 3,686 characters with `path` in, a margin of 588 before the later types were added.
- **Content**: the four agreed samples (phosphor-trace, orbits, ringed-planet, bezel) at 512. The person approved each
  base colour PNG before it was committed. Each has a catalogue entry with a worked example that a test runs, and a row
  in `guide/patina/nodes.md` and `guide/patina/samples.md`.
- **The scenario** (T-380): stage group `drawing`, suite `scenario-patina-drawing` (133 s). For each sample it runs
  `check`, compares the 512 export byte for byte, then the sheet, the sphere at 0 and 90, the cube, and a 2048 crop at
  the clip edge with the first texel past `rect` drawn in red. It also runs the size check and the halo check. Each of
  the four breaks fails it.
- **The order held**: T-376 first, then T-377, T-378 and T-379 side by side, then T-380.
- **`cairn milestone M-48 verify`** (2026-12-22): every check passes but `review`, which is written after the go.
  5 of 5 members are done and merged; 49 suites pass, 35 ran and 14 carried. It warns that `CLAUDE.md` is an input of no
  suite.
- **Models:**

  | Member | Model | Agents (calls) |
  |---|---|---|
  | T-376 | Opus 5.5 | 2 (58, 90): one hand-off at the call checkpoint; the second ran 30 calls past it |
  | T-377 | Sonnet 5.5 | 1 (56) |
  | T-378 | Sonnet 5.5 | 1 (46) |
  | T-379 | Sonnet 5.5 | 2 (57, 10): the second rebased and finished again (below) |
  | T-380 | Opus 5.5 (the plan's note; the opening table had Sonnet) | 2 (62, 56): one hand-off at the call checkpoint |

  Frame reviews ran on Sonnet 5.5, except T-380's on Opus 5.5. Sonnet held on the three node members with no
  rework of their code. Each found and measured the curve-flattening miss itself.

**Not as planned.**

- **The coverage rule changed.** The plan held centre sampling and the 4-level size figure. They could not both hold.
  - Under centre sampling the drawn masks missed the figure by up to 128 levels, at the clip edges and where lines
    cross.
  - The person ruled S (T-376 round 2): a texel at an outline or at `rect`'s edge takes the mean of 8 x 8 samples, and
    the clip is by area. 4 x 4 left the trace at 4.5 levels.
  - The person also ruled which outputs the figure holds, over two rounds. Option A (round 1) holds it on the drawn
    masks, not on `base_colour`. G1 (round 3) takes `glow` out too and holds it only to its PNG, since blur at a
    5-texel radius misses by 4.75 levels by itself.
  - The figure was never widened.
- **The flattening bound changed** from 1/4 to 1/256 texel (`Flattening.Tolerance`, T-378).
  - At 1/4 a filled circle missed the size figure by 67 levels, the orbits by 69 and bezel's corners by 48. 1/64 still
    missed.
  - All three node members found it. T-378 landed it in the shared core.
  - **The ruling is Waystone's filter's, not the person's**, for the person to confirm or overturn. The filter judged
    1/4 a means and not a ruling, and asked for the time.
  - Orbits through `export` in the Debug build takes 5.9 s at 2048 and 126 s at 8192, about 2.5 times one planks
    output there. The person judged the time fine (T-380 round 1). There is no figure from before the change.
- **The cube checks changed** (T-380).
  - Bezel's cube had 21 pixels past the dark limit, on a mip-blur ramp at the top face's grazing angle. The first
    agent's reading, that they lay on the silhouette, was wrong.
  - The person ruled A: a pixel is judged only with all four neighbours on its own face. This is in the shared
    `SwatchCubeCheck`, so the older cube checks judge the same way.
  - A alone did not clear bezel's cube, so the person ruled D (round 2). For the drawing cubes only, a texel of the
    other class within twice the footprint keeps a pixel out of the check. Bezel's top face now judges 2,342 pixels
    where it judged 3,218.
- **T-379's first `finish` reported success and did not land.** Its branch ended at `cairn: finish T-379`, unmerged,
  on a base without T-377, which landed at the same time. No log was kept to say why. A second agent rebased (a
  `NodeCatalogue.cs` conflict, both sides kept) and finished it, and the merge was checked on `origin`. The briefs after
  that asked each member to confirm its merge on `origin`.
- **Choices members made that the spec did not settle**, reported here and not ruled:
  - T-376 adds a levels step (0..1 to 0.1..0.95) before phosphor-trace's gradient map, so `check`'s 20..245 rule
    passes. The person kept it.
  - T-377 refuses run-together arc flags (`101`), which SVG allows. It has its own series `Angle` and no `Pow`, because
    the engine-free guard bans `Atan2` and `Pow`.
  - T-377's transfer Bézier leaves the inner orbit and crosses the outer. The person asked about it in round 1 and
    approved it in round 2.
  - `ArcNode` and `RoundedRectNode` sit in `Nodes/` beside `PathNode`, not in `Nodes/Drawing/`.
  - T-379 added an optional `turnsAboutRect` to `DrawingCore.Evaluate`. `rounded_rect` turns about its own centre, not
    `rect`'s.
  - T-380 reaches the drawn masks with `edit_graph` during the run, so the samples carry no test outputs.
  - The u-mirror break is required on the sheet only (below).

**Never verified.**

- **The sphere cannot tell a mirrored drawing.** A u-mirrored sample still correlates 0.86 to 0.97, against a rule of
  0.6, so the u-mirror break is caught on the sheet only. The person was not asked.
- **Speed.** 8192 was timed for phosphor-trace (9.7 s, 618 MB in Release) and orbits (126 s in Debug) only. The cost
  of 8 x 8 sampling and of 1/256 flattening was measured on no other graph. The 8192 export of orbits was taken out of
  the suite (257 s against its 300 s guard). Bezel and ringed-planet were never exported at 8192.
- **Rule A's effect on the older cube checks.** They pass in `scenario-patina`, but their per-face counts were not
  compared with the earlier ones.
- **The frames.** No T-380 agent opened a frame itself; an Opus subagent judged them and the person saw the contact
  sheets. Its nits were left: the phosphor trace shows straight segments at 2048, and each sheet panel also holds a
  sphere cell.
- **The half ellipse against `path`'s `A`.** T-378's test compares against hand-worked points, because T-377 had not
  landed. The direct comparison was not added.
- **Export through Carve.** No drawing graph was exported or baked through a Carve graph slot. `server-regression`
  ran in the milestone's verify and passed.

**Known and left.**

- **Blur at small radii misses RV-68's 4 levels across sizes** (T-376: 4.75 levels at a 5-texel radius). Not filed, for
  the person.
- **Worktree folders** `D:\Repos\carve\branches\task\T-376` to `T-380`: each `finish` could not remove its folder,
  because a shell was in it. Git no longer has them, so they can be deleted by hand.
- **Files written outside the worktrees**: `D:\Repos\carve\verify-t379.log`, `C:\temp\t376`, `/tmp/v377.txt`, and logs
  in `%TEMP%`. The review files are in `G:\My Drive\artifacts\carve\M-48\`.
- **Test report** (`cairn test report --since 2d`, a window that holds other work too):
  - one flaky run each in `server-unit` (T-302's kind), `core-timing` (B-23) and `patina-unit`. The `patina-unit` one
    was not traced.
  - `scenario-patina-drawing` failed twice and was flaky once; those are T-380's runs while its cube rule was still
    being settled.
  - `patina-regression` is the costliest suite again and caught nothing.
  - Nothing new was filed: the flakes are already tracked, and the `patina-unit` one has no log here to file from.

**For the next plan.**

- **Measure a rule before binding it.** The size figure, centre sampling and the 1/4 bound were each set at planning
  without a measurement. Two of them gave way in the first member, and the flattening bound in all three later ones.
  Before the plan binds a sampling rule and a tolerance together, it should measure one sample at both sizes.
- **Plan shared-core changes as their own step.** Three members needed the same fix to the shared core at the same
  time. One landed it; the others had already worked round it, and their brief was changed mid-run.
- **A failed `finish` can read as a success.** Have every brief check its merge on `origin`, as the later ones did.
- **Name the time budget.** The suite's 300 s guard, not a plan, decided that 8192 drawing exports stay out of the
  scenario.

**After the go** (2026-12-23).

- **Rebase onto `main`** (Sonnet 5.5): 207 new commits, among them M-47's `text` node. Eight files conflicted and
  each kept both sides. `define_graph`'s index stays names-only with `text` in it. Nothing broke.
- **Refactor pass** (Sonnet 5.5): the 2048-against-512 box-filter check, written five times, is now `BoxFilter.Diffs`.
- **Review**: three rounds, every reviewer Opus 5.5.
  - **RV-212** had three reviewers, split by area: the core and nodes, the scenario and its shared checks, and the
    whole diff. They found 13 findings. One was answered by the person's ruling to keep the drawing cubes' 150 / 60
    classes. The other 12 were fixed:
    - a fill lost its area at the top and bottom of `rect`;
    - `path` had no bound on coordinates. Under the person's ruling "both limits", it now faults past ±16 UV and past
      4,194,304 flattened points, checked at 8192;
    - T-378's arc-against-`A` test is added;
    - older cubes are classed by red at 128 again, and only the drawing cubes use luma;
    - every drawing check is now shown failing;
    - stale texts are corrected.
  - **RV-213** had one reviewer and 4 findings, all fixed: `A`'s radii are checked after F.6.6 scales them; the
    border check could not fail on a wrap and is replaced by a wrap check on the export with the rect opened; the ring
    break shares its check; and a class count was wrong. Both rulings for this round were **Waystone's filter's, not
    the person's**: fix both now.
  - **RV-214** had one reviewer and one finding: the scaled-radius check refuses some flat arcs whose points stay
    within ±16. It was answered with no change, by **Waystone's filter's ruling, not the person's**: the limit is on
    the scaled radii, and the refused arcs lie far off the image.
- **For the person to confirm or overturn**: the filter's three rulings, the 1/256 flattening tolerance (T-378), "fix
  both now" (RV-213) and "the limit is on the scaled radii" (RV-214).
- **Never verified after the go**: the new wrap and ring breaks were seen failing only in the queued job's log
  (J-20261223-204723-6479a5), and no frame of that run was looked at. `scenario-patina-drawing` runs in about 151 s,
  the mean of four runs; no single run was timed. `path`'s check now flattens at 8192 on every define and edit, which
  was measured at about 130 ms and 134 MB for a 590-cubic `d` and nowhere else.
- **For the next plan**: the coordinate limit took three review rounds, because it was set at review time and not at
  planning. A node that takes free coordinates should have its reach and point budget decided in its plan.

