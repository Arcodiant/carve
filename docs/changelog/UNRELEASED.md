# Unreleased

- T-335: The Core measures between placed parts: a ray cast through the model, the shortest distance between two parts with its nearest points, and the clearance from a part to its nearest neighbour
- T-337: A model keeps named relationships between parts (rests_on, centred_on, clear_of, symmetric), declared by relate and dropped by unrelate, kept through edits and undo and saved in the Carve file
- T-336: The Core measures how far one part moves along an axis before it touches another (negative when they already cross) and whether two parts cross or one lies inside the other
