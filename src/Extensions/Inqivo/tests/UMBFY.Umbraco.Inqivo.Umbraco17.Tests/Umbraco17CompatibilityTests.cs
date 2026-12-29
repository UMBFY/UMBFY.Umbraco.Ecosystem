using UMBFY.Umbraco.Inqivo.Composers;
using UMBFY.Umbraco.Inqivo.HubRegistration;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Core.Composing;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.Umbraco17.Tests;

/// <summary>Foundation APIs must compile unchanged on the Umbraco 17 channel.</summary>
public sealed class Umbraco17CompatibilityTests
{
    [Fact]
    public void ComposerAndPackageIdentity_UseSharedAndUmbracoContracts()
    {
        Assert.True(typeof(IComposer).IsAssignableFrom(typeof(InqivoComposer)));
        Assert.True(typeof(IUmbfyPackage).IsAssignableFrom(typeof(InqivoUmbfyPackage)));
        Assert.Equal("UMBFY.Umbraco.Inqivo", new InqivoUmbfyPackage().Id);
        Assert.Equal("Inqivo", InqivoConstants.PackageName);
    }
}
