---
description: >-
  A graph's exposed parameter may drive a text parameter, so swatch, export and check set a label's string through parameters as they set a number
---
# T-387 — Graph parameters drive text

**Status:** In Progress

**Pri:** P1

**Milestone:** M-47

**Batch:** — (standalone)

**Depends on:** — (none)

**Verify:** patina-unit, scenario-patina

## Goal

A node parameter can hold a free string, a label, with a default. A graph's exposed parameter (T-139) can drive it,
so one graph can be set to `"A"` or `"B"` by name: by patina's `swatch`, `export` and `check` today, and by carve's
graph slots in T-390.

## Scope

- **A string parameter kind** in `src/Patina.Graphs/Nodes/NodeType.cs`:
  - `ParamKind.String` and `ParamSpec.String(name, maxLength, default)`: any Unicode text from 1 to `maxLength`
    UTF-16 code units, `\n` allowed, with a default.
  - `Describe` gives "a text of 1 to N characters".
  - `Check` refuses an empty string, a string too long, and a non-string value, in validation's words, as the other
    kinds do.
  - It is distinct from `ParamKind.Text`, the optional name M-29's `mesh_mask` takes. Leave that kind as it is and
    undrivable.
- **The file.** A string parameter is a JSON string in a node's `params`. It is read back bit-exact, with JSON
  escapes for `\n`, quotes and non-ASCII, written as `System.Text.Json` writes them canonically. Hold the round trip
  for `"A"`, `"SATURN"`, `"TWO\nLINES"`, `"Ж€"` and `"say \"hi\""`.
- **Exposed parameters** (`GraphParameters`, `ParametersField`):
  - A parameter may drive `ParamKind.String` node parameters. All the parameters it drives must be strings, as
    today's kinds must agree.
  - Its range is the smallest `maxLength` among them.
  - `min` and `max` on a string parameter are a fault on that parameter, naming why.
  - `KindText` gives "a text".
  - `WithOverrides` takes a string value for it.
  - A string where a number is wanted, and a number where a string is wanted, are each an override error in today's
    form (`parameters['label']: is 3, but must be a text of 1 to 64 characters`).
  - A nested `graph` node's string parameter can be driven from outside, as numbers can (T-140).
- **patina's tools.** `swatch`, `export` and `check` already take `parameters`. Make sure each takes a string for a
  string parameter: the argument schema allows it, and the value reaches `WithOverrides`. `get_graph` lists a string
  parameter's value and kind. `define_graph` and `edit_graph` take string values in `params`.
  - **Description budget, measured at planning (2026-12-20):** `export` 3,679, `check` 3,679, `swatch` 3,666,
    `edit_graph` 3,651 and `define_graph` 3,675, against the cap of 3,686.
  - Add no sentence to a description unless you move at least as much into `nodes` or a `Reference`. Prefer stating
    the string kind once in `guide/patina/parameters-and-nested-graphs.md` and the `nodes` text.
- **Tests**, `tests/Patina.Graphs.Tests/StringParametersTests.cs` (`unit`), using a test node type registered from
  outside in `TestNodes.cs`: `label`, a string parameter and a constant output whose value is the string's length
  over 64. T-388's `text` node does not exist yet.
  - the round trip above;
  - every refusal;
  - a string parameter driving two nodes;
  - a mixed-kind drive refused;
  - `min` refused;
  - an override set, read back and evaluated;
  - a nested graph's string driven from outside;
  - a table of broken copies: a string driving a float, `min` ignored, an empty string accepted, `\n` lost in the
    round trip.
  - Tool tests in `tests/Patina.Server.Tests`:
    - `export` and `swatch` with `parameters: {"label": "B"}` on a graph using the test node, through `PatinaHarness`
      with the test node registered, if the harness allows a registry from outside. If it does not, put the tool
      test in T-388 with the real node, and say so under `### As built`.
    - each description's length still at or under the cap.
- **User docs**: `guide/patina/parameters-and-nested-graphs.md` gains the string kind and an example. Check that
  `QuickReferenceTests` still pass.

## Notes

- **Ruled by the person at planning (2026-12-20):** an agent changes a label through MCP by graph slot parameters
  in carve. This task is the patina half; T-390 is the carve half and builds on `WithOverrides` as it is left here.
- **It decides a format**: how a string sits in `params` and `parameters`. Give it Opus, or Sonnet with the format
  rules above, which are already settled.
- **Write under `### As built`, for T-388 and T-390:**
  - `ParamSpec.String`'s signature;
  - the override error wording;
  - how the tools' schemas take a string.
- **Byte-comparing checks.** It changes no existing graph's bytes: no sample has a string parameter. The checks
  that would show it otherwise:
  - `PlanksGraphTests`, `PatternSamplesTests`, `NestedSamplesTests`, `ExposedParametersTests` and
    `CheckSamplesTests` (patina-unit);
  - scenario-patina's export comparisons (its `**Verify:**`).
  - If any moves, stop and ask; do not re-take a sample.
- **Files**: `NodeType.cs`, `GraphParameters.cs`, `ParametersField` (wherever it lives), the JSON reading of
  `params`, `TestNodes.cs`, the new tests, patina's tool argument handling if needed, the guide page, and `CLAUDE.md`'s
  `Patina.Graphs` Layout row.
  - T-386 runs beside this task and also edits that Layout row. Keep both sides.
  - T-386 touches none of the other files.

### As built

Ran on Sonnet 5.5 (claude-sonnet-5-5).

- **`ParamSpec.String(string name, int maxLength, string @default)`**, `ParamKind.String` (last in the enum). `maxLength` at least 1; an empty or too-long default throws `ArgumentException`. The node reads it with `NodeParameters.Text(name)`. `Describe()` is `a text of 1 to N characters`; `GraphParameters.KindText` is `a text`.
- **Override wording**, unchanged form: `parameters['label']: is 3, but must be a text of 1 to 64 characters`; the other way, `parameters['gain']: is "B", but must be a number from 0 to 2`; empty or long: `is "", but must be a text of ...`.
- **Drive rules**: a string parameter may drive only strings; its range is the smallest `maxLength`; `min`/`max` fault as `min and max narrow a number's range, but it drives a text`. A nested `graph` node's string is driven from outside through its exposed range, as numbers are. The cannot-drive fault now lists `a text` among the kinds.
- **File**: a string is a plain JSON string; `TexGraphFile.Quote` (System.Text.Json, relaxed escaping) writes `\n` and quotes escaped and non-ASCII raw; the round trip holds for the five specified strings.
- **Tools' schemas**: unchanged. `parameters` is an untyped object whose values `ParameterOverrides.Read` takes as a number, string or array, so a string reaches `WithOverrides` as it is; `define_graph`/`edit_graph` `params` read through the same function. `get_graph` lists a string parameter as `a text, "<value>", a text of 1 to N characters`. No tool description changed, so none grew.
- **Tool test deferred to T-388.** `PatinaHarness` builds the host with `Program.AddTools`, which uses the fixed `Program.Registry`; it takes no registry from outside, so `export`/`swatch` with `parameters: {"label": "B"}` need T-388's real `text` node. The description-length cap test already exists and is unaffected.
- **Tests**: `StringParametersTests` (15 cases, unit) with `LabelNode` and `TestNodes.Labelled` (`Registry` plus `label`) in `TestNodes.cs`.
- **User docs**: `guide/patina/parameters-and-nested-graphs.md` gained a paragraph on the string kind and an example override; `CLAUDE.md`'s `Patina.Graphs` row names it.
