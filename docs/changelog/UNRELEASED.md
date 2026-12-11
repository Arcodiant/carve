# Unreleased

- T-288: A script declares part functions, whose bodies call tools and may place children, and places what they return with place; calls are keyed by function and arguments
- T-289: A part may be marked keep and carry a UV offset, and the record of a run keeps each part's call key, in Carve file version 13
- T-292: export mode scene writes every part as a named glTF node, keep gives a part its node in the default export, instances share one mesh and an offset instance gets its own
- T-290: run_script builds each part function's call at the origin and places it, a repeat call with equal arguments as an instance, children named placement/child
- T-291: A rerun rebuilds only the parts whose function or arguments changed, and keeps the rest as they were
- T-293: samples/stone-room.carvescript builds the stone room from its part functions, and scenario-room runs it, checks its tree, reruns one function and saves it
- T-295: The stone room exported in scene mode is read back through the engine's loader node by node and drawn in Scry from inside
- T-296: Fresh agents build a room from a brief with part functions, recover from a refused mirror, then change one function and see every instance follow
- T-294: scenario-room shows the stone room in cutaways, from below and close on its window, door and niche, every pixel worked from the geometry
- RV-157: `part` is now a reserved word in scripts, so a script that used it as a name is refused; it still names a field after `.` (`r.part` on define_part's result); an export of a file named like a part that gets its own node (any part in scene mode) is refused, naming the part. A part argument that is not a finite number, or holds a lone surrogate, is refused at the part call's line
