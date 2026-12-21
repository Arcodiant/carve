namespace Carve.Server;

/// <summary>
/// help {"topic":"scripts"} (M-34, T-232; M-35, T-246): the .carvescript language, what save_script writes, and how run_script
/// runs one, with the sample staircase as its worked example.
/// </summary>
public static class ScriptsTopic
{
    /// <summary>samples/stairs.carvescript, LF line ends; a test holds the sample to it and runs it as written.</summary>
    public const string Stairs =
        "# A straight staircase (M-35's sample): one solid block per step, each from the floor to its tread, a mesh step1 to stepN.\n"
        + "# Run it as run_script {\"path\":\"stairs.carvescript\",\"params\":{\"steps\":12}} to change the count with no edit.\n"
        + "param steps = 8\n"
        + "param rise = 0.18\n"
        + "let going = 0.28\n"
        + "let width = 1.0\n"
        + "\n"
        + "# The eight corners of the box from x0 to x1 along x, the floor to top along y (up), 0 to deep along z.\n"
        + "fn corners(x0, x1, top, deep) {\n"
        + "  return [[x0, 0, 0], [x1, 0, 0], [x1, top, 0], [x0, top, 0], [x0, 0, deep], [x1, 0, deep], [x1, top, deep], [x0, top, deep]]\n"
        + "}\n"
        + "\n"
        + "for i in 0..steps {\n"
        + "  # Step i + 1 runs one going further out and stands one rise higher than the step before.\n"
        + "  define_mesh(name: \"step\" + str(i + 1), vertices: corners(i * going, (i + 1) * going, (i + 1) * rise, width), faces: [[0, 3, 2, 1], [4, 5, 6, 7], [0, 1, 5, 4], [3, 7, 6, 2], [0, 4, 7, 3], [1, 2, 6, 5]])\n"
        + "}\n";

    /// <summary>T-290: the part functions example, LF line ends; a test runs it as written on an empty model.</summary>
    public const string Parts =
        "# A joist placed three times (one mesh, two instances) and a window with a glass child.\n"
        + "part joist(length) {\n"
        + "  primitive(kind: \"box\", name: \"joist\", size: [0.2, 0.25, length])\n"
        + "}\n"
        + "part pane(w, h) {\n"
        + "  primitive(kind: \"box\", name: \"pane\", size: [w, h, 0.01])\n"
        + "}\n"
        + "part window(w, h) {\n"
        + "  primitive(kind: \"box\", name: \"sill\", size: [w + 0.2, 0.05, 0.2], centre: [0, -h / 2, 0])\n"
        + "  primitive(kind: \"box\", name: \"head\", size: [w + 0.2, 0.1, 0.2], centre: [0, h / 2, 0])\n"
        + "  place(part: pane(w, h), name: \"glass\")\n"
        + "}\n"
        + "for i in 1..4 {\n"
        + "  place(part: joist(4), name: \"joist_\" + str(i), translation: [i, 2.875, 2])\n"
        + "}\n"
        + "place(part: window(1.2, 1.4), name: \"window_north\", translation: [2, 1.7, 0])\n";

    /// <summary>What the part functions example's run answers in parts, as a test checks it.</summary>
    public const string PartsCounts = """{"built":3,"owners":3,"instances":2,"empties":0}""";

    /// <summary>The topic's calls of the staircase, each run as written by a test.</summary>
    public const string StairsDefault = """{"path":"stairs.carvescript"}""";

    public const string StairsTwelve = """{"path":"stairs.carvescript","params":{"steps":12}}""";

