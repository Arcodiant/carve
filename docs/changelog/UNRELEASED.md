# Unreleased

- T-313: MeshSolidify gives a mesh an even wall by a thickness and an offset from -1 (inward) to 1 (outward), with rims at its open edges, written on the atomic edits
- T-314: solidify gives a mesh a wall by thickness and offset as an MCP edit tool, with its description, help entry, guide page and samples/mudguard.carve
- T-311: MeshBevel bevels at a vertex with any number of edges, any of them bevelled: each unbevelled edge gets a point slid along it by the width and the corner closes with an n-gon
- T-312: MeshBevel takes segments 1 to 8: more than one makes a quarter-circle round, with a quad patch where three bevelled edges meet and n-gon rings at other corners
- T-315: bevel takes segments and works at any vertex, with samples/crate-bevelled.carve, samples/rover-finished.carve and the smoothing-by-angle recipe in the guide
- T-316: scenario-cuts gains rounds, any-vertex corner and solidify stages, every pixel worked from the geometry
- T-318: A finishing acceptance round folder, its brief, its checks by numbers and the negatives that break a reference round
- T-317: scenario-finish shows the crate and the rover before and after finishing, exported and drawn by the viewer and render_glb, with its load checks
- T-319: A fresh agent on a pinned model finishes an unseen grey-box prop through carve alone, and the round is checked and its frames reviewed
- T-374: scenario-cuts: the corner and solidify frames above the contrast floor
- B-36: RV-175: the edge-mark docs and the finishing round's checks miss what they claim
- B-35: RV-175: solidify and rounded bevels go wrong on curved, folded, touching and non-square corners
- B-37: RV-175: scenario-finish and scenario-cuts checks looser than ruled
- B-38: RV-175: finished samples keep sharp edges soft, and a round's corner patch is outlined hard
- B-46: RV-179: records and checks of the finishing scenarios behind the rulings
- B-45: RV-179: bevel's end-edge text lost, the angle advice too narrow, a named solidify limit refused, guide lists without solidify
- B-48: RV-181: solidify's halving names false limits and slows refusals; the leaf-green ruling restated
