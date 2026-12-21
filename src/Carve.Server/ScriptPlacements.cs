using System.Numerics;
using System.Text.Json;
using Carve.Core;
using Carve.Core.Scripts;

namespace Carve.Server;

public sealed partial class RunScriptTool
{
    private const string Origin = "a part's body builds its geometry at the origin, on a model of its own";
    private const string AtModel = "LODs and the collision level belong to the model, not to a part; set them at the script's top level";
    private const string Related = "relationships belong to the model, not to a part; relate the placed parts at the script's top level";
    private const string GeometryOnly = "a part's body builds geometry only; rig and animate the parts after the run";

    /// <summary>
    /// T-290: the tools a part function's body may not call, each with why, checked with <see cref="Refused"/> before anything
    /// runs. A body makes meshes, all joined into its part, and places children; whatever reaches outside that is refused.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> RefusedInBody = new Dictionary<string, string>
    {
        ["open"] = Origin, ["clear"] = Origin, ["run_script"] = Origin,
        ["define_part"] = "a body names and places its children with place",
        ["delete_mesh"] = "every mesh a body makes is joined into its part; make only those it keeps",
        ["detach"] = "a body's meshes are its part's, joined when it ends",
        ["keep_level"] = "a part's levels are kept on the placed part, after the run",
        ["define_lod"] = AtModel, ["delete_lod"] = AtModel, ["set_collision"] = AtModel,
        ["define_skeleton"] = GeometryOnly, ["set_weights"] = GeometryOnly, ["weigh"] = GeometryOnly,
        ["define_clip"] = GeometryOnly, ["delete_clip"] = GeometryOnly, ["define_target"] = GeometryOnly, ["delete_target"] = GeometryOnly,
        ["relate"] = Related, ["unrelate"] = Related,
    };

    internal sealed partial class ScriptRun
    {
        /// <summary>A call key built: its body's meshes joined (null: an empty), whether they were interior and whether all were tiling (T-298: the UVs repeat, so check does not warn of overlap), and the children it placed.</summary>
        private sealed record Built(PolygonMesh? Mesh, bool Interior, List<Placing> Children, bool Tiling = false);

        /// <summary>One place as its scope wrote it: the name and parent as given, the part's placement, and the call.</summary>
        private sealed record Placing(string Name, string? Parent, Part Template, ScriptPlacement Call);

        /// <summary>A part body being built: the children it has placed so far.</summary>
        private sealed class Body
        {
            public List<Placing> Children { get; } = [];
        }

        /// <summary>Every call key built in this run, each once; the part that owns its geometry once one is placed.</summary>
        private readonly Dictionary<string, Built> built = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> owners = new(StringComparer.Ordinal);

        /// <summary>The models put aside while bodies build, outermost first: [0] is the run's own model.</summary>
        private readonly List<Model> outers = [];

        /// <summary>
        /// T-291: the call keys a rerun may keep without running their bodies, each as its record left it: an owner whose mesh
        /// still has the record's hash, or an empty. A key whose body places children is never kept (Waystone's filter's answer,
        /// 2026-12-07; <see cref="parenting"/>): a child's placement is written in the body, and a hand edit to it could not be seen.
        /// </summary>
        private readonly Dictionary<string, Built> recorded = new(StringComparer.Ordinal);
        private readonly HashSet<string> keptKeys = new(StringComparer.Ordinal);

        /// <summary>T-291: whether some script's record held placements when it began; the placements whose key was built, and those kept.</summary>
        public bool Rerun { get; private set; }
        public List<string> Rebuilt { get; } = [];
        public List<string> Kept { get; } = [];

        /// <summary>T-291: the names of meshes and parts in the order a run from clear would have made them, for <see cref="Model.Reordered"/>.</summary>
        private readonly List<string> order = [];

        /// <summary>RV-157 W2: the material names in the order a run from clear would first define them, for <see cref="Model.Reordered"/>.</summary>
        private readonly List<string> materialOrder = [];

        /// <summary>
        /// RV-157 P1: the part functions whose body calls define_material. Their keys are never kept: a kept body defines nothing,
        /// so after a clear its materials would be missing, and its "defined differently" refusal and material order unseen.
        /// </summary>
        private readonly HashSet<string> defining = new(StringComparer.Ordinal);

        /// <summary>
        /// RV-158 R1: the part functions whose body holds a place. Their keys are never kept, decided from the declaration, not the
        /// record: a detach drops a child's placement from the record, and a kept parent would then skip its place unseen.
        /// </summary>
        private readonly HashSet<string> parenting = new(StringComparer.Ordinal);

