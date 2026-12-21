using System.Numerics;
using Carve.Core;
using SharpGLTF.Schema2;
using Model = Carve.Core.Model;

namespace Carve.Server;

/// <summary>
/// T-330: the collision file written beside a model with a collision level (M-12, the person's ruling of 2026-12-15). Its root,
/// named after the file, has one child per part of <see cref="Model.CollisionParts"/>, named after the part and at the identity,
/// its mesh in the model's space at rest: positions and triangles alone, each point once, since a collider reads nothing else.
/// A game's colliders take a part by its node's name (<c>rover_collision.glb#Chassis</c>), or the whole file.
/// </summary>
internal static class GlbCollision
{
    /// <summary>What the model file's name gains, before the extension.</summary>
    public const string Suffix = "_collision";

    /// <summary>The parts the file holds: those of the collision mesh with a face, since glTF has no empty mesh. Empty with no collision level.</summary>
    public static IReadOnlyList<(string Name, PolygonMesh Mesh)> Parts(Model model) =>
        [.. model.CollisionParts().Where(p => p.Mesh.LiveFaces.Any()).Select(p => (p.Part.Name, p.Mesh))];

    public static byte[] Write(IReadOnlyList<(string Name, PolygonMesh Mesh)> parts, string name)
    {
        var gltf = ModelRoot.CreateModel();
        gltf.DefaultScene = gltf.UseScene(0);
        var root = gltf.DefaultScene.CreateNode(name);
        foreach (var (part, mesh) in parts)
        {
            var points = new Dictionary<Vector3, int>();
            int Index(Vector3 p) => points.TryGetValue(p, out var i) ? i : points[p] = points.Count;
            var indices = Shading.Triangles(mesh).SelectMany(t => new[] { Index(t.A), Index(t.B), Index(t.C) }).ToArray();
            var written = gltf.CreateMesh(part);
            written.CreatePrimitive()
                .WithVertexAccessor("POSITION", points.OrderBy(p => p.Value).Select(p => p.Key).ToArray())
                .WithIndicesAccessor(PrimitiveType.TRIANGLES, indices);
            root.CreateNode(part).Mesh = written;
        }
        return gltf.WriteGLB().ToArray();
    }
}
