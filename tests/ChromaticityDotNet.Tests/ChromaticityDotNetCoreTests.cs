using Xunit;

namespace ChromaticityDotNet.Tests;

public class ChromaticityDotNetCoreTests
{
    [Fact]
    public void ExposedVersionUsesThreeComponentsOfTheAssemblyVersion()
    {
        var assemblyVersion = typeof(ChromaticityDotNetCore).Assembly.GetName().Version!;

        Assert.Equal(0, assemblyVersion.Revision);
        Assert.Equal(assemblyVersion.ToString(3), ChromaticityDotNetCore.Version);
    }
}