    public const string Text =
        "A .carvescript is a script a person or an agent can read and edit: tool calls, and a small language around them.\n"
        + "Tool calls: tool(name: value, name: value), each value one JSON value or an expression; a literal keeps its text (0.1, -0, 1e3 reach the tool as written), a computed number reaches it as its shortest round-trip text. "
        + "Tool and argument names are [a-z_][a-z0-9_]*; a statement is on one line or spread over several; line ends are LF (CRLF is read too). A malformed script is refused with its line and column.\n"
        + "The language: # starts a comment to the end of the line; param name = literal (a number, string or bool, before every other statement; run_script's params set it, and it may not be reassigned); "
        + "let name = expr (block-scoped, may be reassigned with name = expr); let r = tool(...) binds r to the tool's result at verbosity full (r.faces, r.meshes[0].name); "
        + "for i in a..b { } (b exclusive, whole numbers); if cond { } else { }; fn name(args) { ... return expr } (sees only its arguments, other fns and built-ins; may not call a tool). "
        + "Numbers are doubles with + - * / %, comparisons and and/or/not; + joins two strings or two lists, and a string + a number is refused: use str. Lists are immutable. "
        + "Built-ins: len(x), sin, cos, sqrt, floor, round, abs (one number each), min(a, b), max(a, b), push(list, v) (a new list), pi(), str(x) (a number, string or bool as text: str(3) is \"3\"). "
        + "A whole run, nested scripts included, has a budget of 1,000,000 steps and 250,000 faces (those of the meshes the run created), and a value cap: a string of at most 1,000,000 characters, a list of at most 1,000,000 items, and a tool given at most 100,000,000 characters of JSON, 64 deep (the caps are the person's rulings, 2026-11-29 and 2026-11-30); passing one is refused, naming the budget and the line, and keeps nothing.\n"
        + "What save_script writes: the calls that made an undo step, in order, as called: define_mesh, every edit, define_*, set_*, open, clear, run_script and the rest that change the model; never save, export, bake, check, render, help or a query, and never save_script. Each value is the JSON the call sent, with a left-out mesh filled in: a call that left out mesh while the model had one mesh is written with mesh: \"<name>\" first, so the script means the same on a model with more meshes (open is written as sent: a left-out mesh there is the whole model). "
        + "A run_script is written as one statement, run_script(path: ..., params: {...}) or run_script(source: \"...\", params: {...}), not the statements it ran; when the script's bytes have changed since the run, save_script warns, naming the file, since a replay will not match until it is put back. "
        + "undo takes the call it undid out of the list. clear and a whole-model open start the list again, so a script written after one starts with it, as does a run of a script holding one; a fresh session's script starts with no clear(). The list is this session's only: it is not in the .carve file and save does not touch it.\n"
        + "Paths: each file a call read (open path, define_target file, define_material's texture fields and their graph, displace's graph, run_script's path) is written as the path from the script's folder to the file, with / separators, so the script and its files can move together; "
        + "a file with no such path (on another drive) refuses the whole save, naming the call, its place in the list and the argument, and nothing is written. "
        + "Ids are literal: a statement names the faces and vertices the call named, and an earlier edit that changes the topology (extrude, loop_cut, delete) shifts the ids a later statement means. "
        + "So give any faces, vertices or edges argument as a select query in place of its ids, e.g. move(faces: {\"where\": \"normal.y > 0.9\"}, by: [0, 0.5, 0]): "
        + "it is matched on the target mesh when the statement runs, the script keeps the query, and one matching nothing is refused, naming the argument.\n"
        + "Running: run_script {\"path\":\"x.carvescript\"} runs the script on the current model, each tool call a direct call of its tool with the same checks; a script starting with clear() or open(...) rebuilds the model, one that does not adds to it. "
        + "run_script {\"source\":\"clear()\\ndefine_mesh(...)\"} runs the text given, at most 1,000,000 characters, as a file's would run, with carve's working directory as its folder; path and source are exactly one; a source given in the call records nothing, so its meshes are hand-made after it; a run_script(source: ...) statement in a file runs as though its text stood in that file, its meshes recorded under the file; relative paths inside a source are kept as written, so a saved script with one resolves them against carve's working directory. "
        + "A relative file argument resolves against the script's folder. Any tool that changes the model may be a statement, and so may run_script: its path resolves against the calling script's folder, scripts nest at most 8 deep, and a cycle is refused naming the chain (a.carvescript > b.carvescript > a.carvescript). "
        + "undo, save, save_script, export, bake, render, render_glb, select, section, check, help and the get_ tools are refused before anything runs, as is a tool carve does not have. "
        + "It is all or nothing: a malformed script (line and column) or a statement that fails (line, tool and the tool's message) leaves the model, undo history and this list as they were. "
        + "A run is one undo step, undone as \"run_script\", so explore with calls, then save_script to keep the steps, edit, clear and run again.\n"
        + "Reruns and ownership: every run records in the model its script's path, SHA-256 and params and the meshes it made, each with a content hash (a nested run records its own under its own path; save writes the record). "
        + "A statement that changes or deletes a mesh the run did not make is refused, naming the line and the owner: line 12: define_mesh: 'post_3' was made by hand, not by this script, or was made by fence.carvescript. "
        + "The meshes an earlier run of the same script recorded count as the run's own, so a rerun may redefine them; at its end those it did not make again are removed and its record entry replaced, and the result gives replaced and removed. "
        + "A rerun that would remove a mesh a part still points at is refused, naming the part. A recorded mesh edited by hand since is still replaced, and the result warns that its hand edits were lost; undo takes the whole rerun back. "
        + "A script that runs clear() or a whole-model open replaces everything and records every mesh it made after it. A script may change a mesh a script it ran made earlier in the same run; the mesh stays recorded under that script, so the change reads as a hand edit. "
        + "detach {\"meshes\":[...]} cuts meshes loose from the record, hand-made from then on, so a rerun leaves them alone and is refused if it would make them again (a placed part's mesh loses its placement; its instances stay the script's); it may be a statement. "
        + "To clear a hand-made mesh out of a script's way, call delete_mesh {\"mesh\":\"post_3\"} before the run (or as a statement before the script makes that name); it refuses a mesh a part uses. "
        + "save_script ends with detach(meshes: [...]) naming every mesh no run recorded, in the model's order, so a replay records what the session recorded and no more; a hand-made one its whole-model open brought in and no later call changed is left out, as the open brings it in again. "
        + "A whole-model open names in out_of_date each recorded script that is missing or has changed, with its meshes, and reruns nothing.\n"
        + "Part functions: part name(a, b = 1) { tool statements } declares a part whose body builds its geometry at the origin, and place(part: name(...), name: \"joist_1\", parent: ..., translation: ..., rotation: ..., scale: ..., uv_offset: ..., keep: ..., moves: ...) places it, the one statement that is not a tool; "
        + "its arguments are define_part's, name required, and parent names a part placed earlier by the same script outside any body, or, in a body, one placed earlier in that body. "
        + "The first place of a call builds it: every mesh its body makes is joined, in the order made, into one mesh under the placement's name, at the placement's translation, rotation and scale. "
        + "Each later call with equal arguments, equal by value (1.20 is 1.2), is an instance_of that first placement and builds nothing, so the geometry is kept once and the face budget counts it once; a body that makes no mesh places an empty part. "
        + "A body may place children, named placement/child (window_north/glass) under the placement; a repeat call's children are instances of the first call's, its empties copied. "
        + "Refused, naming the line: in a body, open, clear, run_script, define_part, delete_mesh, detach, keep_level, define_lod, delete_lod, set_collision, relate, unrelate and the skeleton, weight, clip and target tools (before anything runs); a file read in a body (a define_material texture, displace's source graph: a part function does no I/O); a placement name holding /, or placed twice; a scale component below 0 (a mirrored part is a second part function, or mirror inside the body); "
        + "a material a body defines under a model material's name, defined differently (one it defines new joins the model's); interior and outward meshes in one body, naming both. "
        + "Placed parts are recorded with the run (name, function, args, call key, instance_of) and are the run's own, as its meshes are: a placement may replace a part only its own script placed, and a rerun removes those it does not place again. "
        + "A rerun builds only the placements whose call key changed. One whose key is its recorded placement's, its owner's mesh unedited since, keeps its mesh and part without running the body, its transform, uv_offset, keep and parent applied as written; "
        + "a key whose body placed children, or defines a material, runs that body again, its unchanged children still kept; an owner's mesh edited by hand is rebuilt, with the lost-edits warning. Either way the model is byte for byte the same script's run from clear, its meshes, parts and materials in that order, save what the script does not own, which stays: a hand-made mesh, material or part, and, in a script that does not start with clear(), a material it once defined and no longer does. "
        + "A rerun's result adds rebuilt and kept, the placement names (past three, a count and the first three, unless verbosity is full), and parts.built counts only the keys built. "
        + "run_script's result adds parts {built, owners, instances, empties}, the call keys built and the placements by kind; each owner's mesh is reported under meshes. Example, on an empty model:\n"
        + Parts
        + "builds the meshes joist_1, window_north (sill and head joined) and window_north/glass; joist_2 and joist_3 are instances of joist_1, and the result's parts is " + PartsCounts + ".\n"
        + "Example, the sample staircase (samples/stairs.carvescript):\n"
        + Stairs
        + "run_script " + StairsDefault + " builds step1 to step8, each a closed box of 6 faces, step8 from [1.96, 0, 0] to [2.24, 1.44, 1]; "
        + "run_script " + StairsTwelve + " builds step1 to step12.\n"
        + "Example, define_mesh's unit cube then extrude of face 1, written by save_script {\"path\":\"cube.carvescript\"}:\n"
        + SaveScriptTool.WorkedFile;
}
