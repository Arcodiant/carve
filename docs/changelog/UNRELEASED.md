# Unreleased

- T-387: A graph's exposed parameter may drive a text parameter, so swatch, export and check set a label's string through parameters as they set a number
- T-386: Patina.Graphs takes StbTrueTypeSharp: a .ttf or .otf read for its glyphs and metrics, GPOS pair kerning read in full, and a string laid out in a box as the engine's IFont breaks lines; IBM Plex Sans Bold committed with its licence
- T-388: text draws a string in a named font into an antialiased greyscale mask, laid out and clipped in a UV box; a missing glyph is drawn as .notdef and named in validation's new notes; the legend and screen samples
- T-389: scenario-patina opens the legend and screen samples, relabels them through edit_graph and parameters, shows a missing glyph's note, and compares exports byte for byte with the samples
- T-390: A material's graph slot takes parameters, {graph, output, size, parameters}, set on the graph for its bake, kept in Carve file version 16, shown by get_mesh and check with the graph's notes
- T-391: scenario-labels builds a key labelled A and a screen reading SATURN through the tools, relabels them B and TITAN, saves, reopens and exports; the .glb has no PNG beside it and no extra triangle
