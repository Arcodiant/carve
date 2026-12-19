---
description: >-
  check (MeshHealth) does not nest shells, so a shell wound inward inside an outward one is reported as inside-out instead of as a cavity
---
# B-28 — check calls the cavity of a solidified closed mesh inside-out

**Status:** Open

**Severity:** Major

**Milestone:** — (off-milestone)

## Symptom

Found by T-313, met by T-314. Solidify a unit cube at thickness 0.1 and offset -1 (T-313's hollow cube: 16 vertices, 12 faces), then `check`: its only problem is `inside-out` on `shells[1]`, the cavity's shell, although the model is correct (an outer shell and a cavity inside it). An agent that solidifies a closed mesh is told its model is broken. T-313's `### As built` records it (departure 2, line 83); T-314 documents it in `solidify`'s description and `help`, and `SolidifyToolTests` pins it.

## Cause

`MeshHealth` judges each closed shell alone by its signed volume and does not nest one shell inside another, so a shell wound inward inside an outward one reads as inside-out instead of as a cavity.

## Fix

Teach `check` nested closed shells: a shell wound inward that lies inside an outward one is a cavity, not `inside-out`. The interior flag (T-283) and RV-20's inside-out threshold must keep working. Changing `check` is for the person to plan. When fixed, update `A_solidified_closed_mesh_is_hollow_and_check_reports_only_its_inner_shell_as_inside_out` in `SolidifyToolTests` and the lines about it in `solidify`'s description, its help entry and `guide/cutting.md`.

## Verified by

Not yet.
