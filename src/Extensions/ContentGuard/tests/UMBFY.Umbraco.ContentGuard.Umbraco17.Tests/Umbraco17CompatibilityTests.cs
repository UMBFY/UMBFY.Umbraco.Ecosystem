using UMBFY.Umbraco.ContentGuard.Composers;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index.Persistence;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using Umbraco.Cms.Core.Composing;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Umbraco17.Tests;

public sealed class Umbraco17CompatibilityTests
{
    [Fact]
    public void Package_UsesSupportedDependencyRangeMetadata()
    {
        Assert.Equal("UMBFY.Umbraco.ContentGuard", ContentGuardConstants.PackageId);
        Assert.Equal("UMBFY.ContentGuard.", ContentGuardConstants.AliasPrefix);
        Assert.Contains(typeof(IContentGuardModule), typeof(ContentGuardModule).GetInterfaces());
    }

    [Fact]
    public void ContentGuardComposer_IsRegistered()
    {
        Assert.True(typeof(ContentGuardComposer).IsSealed);
        Assert.Contains(typeof(IComposer), typeof(ContentGuardComposer).GetInterfaces());
    }

    [Fact]
    public void DependencyEngine_IsSealed()
    {
        Assert.True(typeof(DependencyEngine).IsSealed);
        Assert.Contains(typeof(IDependencyEngine), typeof(DependencyEngine).GetInterfaces());
    }

    [Fact]
    public void BuiltInScanners_AreSealed()
    {
        Assert.True(typeof(ContentPickerScanner).IsSealed);
        Assert.True(typeof(MultiNodeTreePickerScanner).IsSealed);
        Assert.True(typeof(MediaPickerScanner).IsSealed);
        Assert.True(typeof(BlockListScanner).IsSealed);
        Assert.True(typeof(BlockGridScanner).IsSealed);
        Assert.True(typeof(RichTextScanner).IsSealed);
    }

    [Fact]
    public void DependencyIndex_UsesSharedPersistencePlan()
    {
        Assert.True(typeof(DependencyIndex).IsSealed);
        Assert.True(typeof(NPocoDependencyIndexStore).IsSealed);
        Assert.Equal(ContentGuardConstants.PackageId, new ContentGuardPackageMigrationPlan().PackageId);
    }
}
