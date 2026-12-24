# Unreleased

- T-399: Patina.Graphs packs named entries into one square texture: deterministic cell rectangles for a size, cell and padding, and every entry that does not fit named in a fault
- T-400: An atlas node packs a nested graph's outputs, once per named entry with its own parameters, into one texture whose cell padding is dilated from each cell's edge; the keycap legend atlas sample
- T-401: scenario-patina opens the keycap atlas, shows it in every swatch view, refuses an atlas too small for its entries, and compares its export byte for byte with the sample
- T-402: A new use_entry tool points a mesh's faces at an atlas entry by name: their UVs are mapped into the entry's cell at render and export, the plastic around them untouched, kept in Carve file version 18
- T-403: use_entry points a part instance at an atlas entry, so instances of one keycap carry different legends; each such instance exports as its own mesh