        /// <summary>Whether <paramref name="statements"/> hold a place, inside loops and ifs (a fn may not place).</summary>
        private static bool Places(IEnumerable<SyntaxStatement> statements) => statements.Any(s => s switch
        {
            PlaceStatement => true,
            ForStatement f => Places(f.Body),
            // An else-if chain is walked in a loop, as ToolCalls does, so its length never reaches the stack.
            IfStatement i => Chain(i).Any(arm => Places(arm.Else is [IfStatement] ? arm.Then : arm.Then.Concat(arm.Else))),
            _ => false,
        });

        private static IEnumerable<IfStatement> Chain(IfStatement first)
        {
            for (var arm = first; arm is not null; arm = arm.Else is [IfStatement next] ? next : null) yield return arm;
        }

        /// <summary>Notes the meshes and parts a statement made or changed, as entering the model now, and drops those it removed.</summary>
        private void Enter(Model model, Model now)
        {
            var meshes = model.Meshes.ToDictionary(m => m.Name, m => m.Mesh, StringComparer.Ordinal);
            var parts = model.Parts.ToDictionary(p => p.Name, StringComparer.Ordinal);
            var gone = order.Where(n => now.Find(n) is null && now.FindPart(n) is null).ToHashSet(StringComparer.Ordinal);
            order.RemoveAll(gone.Contains);
            foreach (var name in now.Meshes.Where(m => !meshes.TryGetValue(m.Name, out var was) || !ReferenceEquals(was, m.Mesh)).Select(m => m.Name)
                .Concat(now.Parts.Where(p => !parts.TryGetValue(p.Name, out var was) || !ReferenceEquals(was, p)).Select(p => p.Name)))
                Enter(name);
            foreach (var m in now.Materials.Where(m => !ReferenceEquals(model.FindMaterial(m.Name), m)))
                if (!materialOrder.Contains(m.Name)) materialOrder.Add(m.Name);
        }

        private void Enter(string name)
        {
            if (!order.Contains(name)) order.Add(name);
        }

        /// <summary>T-291: what <paramref name="frame"/>'s record holds that a rerun may keep, read before it changes anything.</summary>
        private void Remember(Frame frame, Model model)
        {
            if (Recorded(model, frame.Path) is not { Placements.Count: > 0 } run) return;
            Rerun = true;
            foreach (var p in run.Placements.Where(p => !p.Name.Contains('/'))) frame.RecordedKeys[p.Name] = p.CallKey;
            foreach (var p in run.Placements.Where(p => p.InstanceOf is null))
            {
                var mesh = model.Meshes.FirstOrDefault(m => m.Name == p.Name);
                var hash = run.Meshes.FirstOrDefault(g => g.Name == p.Name)?.Hash;
                if (mesh is not null && hash is not null && CarveFile.MeshHash(model, p.Name) == hash)
                    recorded.TryAdd(p.CallKey, new Built(mesh.Mesh, mesh.Interior, [], mesh.Tiling));
                else if (mesh is null && hash is null && model.FindPart(p.Name) is { InstanceOf: null })
                    recorded.TryAdd(p.CallKey, new Built(null, false, []));
            }
        }

        /// <summary>Faces of keys built and not yet placed in the run's model.</summary>
        private long pending;

        /// <summary>How many call keys this run built, and its placements by kind (the answer's parts).</summary>
        public int Builds => built.Count - keptKeys.Count;
        public int Owners { get; private set; }
        public int Instances { get; private set; }
        public int Empties { get; private set; }

        /// <summary>
        /// The faces the face budget counts (D-8): the meshes the run created in its model, each key's built geometry once
        /// (instances add none), and what the bodies building now have made.
        /// </summary>
        internal long CountedFaces()
        {
            var real = outers.Count > 0 ? outers[0] : Store.Current.Model;
            var faces = Created(real).Sum(m => (long)m.Mesh.LiveFaceCount) + pending;
            if (outers.Count > 0)
                faces += outers.Skip(1).Append(Store.Current.Model).Sum(m => m.Meshes.Sum(x => (long)x.Mesh.LiveFaceCount));
            return faces;
        }

