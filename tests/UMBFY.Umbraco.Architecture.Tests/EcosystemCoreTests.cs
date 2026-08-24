using UMBFY.Umbraco.Core;
using Umbraco.Cms.Core.Composing;
using Xunit;

namespace UMBFY.Umbraco.Architecture.Tests;

public sealed class EcosystemCoreTests
{
    [Fact]
    public void EcosystemDescriptor_IdentifiesTheValidationHost()
    {
        EcosystemDescriptor descriptor = new();
        Assert.Equal("UMBFY.Umbraco.Ecosystem", descriptor.Name);
        Assert.Equal("ValidationHost", descriptor.Role);
    }

    [Fact]
    public void EcosystemComposer_IsAnUmbracoComposer()
    {
        Assert.Contains(typeof(IComposer), typeof(EcosystemComposer).GetInterfaces());
    }
}
