using System.Numerics;
using Empyrean;
using Microsoft.Extensions.DependencyInjection;
using SharpGLTF.Geometry;
using SharpGLTF.Geometry.VertexTypes;
using SharpGLTF.Materials;
using SharpGLTF.Memory;
using SharpGLTF.Schema2;
using SharpGLTF.Scenes;

namespace Carve.Server.Tests;

/// <summary>
/// T-292: the probe for engine need 9 (D-1). A .glb whose material carries <c>KHR_texture_transform</c> (offset 0.5, 0) is read through the
/// engine's loader as a game would. The need stands while the loader leaves the UVs as the file holds them; if this test ever fails because
/// the UVs came back shifted, or the loaded material or texture type gained a member that could carry an offset or transform (a loader honours the extension
/// that way, for the shader, not by rewriting vertex UVs), the loader honours the extension and the export's interim (a mesh of its own per offset) should be revisited.
/// </summary>
[Trait("Tier", "regression")]
public class TextureTransformProbeTests : IDisposable
{
    private readonly string _content = Path.Combine(Path.GetTempPath(), "carve-khr-probe-" + Guid.NewGuid().ToString("N"));

    public TextureTransformProbeTests() => Directory.CreateDirectory(Path.Combine(_content, "models"));

    public void Dispose() => Directory.Delete(_content, true);

    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/q842iQAAAABJRU5ErkJggg==");

    [Fact]
    public void The_loader_does_not_apply_KHR_texture_transform_so_a_shifted_uv_must_be_baked_into_the_mesh()
    {
        var image = ImageBuilder.From(new MemoryImage(Png), "t");
        var material = new MaterialBuilder("m").WithChannelImage(KnownChannel.BaseColor, image);
        var mesh = new MeshBuilder<VertexPositionNormal, VertexTexture1>("q");
        var prim = mesh.UsePrimitive(material);
        static VertexBuilder<VertexPositionNormal, VertexTexture1, VertexEmpty> V(float x, float y, float u, float v) =>
            new(new VertexPositionNormal(x, y, 0, 0, 0, 1), new VertexTexture1(new Vector2(u, v)));
        prim.AddTriangle(V(0, 0, 0, 0), V(1, 0, 1, 0), V(1, 1, 1, 1));
        var scene = new SceneBuilder();
        scene.AddRigidMesh(mesh, Matrix4x4.Identity);
        var gltf = scene.ToGltf2();
        gltf.LogicalMaterials[0].FindChannel("BaseColor")!.Value.SetTransform(new Vector2(0.5f, 0), Vector2.One, 0);
        var bytes = gltf.WriteGLB().ToArray();
        Assert.Contains("KHR_texture_transform", System.Text.Encoding.UTF8.GetString(bytes));

        File.WriteAllBytes(Path.Combine(_content, "models", "t.glb"), bytes);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddEmpyreanCore();
        services.AddEmpyreanGeometry();
        var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IContentRegistry>().Mount(ContentSources.Directory(_content));
        var parsed = provider.GetRequiredService<IModelGeometryLoader>().Load(new ContentPath("models/t.glb"));

        var uvs = parsed.MeshData.Vertices.Select(v => v.TexCoord).ToArray();
        Assert.Equal(3, uvs.Length);
        Assert.Contains(new Vector2(0, 0), uvs); // unshifted: the loader reads TEXCOORD_0 as the file holds it


        // At the pinned Empyrean (0.129.0) ParsedMaterial and ParsedTexture have nowhere to read a texture transform: no member, constructor parameter
        // or nested name mentions Transform, Offset or Uv. A later loader that carries one fails here, whatever it does to the vertex UVs.
        foreach (var name in new[] { "ParsedMaterial", "ParsedTexture" })
        {
            var type = typeof(IModelGeometryLoader).Assembly.GetTypes().Single(t => t.Name == name);
            var names = type.GetMembers(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly)
                .Select(m => m.Name)
                .Concat(type.GetConstructors().SelectMany(c => c.GetParameters()).Select(p => p.Name ?? ""))
                .Where(n => new[] { "Transform", "Offset", "Uv" }.Any(w => n.Contains(w, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            Assert.True(names.Count == 0, $"{name} now has {string.Join(", ", names)}: the loader may honour KHR_texture_transform, so revisit engine need 9");
        }
    }
}
