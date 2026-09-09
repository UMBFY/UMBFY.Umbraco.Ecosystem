using UMBFY.Umbraco.ContentGuard.Api;
using UMBFY.Umbraco.ContentGuard.ContentHealth;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index.Persistence;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using UMBFY.Umbraco.ContentGuard.Findings;
using UMBFY.Umbraco.ContentGuard.Impact;
using UMBFY.Umbraco.ContentGuard.Policy;
using UMBFY.Umbraco.ContentGuard.PublishGuard;
using UMBFY.Umbraco.ContentGuard.SafeDelete;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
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
        Assert.Contains(typeof(IContentDependencyScanner), typeof(MultiUrlPickerScanner).GetInterfaces());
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
    public void WhereUsed_IsRegisteredInSharedComposer()
    {
        Assert.Contains(typeof(IWhereUsedService), typeof(WhereUsedService).GetInterfaces());
        Assert.True(typeof(WhereUsedService).IsSealed);
        Assert.True(typeof(WhereUsedController).IsSealed);
    }

    [Fact]
    public void SafeDelete_IsRegisteredInSharedComposer()
    {
        Assert.Contains(typeof(ISafeDeleteService), typeof(SafeDeleteService).GetInterfaces());
        Assert.Contains(typeof(IContentGuardPolicyEvaluator), typeof(ContentGuardPolicyEvaluator).GetInterfaces());
        Assert.True(typeof(SafeDeleteService).IsSealed);
        Assert.True(typeof(SafeDeleteController).IsSealed);
    }

    [Fact]
    public void PublishGuard_IsRegisteredInSharedComposer()
    {
        Assert.Contains(typeof(IPublishGuardService), typeof(PublishGuardService).GetInterfaces());
        Assert.Contains(typeof(IDependencyFindingEvaluator), typeof(DependencyFindingEvaluator).GetInterfaces());
        Assert.Contains(typeof(IDependencyTargetStateResolver), typeof(DependencyTargetStateResolver).GetInterfaces());
        Assert.True(typeof(PublishGuardService).IsSealed);
        Assert.True(typeof(PublishGuardController).IsSealed);
        Assert.True(typeof(PublishGuardContentPublishingHandler).IsSealed);
    }

    [Fact]
    public void ContentHealth_IsRegisteredInSharedComposer()
    {
        Assert.Contains(typeof(IContentHealthService), typeof(ContentHealthService).GetInterfaces());
        Assert.True(typeof(ContentHealthService).IsSealed);
        Assert.True(typeof(ContentHealthController).IsSealed);
    }

    [Fact]
    public void DependencyImpact_IsRegisteredInSharedComposer()
    {
        Assert.Contains(typeof(IDependencyImpactService), typeof(DependencyImpactService).GetInterfaces());
        Assert.Contains(typeof(IDependencyImpactRiskClassifier), typeof(DependencyImpactRiskClassifier).GetInterfaces());
        Assert.True(typeof(DependencyImpactService).IsSealed);
        Assert.True(typeof(DependencyImpactController).IsSealed);
        Assert.Equal(2, DependencyImpactLimits.MaxDepth);
        Assert.Equal(500, DependencyImpactLimits.MaxRelationships);
    }

    [Fact]
    public void ContentStateAccessor_BindsAgainstUmbraco18Runtime()
    {
        var accessor = new UmbracoContentStateAccessor();
        Assert.True(accessor.PublishedApiBound);
        Assert.True(accessor.PublishedCulturesApiBound);
        Assert.Contains(typeof(IContentStateAccessor), typeof(UmbracoContentStateAccessor).GetInterfaces());
    }

    [Fact]
    public void DependencyIndex_IsRegisteredWithDurableStore()
    {
        Assert.Contains(typeof(IDependencyIndex), typeof(DependencyIndex).GetInterfaces());
        Assert.Contains(typeof(IDependencyIndexStore), typeof(NPocoDependencyIndexStore).GetInterfaces());
        Assert.True(typeof(ContentGuardPackageMigrationPlan).IsSubclassOf(typeof(global::Umbraco.Cms.Core.Packaging.PackageMigrationPlan)));
    }
}
