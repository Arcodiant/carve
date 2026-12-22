# Unreleased

- T-327: A model holds LODs as cuts through its part tree (a part or a depth to a kept level, or a part dropped), each with a triangle budget, and the level its collision mesh comes from, saved in the next free Carve file version
- T-328: Agents define and delete LODs and mark the collision level through the tools, and get_parts and check report each LOD's triangles against its budget and every collision part a hull cannot take
- T-329: render draws an LOD, and with compare draws LOD0, the LOD and their silhouette difference side by side, with the share of pixels lost and gained in the caption
- T-330: export writes each kept node's LODs as sibling <node>_LODn nodes that Empyrean loads as LOD groups, and the collision level as <stem>_collision.glb, one node per part
- T-392: render_glb draws only LOD0 of an exported file that carries an LOD chain, where today it draws every level on top of the others
- T-333: A round folder, brief and checks by numbers for a fresh agent who gives a part tree three LODs within budget and a collision mesh, with the checks shown failing broken copies
- T-331: The rover refined to a third level through the tools, given three LODs within budget and its blockout as collision, and seen at every LOD and in comparison renders, saved as samples/rover-lods.carve
- T-332: The rover's LOD chain and collision file exported, each level drawn by the viewer through the engine's LOD group load, and Scry scenes that place the groups at three distances
- T-334: Fresh agents, given only the tools and help, give a part tree three LODs within budget and a collision mesh and export the chain, and the round is checked and reviewed
- B-49: The windmill's Hut blockout (level 0) in the LODs acceptance start model is wound inward, so agents saw it and never met the convexity plant; turn it outward and run the acceptance rounds again
- B-53: Fix RV-189's docs, tracker and acceptance findings on M-12: the guide's stale render_glb paragraph, scripts and tools rows, CLAUDE.md's Layout, members' Verify lines, and an acceptance check for brief item 3 run again on the kept rounds
- B-52: Fix RV-189's code findings on M-12: convexity measured far from the origin and on inward-wound parts, hull queries into Core, the overlap warning for every separately loaded part, export's partial-write message, render_glb's strip failing on files SharpGLTF cannot read, and the tests that would not fail
- B-54: RV-191's findings: export's overlap warning reason and check's description
