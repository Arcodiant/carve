# Unreleased

- T-335: The Core measures between placed parts: a ray cast through the model, the shortest distance between two parts with its nearest points, and the clearance from a part to its nearest neighbour
- T-337: A model keeps named relationships between parts (rests_on, centred_on, clear_of, symmetric), declared by relate and dropped by unrelate, kept through edits and undo and saved in the Carve file
- T-336: The Core measures how far one part moves along an axis before it touches another (negative when they already cross) and whether two parts cross or one lies inside the other
- T-338: measure gives the distance, gap, overlap or clearance between parts with the points they come from, and cast_ray lists what a ray through the model hits
- T-339: Every model change reports which declared relationships are broken, which it broke and which it fixed; check and get_parts report them too, with the rover sample that declares six
- T-340: scenario-measure declares the rover's relationships through the tools, measures and casts rays worked from the geometry, breaks two relationships by edits and saves the related rover
- T-341: A fresh agent declares a part tree's relationships from a brief with carve's tools alone, and finds and fixes a planted part that floats 3 mm
