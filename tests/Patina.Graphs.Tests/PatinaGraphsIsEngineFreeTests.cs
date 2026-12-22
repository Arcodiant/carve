using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;
using Xunit;

namespace Patina.Graphs.Tests;

/// <summary>Patina.Graphs references no engine or Arcodiant assembly, no package but StbTrueTypeSharp, and uses no System.Random and no clock (D-7).</summary>
[Trait("Tier", "unit")]
public class PatinaGraphsIsEngineFreeTests
{
    private static readonly System.Reflection.Assembly Package = typeof(PatinaGraphsAssembly).Assembly;

    [Fact]
    public void ReferencesNoEngineOrArcodiantAssembly()
    {
        var engine = Package.GetReferencedAssemblies()
            .Where(name => name.Name!.StartsWith("Empyrean", StringComparison.OrdinalIgnoreCase)
                        || name.Name!.StartsWith("Arcodiant", StringComparison.OrdinalIgnoreCase));

        Assert.Empty(engine);
    }

    /// <summary>The one package Patina.Graphs takes, for reading fonts (M-47, T-386).</summary>
    private const string AllowedPackage = "StbTrueTypeSharp";

    /// <summary>The names in <paramref name="names"/> that are not <see cref="AllowedPackage"/> (exactly, by name).</summary>
    private static string[] OtherThanTheAllowedPackage(IEnumerable<string> names) => [.. names.Where(n => n != AllowedPackage)];

    /// <summary>
    /// T-188, narrowed by name at T-386: no package assembly but StbTrueTypeSharp; the PNGs are <c>PngWriter</c>'s, on the
    /// runtime's zlib. Every other reference is a framework assembly.
    /// </summary>
    [Fact]
    public void ReferencesNoPackageAssemblyButStbTrueTypeSharp()
    {
        var framework = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var packages = Package.GetReferencedAssemblies()
            .Where(name => !File.Exists(Path.Combine(framework, name.Name + ".dll")))
            .Select(name => name.Name!)
            .ToArray();

        Assert.Equal([], OtherThanTheAllowedPackage(packages));
        Assert.Contains(AllowedPackage, packages); // the scan sees the reference it should
    }

    /// <summary>
    /// RV-80, narrowed by name at T-386: the project file declares no package but a <c>PackageReference</c> to
    /// StbTrueTypeSharp. A package referenced but not used leaves no trace in the assembly's references, so
    /// <see cref="ReferencesNoPackageAssemblyButStbTrueTypeSharp"/> cannot see it; as Carve's product-reference guard does,
    /// this holds the project file as well as the built assembly.
    /// </summary>
    [Fact]
    public void TheProjectFileDeclaresNoPackageButStbTrueTypeSharp()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "Carve.slnx"))) root = Path.GetDirectoryName(root) ?? throw new DirectoryNotFoundException("Carve.slnx not found above the test folder");
        var project = XDocument.Load(Path.Combine(root, "src", "Patina.Graphs", "Patina.Graphs.csproj"));
        var packages = project.Descendants()
            .Where(e => e.Name.LocalName == "PackageReference")
            .Select(e => (string?)e.Attribute("Include") ?? (string?)e.Attribute("Update") ?? e.ToString())
            .ToArray();

        Assert.Equal([], OtherThanTheAllowedPackage(packages));
        Assert.Equal([AllowedPackage], packages);
    }

    /// <summary>Each guard's predicate fails on a second package name, and on a near miss of the allowed one.</summary>
    [Fact]
    public void TheGuardsRefuseASecondPackage()
    {
        Assert.Equal(["SixLabors.ImageSharp"], OtherThanTheAllowedPackage([AllowedPackage, "SixLabors.ImageSharp"]));
        Assert.Equal(["StbTrueTypeSharp.Extra", "stbtruetypesharp"], OtherThanTheAllowedPackage(["StbTrueTypeSharp.Extra", AllowedPackage, "stbtruetypesharp"]));
        Assert.Empty(OtherThanTheAllowedPackage([AllowedPackage]));
    }

    [Fact]
    public void UsesNoRandomAndNoClock()
    {
        using var pe = new PEReader(File.OpenRead(Package.Location));
        var md = pe.GetMetadataReader();
        string Name(EntityHandle h) => h.Kind switch
        {
            HandleKind.TypeReference => md.GetString(md.GetTypeReference((TypeReferenceHandle)h).Namespace) + "." + md.GetString(md.GetTypeReference((TypeReferenceHandle)h).Name),
            _ => "",
        };

        var types = md.TypeReferences.Select(h => Name(h)).ToHashSet();
        string[] bannedTypes = ["System.Random", "System.Diagnostics.Stopwatch", "System.TimeProvider"];
        Assert.Equal([], bannedTypes.Where(types.Contains).ToArray());

        var members = md.MemberReferences.Select(h => md.GetMemberReference(h))
            .Select(m => Name(m.Parent) + "::" + md.GetString(m.Name)).ToHashSet();
        string[] bannedMembers =
        [
            "System.DateTime::get_Now", "System.DateTime::get_UtcNow", "System.DateTime::get_Today",
            "System.DateTimeOffset::get_Now", "System.DateTimeOffset::get_UtcNow",
            "System.Environment::get_TickCount", "System.Environment::get_TickCount64",
        ];
        Assert.Equal([], bannedMembers.Where(members.Contains).ToArray());
        Assert.Contains("System.Text.Json.Utf8JsonReader", types); // the scan sees the references it should
    }

    /// <summary>
    /// No transcendental call from the platform's maths library, whose last bit may differ between machines: sines and
    /// cosines go through <c>ShapeNode.SinCos</c>'s series and powers through <c>DeterministicMath</c> (RV-76: warp's angle).
    /// </summary>
    [Fact]
    public void CallsNoPlatformTranscendental()
    {
        using var pe = new PEReader(File.OpenRead(Package.Location));
        var md = pe.GetMetadataReader();
        string Parent(EntityHandle h) => h.Kind == HandleKind.TypeReference
            ? md.GetString(md.GetTypeReference((TypeReferenceHandle)h).Namespace) + "." + md.GetString(md.GetTypeReference((TypeReferenceHandle)h).Name)
            : "";
        var members = md.MemberReferences.Select(h => md.GetMemberReference(h))
            .Select(m => Parent(m.Parent) + "::" + md.GetString(m.Name)).ToHashSet();
        string[] names = ["Sin", "Cos", "Tan", "SinCos", "Asin", "Acos", "Atan", "Atan2", "Pow", "Exp", "Log", "Log2", "Log10", "Cbrt"];
        var banned = names.SelectMany(n => new[] { "System.Math::" + n, "System.MathF::" + n }).Where(members.Contains).ToArray();
        Assert.Equal([], banned);
        Assert.Contains("System.Math::Sqrt", members); // the scan sees the maths references it should
    }
}
