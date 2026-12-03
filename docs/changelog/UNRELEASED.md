# Unreleased

- T-284: wall builds a wall with rectangular openings at the origin, wound outward, with UVs in metres, as a tool and a script statement
- T-283: A mesh may be marked interior, a closed shell wound inward to be seen from inside, which check accepts and Carve file version 12 keeps
- T-285: prism pushes a flat outline with holes out to a depth, wound outward or inward, with UVs in metres, as a tool and a script statement
- T-286: sweep carries an outline along a path, open or closed, wound outward or inward, with UVs in metres, as a tool and a script statement
- T-298: Surfaced by T-284: a wall's part-local metre UVs put front and back in the same range, so check warns every face overlaps another and bake refuses. Decide whether check/bake should treat overlap on metre UVs differently.
- T-287: Fresh agents build a doorway, a beam and a niche from a brief with wall, prism and sweep alone, and recover from a planted fault
