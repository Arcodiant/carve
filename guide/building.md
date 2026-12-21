# Building, versions and test suites

The version comes from the `vX.Y.Z` git tags (MinVer): a tagged commit is `X.Y.Z`, a later one
`X.Y.(Z+1)-alpha.0.N`. A clone without the tags builds as `0.0.0-alpha.0`; fetch them.

At start, carve and patina each read the repo's tags on GitHub once, in the background
(`GET https://api.github.com/repos/Arcodiant/carve/tags?per_page=100`, unauthenticated, 3 s timeout).
When a `vX.Y.Z` tag is newer than the running version, the next tool result that is not
an error carries one extra line saying so, and carve's `help {}` ends with it. A failed
check says nothing to the agent and leaves a line in the log. `UpdateCheck=false` (the
environment variable, or `--UpdateCheck false`) turns the check off; the tests and the
scenario scripts run with it off.

The two unit suites in the [README](../README.md#build-and-test) need no GPU and are what CI runs. `tests.json` lists every
suite, its tier, its command and the files it reads, and `cairn test list` prints
them with the device each needs and about how long it takes. By tier:

- unit, no GPU: `core-unit` and `server-unit` (the two in the README),
  `graphs-unit` (the mesh-input graph nodes and bakes), `patina-unit` (patina's
  graphs and its server), and the acceptance projects' checks that need no
  round folder: `weathering-unit`, `model-script-unit`, `parts-functions-unit`,
  `generators-unit`, `measure-unit` and `layers-unit`.
- regression, no GPU: `core-regression`, `core-timing` (run alone, in Release),
  `graphs-regression` and `patina-regression`.
- regression, on a Vulkan device: `server-regression`, `viewer-cube`, and the
  scenarios under `scenarios/`, each a run through the real server:
  `scenario-cube`, `-sky`, `-rig`, `-crate`, `-uvs`, `-shed`, `-export`,
  `-character`, `-soft`, `-materials`, `-planks`, `-weathered`,
  `-weathered-sizes`, `-layered`, `-cuts`, `-shapes`, `-stairs`, `-room`,
  `-replay`, `-measure`, `-parts`, `-morph`, `-gatehouse`, `-orcward` and
  `-bakes` on carve, and `scenario-patina`, `scenario-patina-library-1` and
  `scenario-patina-library-2` on patina.

`scripts/verify.ps1` is the old whole run (build, every test project and the cube
scenario); the suites above have replaced it.
