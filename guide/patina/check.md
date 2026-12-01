# Measuring: check

`check` measures outputs as numbers rather than by eye, and lists each problem
with its share of texels, the worst texel and the fix in words. It reports and
never refuses a graph that evaluates. It looks at the open graph (at its size,
at most 2048, with `parameters` if given), or at PNG files given as `files`,
each `{path, role}`; role `metallic_roughness` is a packed `roughness.png` as
export writes it. The rules:

- `base-colour-range`: base colour too dark or too bright for game lighting
  (outside 20 to 245 sRGB, or under 120 for metal), in over 1% of texels.
- `metallic-not-binary`: metallic between 0.1 and 0.9 in over 5% of texels.
- `normal-not-unit`: normals not of unit length.
- `one-value`: a greyscale output of one value, a mask that masks nothing.
- `does-not-tile`: a seam where the texture wraps.
