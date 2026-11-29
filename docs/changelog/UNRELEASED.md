# Unreleased

- T-209: primitive makes a box, cylinder, cone or UV sphere with segments and rings, seams marked and UVs unwrapped, under a name as define_mesh does, and answers define_mesh's report
- T-211: mirror copies faces across an axis plane, welds the vertices on the plane, appends the new ids in source order with loops reversed, and carries UVs, colours, groups and seams
- T-210: rotate turns vertices, edges or faces about an axis by an angle in degrees and scale scales them per axis, both about a pivot (default the selection's bounds centre), keeping every id as move does
