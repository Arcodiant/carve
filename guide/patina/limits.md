# What is slow or bounded

`export` at 8192 evaluates in tiles, one output at a time, so the process stays
under 2 GB (the planks' four outputs peaked at about 0.7 GB), but it is slow,
and most of that is evaluating the graph: the planks' four outputs took 28 to
31 s in a release build and 2.8 to 4.1 minutes in a debug build (168, 233 and
248 s on a busy machine), with each PNG 0.3 to 1 MB. The encode was timed apart
from the call, by a harness that times `PngWriter.Write` of each output to a
file: 0.6 to 1.1 s for all four in a release build, 1.4 s in a debug one, so it
is the encoder's cost, not a share measured inside `export`. A client with a
short call timeout should ask for one or two outputs at a time. `blur` and `distance` are
the slowest nodes at 8192 (about 2 minutes and about 20 s); neither yet meets
the 10 s target for one node at 8192. `swatch` and `check` stop at 2048.

A layered material (carve's [Layers](../materials.md#layers)) is flattened on
its first `render` or `export`: on the crate about 0.8 s at 256, 10 s at 1024
and 148 s at 4096 (2.2 GiB), most of it the masks. A stack at 4096 can run past
a client's 120 s wait.
