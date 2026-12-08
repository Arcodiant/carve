# Unreleased

- T-288: A script declares part functions, whose bodies call tools and may place children, and places what they return with place; calls are keyed by function and arguments
- T-289: A part may be marked keep and carry a UV offset, and the record of a run keeps each part's call key, in Carve file version 13
- T-292: export mode scene writes every part as a named glTF node, keep gives a part its node in the default export, instances share one mesh and an offset instance gets its own
- T-290: run_script builds each part function's call at the origin and places it, a repeat call with equal arguments as an instance, children named placement/child
- T-291: A rerun rebuilds only the parts whose function or arguments changed, and keeps the rest as they were
- T-293: samples/stone-room.carvescript builds the stone room from its part functions, and scenario-room runs it, checks its tree, reruns one function and saves it
