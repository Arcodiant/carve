# Unreleased

- T-356: Bulge.Apply in Carve.Core moves a face selection along one axis by a membrane solved over its outline, zero on the rim, with profile dome or smooth and a signed depth or rim angle, keeping ids, UVs and materials
- T-357: bulge {faces|group, depth|rim_angle, profile, axis} bends or dishes a selection with its rim fixed, in one undo step, with its help entry, guide section and the CRT face and key top samples
- T-358: scenario-cuts builds the CRT face through the tools, bulges its glass 4 mm, checks the depth and the fixed rim after save and reopen, and shows it in seven frames worked from the geometry
- T-359: scenario-cuts builds the key top through the tools, dishes it 0.7 mm, checks the depth and the fixed rim after save and reopen, and shows it in six frames worked from the geometry
- T-393: scenario-cuts shows the CRT face's bulge and the key top's dish in a section frame each: the piece plane_cut through x = 0, seen edge-on from +x, its cut edge held to the predicted curve by a ray test, then undone
- T-395: scenario-cuts is split into suites that each stay under two thirds of their timeout, the bulge stage and the dish stage each in a suite of their own, their section frames inside them
