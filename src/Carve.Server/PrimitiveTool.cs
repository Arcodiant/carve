using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Carve.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static Carve.Server.MeshToolSupport;

namespace Carve.Server;

/// <summary>T-209: primitive, a box, cylinder, cone or UV sphere defined by Core's generators, seams marked and UVs unwrapped, as define_mesh answers.</summary>
public sealed class PrimitiveTool(ModelStore store)
{
    public static readonly string[] Kinds = ["box", "cylinder", "cone", "sphere"];

    public const string BoxExample = """{"kind":"box","name":"crate","size":[1,0.5,2]}""";
    public const string CylinderExample = """{"kind":"cylinder","name":"post","radius":0.2,"height":2,"segments":8,"rings":2,"centre":[0,1,0]}""";
    public const string ConeExample = """{"kind":"cone","name":"spire","radius":0.5,"height":1,"segments":6}""";
    public const string SphereExample = """{"kind":"sphere","name":"ball","radius":0.5,"segments":12,"rings":6}""";

    public const string Text =
        "Defines one mesh of the model from a generator instead of typed coordinates: primitive(kind, name, ...), kind box, cylinder, cone or sphere. "
        + "Axis +Y, centred on centre (default the origin). Naming, parts (define_part), the refusal to replace a mesh with morph targets unless drop_targets: true, and one step for undo are define_mesh's; a failed call changes nothing. "
        + "box takes size [x, y, z] (default [1, 1, 1]); cylinder and cone take radius (0.5), height (1), segments (16, 3 to 256) and rings (bands along the height, 1, 1 to 256); sphere takes radius (0.5), segments (16, 3 to 256) and rings (latitude bands, 8, 2 to 256). An argument the kind does not take is refused. "
        + "Ids, a public order: box is define_mesh's unit cube (vertices 0 to 3 the z = 0 side, 4 to 7 the z = 1 side, each at (x, y) (0,0), (1,0), (1,1), (0,1); faces -Z, +Z, -Y, +Y, -X, +X). "
        + "cylinder: ring i from the bottom up, vertex k of a ring at angle 2 pi k / segments, (r cos a, y, -r sin a); the side quads ring by ring, then the bottom cap, then the top cap, each cap one n-gon. "
        + "cone: the same rings, narrowing linearly to the apex, the last vertex; the side quads, then the top band of triangles, then the base cap. "
        + "sphere: the south pole is vertex 0, then each latitude ring south to north, the north pole last; the south fan of triangles, the quad bands, the north fan. "
        + "Seams are marked and the UVs unwrapped with unwrap's defaults: box every edge (six islands); cylinder the vertical edges at k = 0 and both cap rings (three islands); cone the k = 0 line and the base ring (two); sphere the k = 0 meridian (one). "
        + "Returns what define_mesh returns: JSON {vertices, faces, edges, closed, bounds:{min,max}, warnings:[], deleted:{vertices:[], faces:[]}, split:[]}. "
        + "Errors name the argument and change nothing: an unknown kind, an argument the kind does not take, a size, radius or height not above 0 or not finite, segments or rings not an integer in range. "
        + "One example per kind:\n"
        + ExampleMarker + BoxExample + "\n"
        + ExampleMarker + CylinderExample + "\n"
        + ExampleMarker + ConeExample + "\n"
        + ExampleMarker + SphereExample;

    private static JsonObject PositiveNumber(string text) =>
        new() { ["description"] = text, ["type"] = "number", ["exclusiveMinimum"] = 0 };

    private static JsonObject Count(string text, int min) =>
        new() { ["description"] = text, ["type"] = "integer", ["minimum"] = min, ["maximum"] = 256 };

    private static JsonObject Triple(string text) => new()
    {
        ["description"] = text,
        ["type"] = "array",
        ["items"] = new JsonObject { ["type"] = "number" },
        ["minItems"] = 3,
        ["maxItems"] = 3,
    };

