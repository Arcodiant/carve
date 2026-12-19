# Unreleased

- T-252: Every mesh edit's output on a corpus of fixtures is pinned as Carve file bytes and its EditResult, a unit-tier guard that the move onto the atoms keeps byte for byte
- T-251: Carve.Core names the atomic edits (a vertex blended or offset, a vertex placed, a face from a source face, an edge split into a chain, removal, a face's loop rewritten) in MeshEditor, each keeping the mesh valid and carrying every layer
- T-255: MeshBevel chamfers edges by a width on the atomic edits alone, with mitres and triangle corners at three-edged vertices and hard rims from a hard edge
- T-253: Move, rotate, scale, extrude, displace and subdivide are sequences of atomic edits, every edit golden unchanged
- T-256: bevel chamfers listed edges by a width, with its description, worked example, help entry and samples/bevelled-block.carve
- T-254: Plane cut, loop cut, knife, tessellate, merge, bridge, delete and mirror are sequences of atomic edits, every edit golden unchanged, and no edit builds a mesh any other way
- T-257: scenario-cuts gains a bevel stage: the bevelled block from four views, in the wireframe and smooth with its hard rims, undone and refused, every pixel worked from the geometry
- T-258: D-8 records what M-39 measured: how much of each edit is atoms and how much geometric decision, and whether a language over the atoms is worth building
