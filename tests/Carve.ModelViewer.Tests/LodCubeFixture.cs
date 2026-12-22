using System.Numerics;
using SharpGLTF.Geometry;
using SharpGLTF.Geometry.VertexTypes;
using SharpGLTF.Materials;
using SharpGLTF.Scenes;

namespace Carve.ModelViewer.Tests;

/// <summary>
/// A two-level LOD group written with SharpGLTF straight: node <c>Box</c> with children <c>Box_LOD0</c> (the red unit cube, 12 triangles) and
/// <c>Box_LOD1</c> (only the cube's +Z face, green, 2 triangles). Seen from +Z, level 0 shows red at the middle and level 1 green.
/// </summary>
internal static class LodCubeFixture
{
    public static byte[] Write()
    {
        var scene = new SceneBuilder();
        var box = new NodeBuilder("Box");
        scene.AddRigidMesh(Mesh("lod0", new Vector4(0.8f, 0.1f, 0.1f, 1), faces: 6), box.CreateNode("Box_LOD0"));
        scene.AddRigidMesh(Mesh("lod1", new Vector4(0.1f, 0.8f, 0.1f, 1), faces: 1), box.CreateNode("Box_LOD1"));
        return scene.ToGltf2().WriteGLB().ToArray();
    }

    /// <summary>The first <paramref name="faces"/> of the cube (+Z is the last, so one face is built from the end).</summary>
    private static MeshBuilder<VertexPositionNormal> Mesh(string name, Vector4 colour, int faces)
    {
        var material = new MaterialBuilder("carve").WithMetallicRoughnessShader().WithBaseColor(colour).WithMetallicRoughness(0, 1).WithDoubleSide(false);
        var mesh = new MeshBuilder<VertexPositionNormal>(name);
        var primitive = mesh.UsePrimitive(material);
        // +Z face first, then the five others only for the full cube.
        Vector3[][] quads =
        [
            [new(0, 0, 1), new(1, 0, 1), new(1, 1, 1), new(0, 1, 1)],
            [new(1, 0, 1), new(1, 0, 0), new(1, 1, 0), new(1, 1, 1)],
            [new(0, 0, 0), new(0, 0, 1), new(0, 1, 1), new(0, 1, 0)],
            [new(0, 1, 1), new(1, 1, 1), new(1, 1, 0), new(0, 1, 0)],
            [new(0, 0, 0), new(1, 0, 0), new(1, 0, 1), new(0, 0, 1)],
            [new(1, 0, 0), new(0, 0, 0), new(0, 1, 0), new(1, 1, 0)],
        ];
        foreach (var c in quads.Take(faces))
        {
            var normal = Vector3.Normalize(Vector3.Cross(c[1] - c[0], c[3] - c[0]));
            primitive.AddQuadrangle(
                new VertexPositionNormal(c[0], normal), new VertexPositionNormal(c[1], normal),
                new VertexPositionNormal(c[2], normal), new VertexPositionNormal(c[3], normal));
        }

        return mesh;
    }
}
