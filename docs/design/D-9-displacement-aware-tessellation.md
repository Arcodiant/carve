---
description: >-
  Where adaptive refinement lives, its error measure and tolerance, and how the vertex budget works when the count cannot be predicted
---
# D-9 — Displacement-aware tessellation

**Status:** Accepted

**Raised by:** a discussion with the person, 2026-12-01. `tessellate` places vertices without regard to the height
field `displace` reads later, so detail is lost, features come out jagged, and flat areas carry vertices for nothing.

## Intent

When a surface is displaced, its vertices are placed where the height field needs them and its edges run along the
field's features, so a displaced surface holds the field's detail for as few vertices as that detail needs.

## Decision

### Refinement is driven by height error, in metres

**Certainty:** Leaning · **Strictness:** Rule

A triangle is split where the displaced field, sampled inside it (edge midpoints and centre at least), departs from
the flat triangle through its displaced corners by more than `tolerance`, a distance in metres. `max_edge` stays as
a cap on edge length and a new `min_edge` is the floor below which nothing is split.

**Alternatives:** a tolerance relative to `amount`, or to the field's range (0 to 1); curvature of the field rather
than error against the flat triangle.

**Would change if:** agents find a metric tolerance hard to choose across models of very different sizes.

### The selection's border is shared, and nothing outside it moves or splits

**Certainty:** Settled · **Strictness:** Invariant

As T-237 and T-238 hold today: a point added on a border edge goes into the neighbour's loop, the neighbour is not
otherwise changed, and with `pin_border` no border vertex moves. Flips (T-275) never flip a border edge, and
decimation (T-277) never moves or removes a border vertex.

**Enforced by:** each task's Core tests on the M-42 fixture (neighbours unmoved and unsplit, mesh closed).

## Open questions

### Where refinement lives

**Certainty:** Open · **Strictness:** Rule

**Options:** (a) `displace` takes a `refine` object (`tolerance`, `max_edge`, `min_edge`) and tessellates and
displaces in one edit; (b) `tessellate` takes the same `source` as `displace` and a `tolerance`, and `displace` stays
as it is. Recommended in the discussion: (a), since where the vertices go depends on the source, and two calls invite
a pair whose sources do not match.

**Decided:** (a), by the person on 2026-12-01 at the start of M-42: `displace` takes `refine`. T-275's flips and
T-276's `feature_level` are reached the same way, on `displace`.

### The vertex budget when the count cannot be predicted

**Certainty:** Open · **Strictness:** Rule

**Options:** (a) the 200,000 hard stop alone, the call refused when refinement passes it; (b) a prediction from the
field sampled at `min_edge` spacing before any work, refused up front as `tessellate` does today; (c) refinement
stops at the budget and reports where the tolerance was not met.

**Decided by:** T-274, put to the person before it lands (CLAUDE.md: ask, don't land).

**Decided:** (a), by the person on 2026-12-01 (T-274's review, round 1): the uniform start at `max_edge` is predicted and
refused up front as `tessellate` does, and refinement is refused, nothing changed, when it would make more than 200,000
new vertices (give a larger `tolerance` or `min_edge`).

### How decimation is reached

**Certainty:** Open · **Strictness:** Guideline

**Options:** a `decimate` tool of its own on a face selection; a step of `displace`.

**Decided:** a `decimate` tool of its own on a `faces` or `group` selection, by the person on 2026-12-01 at the
start of M-42.
