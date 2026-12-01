# Unreleased

- T-277: Collapse edges of a densely displaced region by quadric error down to a tolerance or face budget, keeping its border so neighbours stay closed
- T-274: Split triangles where the sampled height differs from the flat triangle by more than a tolerance, between min_edge and max_edge, the border still shared with neighbours
- T-275: Choose each triangle pair's diagonal by height error so ridges and valleys run along edges instead of a lattice staircase
- T-276: Contours of the height field at a threshold, traced in UV space, inserted as constraint edges before refinement so hard steps come out crisp
- T-279: Test T-275's flips against the ridge crest traced from the fixture's field, so no edge crosses it where a flip could lie along it, and show a ridge .texgraph in the Cuts frames instead of noise
