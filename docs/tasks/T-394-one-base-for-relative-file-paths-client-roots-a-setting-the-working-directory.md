---
description: >-
  A relative file path in carve and patina resolves against one base, in a stated order (a set_folder override, the
  client's first MCP root, a Carve:Folder setting, the working directory); get_folder and set_folder show and override it; the tool
  notes say it once in a help topic
---
# T-394 — One base for relative file paths: client roots, a setting, the working directory

**Status:** Open

**Pri:** P2

**Milestone:** — (off-milestone)

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** server-unit, patina-unit, scenario-replay

## Goal

Today a relative path given to a tool resolves against carve's working directory (`ToolPaths.Resolve`,
`Environment.CurrentDirectory`; `Program.cs` passes no `ToolFolder`). That is the folder the client happened to
start carve in, which need not be where the agent is working. Measured on 2026-12-20 with a probe server under
Claude Code 2.1.323:

- Claude Code advertises `roots` (`listChanged: true`) and answers `roots/list` with the session's folder.
- After `EnterWorktree` it answers with the worktree first and the original folder second, while the server's
  working directory stays where it was. So a relative `save` would land in the main checkout, not the worktree.
- It sent **no** `notifications/roots/list_changed` for that move. A cached root goes stale silently.

Other clients may start servers in their install folder or `System32` and may send no roots at all.

This task gives every relative file path one base, chosen in a stated order. It lets an agent see the base and
override it, and says all of this once in the tool notes rather than as a clause per argument.

## Scope

- **The base, in this order**, resolved afresh each time a tool resolves a relative path:
  1. the folder set by `set_folder` in this session, if any;
  2. the client's first root (`McpServer.RequestRootsAsync`, a `file:` URI), asked for on each such call, since
     no change notification can be relied on;
  3. the `Carve:Folder` setting (command line or environment, through the host's configuration layering), if
     set;
  4. carve's working directory.

  A client without roots support (`InvalidOperationException`), an empty root list, or a roots request that fails
  or passes a short time limit falls through to the next step. A slow client never stalls a `save`.
- **Every tool that resolves a relative file path uses it**, through `ToolPaths` and `ToolFolder` rather than
  `Environment.CurrentDirectory`: `save`, `open`, `export` (and its limits file), `save_script`, `run_script` (a
  `path`, and a `source`'s own folder), `render_glb`, `define_target`, `displace`, `define_material` and
  `define_layer` texture and graph paths, `render`'s `image`, and `bake`'s `folder`. Paths inside a `.carve` or
  `.carvescript` file keep resolving against that file's folder, as now.
- **`get_folder`**: returns the base in use now and where it came from (`set_folder`, `root`, `setting` or
  `working directory`). It also lists the client's roots, the setting and the working directory, so an agent can see
  why. It changes nothing.
- **`set_folder`**: `{path}` sets the override (absolute, or relative to the base in use at the call; the folder
  must exist), and `{reset: true}` clears it. It lasts for the session, is not saved in a `.carve` file, and is not
  an undo step. It answers as `get_folder` does.
- **`set_folder` is journalled with the absolute path it resolved to** (the person's ruling, 2026-12-21): the
  resolved path is the call's actual parameter value, so a relative argument never reaches the journal.
  `save_script` writes it as `set_folder(path: "<absolute>")` (and `set_folder(reset: true)` as given), and a replay
  sets the same base whatever folder it runs from. It joins `EveryToolStage`'s `ModelChanging` list only if that
  list is "journalled", else `NotModelChanging` with the journal stage checking it; decide when starting, from
  what the stage's lists mean.
- **Each result that resolved a relative path names the base and its source** beside the absolute path it already
  gives, e.g. `saved crate.carve to C:\…\crate.carve (relative to the client's root C:\…)`. `bake`'s result also
  gives each file's absolute path, not only the relative one.
- **The notes say it once**: a new `help {"topic":"paths"}` gives the order, the in-file rules (a `.carve`'s
  textures and graphs, a script's file arguments, a `source`'s paths kept as written), and `get_folder` and
  `set_folder`. Each path argument's clause shrinks to "absolute, or relative to the base folder (help
  {"topic":"paths"})", in one wording ("working folder" and "working directory" become one term). Every
  description is re-measured under the 3,686 limit (`HelpToolTests`).
- **Tests** (`server-unit`, on `ToolHarness`): each step of the order wins over those below it and falls through
  when absent. A test client gives roots, gives none, gives an empty list, fails, and times out. The roots change
  between two calls with no notification and the second call follows them. `set_folder` sets and resets, and
  refuses a missing folder. Each listed tool resolves against the base. The base is named in results.
- **Replay**: `get_folder` joins `EveryToolStage`'s `NotModelChanging` list and `set_folder` the list above
  (scenario-replay requires the lists to equal `tools/list`). `JournalStage` checks that a relative `set_folder`
  is journalled absolute and that a script with it, replayed from another folder, resolves its later relative paths
  as the session did.
- **patina too, in this task** (the person's ruling, 2026-12-21): the same order, `get_folder` and `set_folder`,
  the base named in results, and the same `help`-style note. In patina the note goes in its descriptions or a topic,
  as patina serves no `help` (`NodeToolTests` holds the 3,686 limit). patina's rule lives in `Patina.Server`'s
  `ToolFolder`, `ToolSupport.cs:128` and `GraphStore.Full`. `GraphStore.Folder` (an unsaved graph's folder, against
  which a `graph` node resolves) follows the base too. Share the resolution through `Carve.Hosting` if both servers
  can use one implementation, rather than writing it twice. `Carve:Folder` is read by both. Tests in
  `patina-unit`, and patina's rows in `guide/tools.md` and its `guide/patina/` pages.
- **User docs**: `guide/tools.md` rows for `get_folder` and `set_folder`, and the `help` topic named on the rows of
  the tools that take paths. The "carve's working folder" sentences in `guide/modelling.md`, `guide/materials.md`,
  `guide/baking.md` and `guide/scripts.md` become the order. In `README.md`, the install section mentions
  `Carve:Folder`.

## Notes

- Tools are synchronous today (`CallToolResult Run(RequestContext<...>, ...)`). Asking for roots per call needs
  the path-taking tools to become async, or to wait on the request within the time limit. Decide which when
  starting.
- Not tested on 2026-12-20: an interactive session, a plain `cd`, or a host such as Waystone moving the session by
  its own means.
- Acceptance rounds check "every file-tool path under the session's folder". They hold today because the working
  directory and the root agree there, and should still hold.