    public static McpServerTool Create() => MeshToolSupport.Create<PrimitiveTool>("primitive", Text, WithVerbosity(new JsonObject
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["kind"] = new JsonObject { ["description"] = "box, cylinder, cone or sphere.", ["type"] = "string", ["enum"] = new JsonArray(Kinds.Select(k => (JsonNode)k).ToArray()) },
            ["name"] = new JsonObject { ["description"] = "The mesh's name as define_mesh takes it; default mesh. An existing name replaces that mesh.", ["type"] = "string" },
            ["size"] = Triple("box only: [x, y, z] in metres, each above 0; default [1, 1, 1]."),
            ["radius"] = PositiveNumber("cylinder, cone, sphere: metres, above 0; default 0.5."),
            ["height"] = PositiveNumber("cylinder, cone: metres, above 0; default 1."),
            ["segments"] = Count("cylinder, cone, sphere: vertices round each ring, 3 to 256; default 16.", 3),
            ["rings"] = Count("cylinder, cone: bands along the height, 1 to 256, default 1; sphere: latitude bands, 2 to 256, default 8.", 1),
            ["centre"] = Triple("The centre [x, y, z]; default the origin."),
            ["drop_targets"] = new JsonObject { ["description"] = "As define_mesh: true replaces a mesh that has morph targets and drops them.", ["type"] = "boolean" },
        },
        ["required"] = new JsonArray("kind"),
    }));

    public CallToolResult Run(RequestContext<CallToolRequestParams> context, JsonElement? kind = null, JsonElement? name = null, JsonElement? size = null,
        JsonElement? radius = null, JsonElement? height = null, JsonElement? segments = null, JsonElement? rings = null, JsonElement? centre = null,
        JsonElement? drop_targets = null, JsonElement? verbosity = null)
    {
        var errors = UnknownArguments("primitive", context, "kind", "name", "size", "radius", "height", "segments", "rings", "centre", "drop_targets", "verbosity");
        var level = ReadVerbosity(verbosity, errors);
        var dropTargets = OptionalBool("drop_targets", drop_targets, errors);
        var meshName = OptionalString("name", name, errors);
        if (meshName is not null && Model.NameProblem(meshName) is { } nameProblem) errors.Add($"name: {nameProblem}");
        meshName ??= Model.DefaultName;

        var shape = OptionalString("kind", kind, errors);
        if (Absent(kind)) errors.Add("kind: required but missing; one of " + string.Join(", ", Kinds));
        else if (shape is not null && !Kinds.Contains(shape)) errors.Add($"kind: '{shape}' is not a kind; one of {string.Join(", ", Kinds)}");
        else if (shape is not null)
        {
            var takes = shape switch
            {
                "box" => new[] { "size" },
                "sphere" => ["radius", "segments", "rings"],
                _ => ["radius", "height", "segments", "rings"],
            };
            foreach (var (argument, value) in new[] { ("size", size), ("radius", radius), ("height", height), ("segments", segments), ("rings", rings) })
                if (!Absent(value) && !takes.Contains(argument)) errors.Add($"{argument}: a {shape} does not take it; a {shape} takes {string.Join(", ", takes)}, centre");
        }

        var at = Absent(centre) ? Vector3.Zero : Vec3("centre", centre, errors) ?? Vector3.Zero;
        var box = Absent(size) ? Vector3.One : Vec3("size", size, errors) ?? Vector3.One;
        foreach (var (axis, extent) in new[] { ("x", box.X), ("y", box.Y), ("z", box.Z) })
            if (!(extent > 0)) errors.Add($"size: the {axis} extent {extent.ToString(CultureInfo.InvariantCulture)} is not above 0");
        var r = Positive("radius", radius, errors) ?? 0.5f;
        var h = Positive("height", height, errors) ?? 1f;
        var n = Integer("segments", segments, Primitives.MinSegments, Primitives.MaxSegments, errors) ?? 16;
        var ringsMin = shape == "sphere" ? Primitives.MinSphereRings : Primitives.MinRings;
        var m = Integer("rings", rings, ringsMin, Primitives.MaxRings, errors) ?? (shape == "sphere" ? 8 : 1);
        if (errors.Count > 0) return Failed("primitive", errors);

        var generated = shape switch
        {
            "box" => Primitives.Box(box, at),
            "cylinder" => Primitives.Cylinder(r, h, n, m, at),
            "cone" => Primitives.Cone(r, h, n, m, at),
            _ => Primitives.Sphere(r, n, m, at),
        };
        var (mesh, built) = Primitives.Build(generated);
        if (mesh is null) return Failed("primitive", built.Select(e => e.ToString()));

        // The refusals are define_mesh's, made under the store's write lock with the push; one push, so one undo step.
        if (store.Define(meshName, mesh, "primitive",
                model => model.FindPart(meshName) is { InstanceOf: { } source }
                    ? $"name: '{meshName}' is an instance of '{source}', with no geometry of its own; primitive name={source} changes the geometry every instance shows"
                    : !dropTargets && model.Find(meshName)?.Targets is { } targets
                    ? $"name: the mesh '{meshName}' has the morph targets {targets.ListNames()}, which replacing it would drop; give drop_targets: true to replace it anyway, or a new name to add a mesh"
                    : null,
                out var refusal) is null)
            return Failed("primitive", [refusal!]);
        var body = Report(mesh, level);
        body["deleted"] = Deleted(DeletedElements.None);
        body["split"] = Split([]);
        return Quiet(Ok(body), level);
    }

    private static float? Positive(string name, JsonElement? value, List<string> errors)
    {
        if (Number(name, value, errors, required: false) is not { } x) return null;
        if (x > 0) return x;
        errors.Add($"{name}: {x.ToString(CultureInfo.InvariantCulture)} is not above 0");
        return null;
    }

    private static int? Integer(string name, JsonElement? value, int min, int max, List<string> errors)
    {
        if (Absent(value)) return null;
        if (!TryIndex(value!.Value, out var x))
            errors.Add($"{name}: expected an integer, got {Describe(value.Value)}");
        else if (x < min || x > max)
            errors.Add($"{name}: {x} is out of range; it must be {min} to {max}");
        else return x;
        return null;
    }
}
