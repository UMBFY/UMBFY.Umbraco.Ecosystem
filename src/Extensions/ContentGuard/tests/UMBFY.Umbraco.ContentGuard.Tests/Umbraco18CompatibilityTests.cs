using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index.Persistence;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests;

public sealed class Umbraco18CompatibilityTests
{
    [Fact]
    public void Package_UsesSupportedDependencyRangeMetadata()
    {
        Assert.Equal("UMBFY.Umbraco.ContentGuard", ContentGuardConstants.PackageId);
        Assert.Equal("UMBFY.ContentGuard.", ContentGuardConstants.AliasPrefix);
        Assert.Contains(typeof(IContentGuardModule), typeof(ContentGuardModule).GetInterfaces());
    }

    [Fact]
    public void DependencyEngine_ImplementsInterface()
    {
        Assert.Contains(typeof(IDependencyEngine), typeof(DependencyEngine).GetInterfaces());
    }

    [Fact]
    public void BuiltInScanners_ImplementInterface()
    {
        Assert.Contains(typeof(IContentDependencyScanner), typeof(ContentPickerScanner).GetInterfaces());
        Assert.Contains(typeof(IContentDependencyScanner), typeof(MultiNodeTreePickerScanner).GetInterfaces());
        Assert.Contains(typeof(IContentDependencyScanner), typeof(MediaPickerScanner).GetInterfaces());
        Assert.Contains(typeof(IContentDependencyScanner), typeof(BlockListScanner).GetInterfaces());
        Assert.Contains(typeof(IContentDependencyScanner), typeof(BlockGridScanner).GetInterfaces());
        Assert.Contains(typeof(IContentDependencyScanner), typeof(RichTextScanner).GetInterfaces());
    }

    [Fact]
    public void NestedContentScanners_ImplementNestedInterface()
    {
        Assert.Contains(typeof(INestedContentScanner), typeof(BlockListScanner).GetInterfaces());
        Assert.Contains(typeof(INestedContentScanner), typeof(BlockGridScanner).GetInterfaces());
        Assert.Contains(typeof(INestedContentScanner), typeof(RichTextScanner).GetInterfaces());
    }

    [Fact]
    public void DependencyIndex_IsRegisteredWithDurableStore()
    {
        Assert.Contains(typeof(IDependencyIndex), typeof(DependencyIndex).GetInterfaces());
        Assert.Contains(typeof(IDependencyIndexStore), typeof(NPocoDependencyIndexStore).GetInterfaces());
        Assert.True(typeof(ContentGuardPackageMigrationPlan).IsSubclassOf(typeof(global::Umbraco.Cms.Core.Packaging.PackageMigrationPlan)));
    }
}
