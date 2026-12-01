using System.Reflection;

namespace Carve.Server.Tests;

[Trait("Tier", "unit")]
public class EngineHostVersionTests
{
    [Fact]
    public void TheReportedVersionIsTheStampedOneWithoutMetadata()
    {
        var asm = typeof(EngineHost).Assembly;
        var informational = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        var version = EngineHost.VersionOf(asm);

        Assert.DoesNotContain('+', version);
        Assert.StartsWith(version, informational);
        Assert.NotEqual("1.0.0.0", version);
        Assert.NotEqual("0.0.0", version);
    }
}