        /// <summary>One place statement (T-290): the refusal, or null.</summary>
        private string? Place(Host host, ScriptPlacement call)
        {
            var (template, parent, problem) = Read(call);
            if (problem is not null) return "place: " + problem;
            var name = template!.Name;
            if (host.Body is { } body)
            {
                if (body.Children.Any(c => c.Name == name)) return $"place: '{name}' is placed twice in this body; each placement needs its own name";
                if (parent is not null && body.Children.All(c => c.Name != parent))
                    return $"place: parent: '{parent}' is not a part this body placed before; a placement's parent is one placed earlier in the same body";
            }
            else if (parent is not null && !host.Frame.TopLevel.Contains(parent))
                return $"place: parent: '{parent}' is not a part this script placed before; a placement's parent is one placed earlier by the same script, outside any body";
            // T-291: a key the record holds unedited, placed under the same name (a body's children: anywhere), is kept, its body not run.
            if (!built.ContainsKey(call.Key))
            {
                if ((host.Body is not null || host.Frame.RecordedKeys.GetValueOrDefault(name) == call.Key) && !defining.Contains(call.Part) && !parenting.Contains(call.Part) && recorded.TryGetValue(call.Key, out var kept))
                {
                    built[call.Key] = kept;
                    keptKeys.Add(call.Key);
                    pending += kept.Mesh?.LiveFaceCount ?? 0;
                }
                else if (Build(host, call) is { } failed) return failed;
            }
            var placing = new Placing(name, parent, template, call);
            if (host.Body is { } outer)
            {
                outer.Children.Add(placing);
                return null;
            }
            var error = Commit(host.Frame, placing, name, parent);
            pending = 0;
            if (error is null) host.Frame.TopLevel.Add(name);
            return error;
        }

        /// <summary>Builds <paramref name="call"/>'s key: its body runs on a scratch model at the origin, its meshes are joined.</summary>
        private string? Build(Host host, ScriptPlacement call)
        {
            var context = Store.Current.Model;
            var scratch = context.Materials.Aggregate(Model.Empty, (m, x) => m.WithMaterial(x));
            var body = new Body();
            var placed = Store.Placed;
            Model made;
            ScriptRunError? error;
            outers.Add(context);
            Store.Placed = null;
            Store.Swap(scratch);
            try
            {
                error = call.Build(new Host(this, host.Frame, host.Folder, host.Chain, body));
                made = Store.Current.Model;
            }
            finally
            {
                Store.Swap(context);
                Store.Placed = placed;
                outers.RemoveAt(outers.Count - 1);
            }
            // The body's own error stops the run at its line, whatever this gives.
            if (error is not null) return error.Message;
            var next = context;
            foreach (var material in made.Materials)
            {
                var had = context.FindMaterial(material.Name);
                // One the body defined, not the context's copy, is defined here in a run from clear.
                if (!ReferenceEquals(had, material) && !materialOrder.Contains(material.Name)) materialOrder.Add(material.Name);
                if (had is null) next = next.WithMaterial(material);
                else if (had != material)
                    return $"place: the body of {call.Part} defines the material '{material.Name}' differently from the model's; give one of them another name";
            }
            if (made.Meshes.FirstOrDefault(m => m.Interior) is { } inward && made.Meshes.FirstOrDefault(m => !m.Interior) is { } outward)
                return $"place: the body of {call.Part} makes the interior mesh '{inward.Name}' and the outward mesh '{outward.Name}'; a part is one or the other, so make them two part functions";
            var mesh = made.Meshes.Count == 0 ? null : Model.Join([.. made.Meshes.Select(m => (m.Mesh, Matrix4x4.Identity))]);
            if (next != context) Store.Swap(next);
            built[call.Key] = new Built(mesh, made.Meshes.Count > 0 && made.Meshes[0].Interior, body.Children, made.Meshes.Count > 0 && made.Meshes.All(m => m.Tiling));
            pending += mesh?.LiveFaceCount ?? 0;
            return null;
        }

