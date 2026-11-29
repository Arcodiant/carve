# Unreleased

- T-244: The Carve file records which meshes a script made, with the script's path, hash and parameters, as version 11, written only when there is such a mesh
- T-243: Carve.Core.Scripts reads M-35's language, a superset of M-34's statement format, into a tree, with line- and column-accurate errors
- T-245: Scripts run with variables, loops, functions, named results and parameters under a fixed step budget, deterministically, in Carve.Core
- T-246: run_script runs M-35's language with params given in the call, a face budget, named results and nested run_script statements, and the staircase sample
- T-247: A rerun of a script replaces the meshes it made and leaves the rest alone, warns on lost hand edits, detach frees a mesh, and open names stale ones
- T-249: The checks, round folder and negatives for M-35's fence acceptance run, shown catching every planted break on a reference round
- T-261: A new tool delete_mesh removes one whole mesh by name, so an agent can drop a hand-made old attempt before a script makes that name
- T-248: A scenario runs the staircase sample at 4, 8 and 12 steps beside a hand-made landing, seen from two views with every pixel worked from boxes
- T-250: Fresh agents on Opus 5.5 and Sonnet 5.5 write a fence script from a brief, then meet a changed brief by parameters alone
