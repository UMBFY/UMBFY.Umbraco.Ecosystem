using UMBFY.Umbraco.ContentGuard.Api;
using UMBFY.Umbraco.ContentGuard.Composers;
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
        Assert.True(typeof(MultiUrlPickerScanner).IsSealed);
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

    [Fact]
    public void WhereUsed_SharedAcrossChannels()
    {
        Assert.True(typeof(WhereUsedService).IsSealed);
        Assert.True(typeof(WhereUsedController).IsSealed);
        Assert.Contains(typeof(IWhereUsedService), typeof(WhereUsedService).GetInterfaces());
        Assert.Equal(100, WhereUsedQueryOptions.MaxTake);
    }

    [Fact]
    public void SafeDelete_SharedAcrossChannels()
    {
        Assert.True(typeof(SafeDeleteService).IsSealed);
        Assert.True(typeof(SafeDeleteController).IsSealed);
        Assert.Contains(typeof(ISafeDeleteService), typeof(SafeDeleteService).GetInterfaces());
        Assert.Contains(typeof(IContentGuardPolicyEvaluator), typeof(ContentGuardPolicyEvaluator).GetInterfaces());
    }

    [Fact]
    public void PublishGuard_SharedAcrossChannels()
    {
        Assert.True(typeof(PublishGuardService).IsSealed);
        Assert.True(typeof(PublishGuardController).IsSealed);
        Assert.True(typeof(PublishGuardContentPublishingHandler).IsSealed);
        Assert.Contains(typeof(IPublishGuardService), typeof(PublishGuardService).GetInterfaces());
        Assert.Contains(typeof(IDependencyFindingEvaluator), typeof(DependencyFindingEvaluator).GetInterfaces());
    }

    [Fact]
    public void ContentHealth_SharedAcrossChannels()
    {
        Assert.True(typeof(ContentHealthService).IsSealed);
        Assert.True(typeof(ContentHealthController).IsSealed);
        Assert.Contains(typeof(IContentHealthService), typeof(ContentHealthService).GetInterfaces());
    }

    [Fact]
    public void ContentStateAccessor_BindsAgainstUmbraco17Runtime()
    {
        var accessor = new UmbracoContentStateAccessor();
        Assert.True(accessor.PublishedApiBound);
        Assert.True(accessor.PublishedCulturesApiBound);
        Assert.Contains(typeof(IContentStateAccessor), typeof(UmbracoContentStateAccessor).GetInterfaces());
    }

    [Fact]
    public void DependencyImpact_SharedAcrossChannels()
    {
        Assert.True(typeof(DependencyImpactService).IsSealed);
        Assert.True(typeof(DependencyImpactController).IsSealed);
        Assert.Contains(typeof(IDependencyImpactService), typeof(DependencyImpactService).GetInterfaces());
        Assert.Equal(2, DependencyImpactLimits.MaxDepth);
        Assert.Equal(100, DependencyImpactLimits.MaxTake);
    }
}