        /// <summary>
        /// Puts one placement and its children into the run's model under <paramref name="full"/>: the first placement of a key
        /// with geometry owns it, a later one is an instance of that owner, a key with none is an empty; then its body's children,
        /// named full/child. Each is recorded for <paramref name="frame"/>. The refusal, or null.
        /// </summary>
        private string? Commit(Frame frame, Placing placing, string full, string? parent)
        {
            var call = placing.Call;
            var model = Store.Current.Model;
            if (frame.Placements.Any(p => p.Name == full)) return $"place: '{full}' is placed twice in this run; each placement needs its own name";
            // RV-157 P5: a part placed again keeps its slot, as a mesh a rerun makes again does (Model.With).
            var was = model;
            if (model.FindPart(full) is not null)
            {
                if (!Mine(frame, full, model) && !frame.Parts.Contains(full) && Recorded(model, frame.Path)?.Placements.Any(p => p.Name == full) != true)
                    return $"place: '{full}' was made by {Owner(model, full)}, not by this script";
                model = model.WithoutMeshes([full]);
            }
            var shape = built[call.Key];
            string? instanceOf = null;
            if (shape.Mesh is { } mesh)
            {
                // RV-157 P4: an owner placed in an earlier pass of a script run twice is not one: Finish drops it.
                if (owners.TryGetValue(call.Key, out var owner) && model.Find(owner) is not null && frames.Values.Any(f => f.Placements.Any(p => p.Name == owner)))
                {
                    instanceOf = owner;
                    Instances++;
                }
                else
                {
                    try { model = model.With(full, mesh).WithInterior(full, shape.Interior).WithTiling(full, shape.Tiling); }
                    catch (ArgumentException e) { return $"place: name: {e.Message.Split(" (Parameter")[0]}"; }
                    owners[call.Key] = full;
                    defined.Add(full);
                    frame.Made.Add(full);
                    frame.Pass.Add(full);
                    Owners++;
                }
            }
            else Empties++;
            var next = model.WithPart(placing.Template with { Name = full, Parent = parent, InstanceOf = instanceOf }, out var problem);
            if (next is null) return $"place: {problem}";
            Store.Swap(next.InSlotsOf(was, full));
            frame.Parts.Add(full);
            order.Remove(full);
            order.Add(full);
            (keptKeys.Contains(call.Key) ? Kept : Rebuilt).Add(full);
            frame.Placements.Add(new GeneratedPlacement(full, call.Part, "[" + string.Join(",", call.PartArguments.Select(a => a.GetRawText())) + "]", call.Key, instanceOf));
            foreach (var child in shape.Children)
                if (Commit(frame, child, full + "/" + child.Name, child.Parent is null ? full : full + "/" + child.Parent) is { } error)
                    return error;
            return null;
        }

        /// <summary>A place's own arguments, read as define_part reads them: the part's placement and the parent as written, or the problem.</summary>
        private static (Part? Template, string? Parent, string? Problem) Read(ScriptPlacement call)
        {
            var errors = new List<string>();
            string? name = null, parent = null;
            Vector3? translation = null, scale = null;
            Quaternion? rotation = null;
            Vector2? uvOffset = null;
            bool moves = false, keep = false;
            foreach (var (key, value) in call.Arguments)
                switch (key)
                {
                    case "name" when value.ValueKind == JsonValueKind.String: name = value.GetString(); break;
                    case "name": errors.Add($"name: expected a string, got {MeshToolSupport.Describe(value)}"); break;
                    case "parent" when value.ValueKind == JsonValueKind.String: parent = value.GetString(); break;
                    case "parent": errors.Add($"parent: expected the name of a part placed before, got {MeshToolSupport.Describe(value)}"); break;
                    case "translation": translation = PartToolSupport.Vector("translation", value, errors); break;
                    case "rotation":
                        if (PartToolSupport.Numbers("rotation", value, 4, "[x, y, z, w]", errors) is { } q) rotation = new Quaternion(q[0], q[1], q[2], q[3]);
                        break;
                    case "scale": scale = PartToolSupport.Vector("scale", value, errors); break;
                    case "uv_offset": uvOffset = PartToolSupport.UvOffset(value, errors); break;
                    case "moves": moves = PartToolSupport.Flag(key, value, errors) ?? false; break;
                    case "keep": keep = PartToolSupport.Flag(key, value, errors) ?? false; break;
                    default: errors.Add($"'{key}' is not an argument of place; it takes part, name, parent, translation, rotation, scale, uv_offset, keep and moves"); break;
                }
            if (name is null && !errors.Any(e => e.StartsWith("name:", StringComparison.Ordinal))) errors.Add("name: required but missing");
            if (name?.Contains('/') == true)
                errors.Add($"name: '{name}' holds '/', which joins a placement's name to its children's (window_north/glass); give a name without it");
            if (scale is { } s && (s.X < 0 || s.Y < 0 || s.Z < 0))
                errors.Add("scale: a component below 0 would mirror the part; a mirrored part is a second part function, or mirror inside the body");
            if (errors.Count > 0) return (null, null, string.Join("; ", errors));
            var part = new Part(name!)
            {
                Translation = translation ?? Vector3.Zero,
                Rotation = rotation ?? Quaternion.Identity,
                Scale = scale ?? Vector3.One,
                UvOffset = uvOffset ?? Vector2.Zero,
                Moves = moves,
                Keep = keep,
            };
            return Part.Problems(part) is [var (field, first), ..] ? (null, null, $"{field}: {first}") : (part, parent, null);
        }
    }
}
