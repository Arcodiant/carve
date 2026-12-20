# Unreleased

- T-265: A material holds a stack of layers over its own values, each flat PBR values or graph outputs laid through a mask, kept through edits and undo, read back by get_mesh and saved as Carve file version 12, with the layered crate sample
- T-267: Three new carve tools add or replace, reorder and remove a material's layers, each one undo step and one script statement, with worked examples on the layered crate
- T-266: A layer's mask is evaluated on a mesh's UV layout from its faces, a group or material, an occlusion or curvature range and a breakup graph output, with the crate's breakup graphs in samples/graphs
- T-268: render and export flatten a material's layer stack into its slot PNGs, one bake per mesh that wears it, at the largest size the stack names or 1024, re-baked when the mesh, its UVs or a graph change
- T-269: render takes layer {material, name} and show layer or mask, and the uvs look draws a layer's mask, so an agent sees what each layer contributes
- T-270: samples/crate-layered.carve built through the tools: wood, painted planks chosen by select and dirt from occlusion as three layers, in suite scenario-layered with one layer edited and the others shown unchanged
- T-271: Fresh agents layer the wrench's material from the tool descriptions alone, then change one layer without touching the others
- B-25: scenario-replay fails: the replay stage layers a material on a mesh with overlapping UVs
- B-30: RV-165 fixes in the layer tools, docs and scenarios
- B-29: RV-165 fixes in the flatten, masks, bake cache and Core
- B-31: RV-169 fixes: flatten size rounding, cache eviction, LayerImage tests
- B-32: RV-170: the over-cap warning's remedy and what it counts
- B-33: RV-171: the over-cap warning counts a shared bake once per use
- B-34: Bevel's chamfer takes a face mask from one source face
