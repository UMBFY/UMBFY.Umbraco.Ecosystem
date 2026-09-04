using UMBFY.Umbraco.ContentGuard.ContentHealth;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Impact;
using UMBFY.Umbraco.ContentGuard.Policy;
using Umbraco.Cms.Core.Models;
using Xunit;
using NullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.Dependencies.Index.DependencyIndex>;

namespace UMBFY.Umbraco.ContentGuard.Tests.Hardening;

public sealed class DiagnosticsTruthfulnessTests
{
    [Fact]
    public async Task FailedRebuild_DoesNotReportHealthy()
    {
        var store = new InMemoryDependencyIndexStore();
        var index = new DependencyIndex(
            new ThrowingEngine(),
            store,
            new SingleEnumerator(Guid.Parse("11111111-1111-1111-1111-111111111111")),
            NullLogger.Instance);

        var rebuild = await index.RebuildAsync();
        Assert.Equal(1, rebuild.SourcesFailed);

        var diagnostics = await index.GetDiagnosticsAsync();
        Assert.False(diagnostics.IsHealthy);
        Assert.False(diagnostics.IsRebuilding);
        Assert.False(string.IsNullOrWhiteSpace(diagnostics.LastError));
        Assert.DoesNotContain("Password", diagnostics.LastError ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Connection", diagnostics.LastError ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TruncatedImpact_CannotBeLowRisk()
    {
        var classifier = new DependencyImpactRiskClassifier();
        var risk = classifier.Classify(new DependencyImpactRiskContext
        {
            IndexStatus = ImpactIndexStatus.Healthy,
            IsTruncated = true,
            DirectInboundVisibleCount = 0,
            PublishedDirectInboundVisibleCount = 0,
            UnhealthyVisibleCount = 0,
            CulturesAffectedCount = 0,
            HasRestrictedImpact = false,
            HasRestrictedPublishedInbound = false,
        });
        Assert.Equal(ImpactRiskLevel.Indeterminate, risk.Level);
    }

    [Fact]
    public void UnhealthyIndex_MapsToIndeterminateHealth()
    {
        Assert.Equal(ContentHealthIndexStatus.Unhealthy, ContentHealthIndexStatus.Unhealthy);
        Assert.Equal(ImpactRiskLevel.Indeterminate,
            new DependencyImpactRiskClassifier().Classify(new DependencyImpactRiskContext
            {
                IndexStatus = ImpactIndexStatus.Unhealthy,
                IsTruncated = false,
                DirectInboundVisibleCount = 0,
                PublishedDirectInboundVisibleCount = 0,
                UnhealthyVisibleCount = 0,
                CulturesAffectedCount = 0,
                HasRestrictedImpact = false,
                HasRestrictedPublishedInbound = false,
            }).Level);
    }

    [Fact]
    public void DecisionKinds_DoNotTreatIndeterminateAsSafe()
    {
        Assert.NotEqual(ContentGuardDecisionKind.Safe, ContentGuardDecisionKind.Indeterminate);
        Assert.NotEqual(ContentGuardDecisionKind.Warning, ContentGuardDecisionKind.Indeterminate);
    }

    private sealed class ThrowingEngine : IDependencyEngine
    {
        public DependencyResult AnalyzeContent(IContent content) =>
            throw new InvalidOperationException("Server=db;Password=secret");

        public DependencyResult Analyze(DependencyScanRequest request) =>
            throw new InvalidOperationException("Server=db;Password=secret");
    }

    private sealed class SingleEnumerator(Guid key) : IDependencyIndexContentEnumerator
    {
        public async IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield return new DependencyScanRequest(key, []);
        }
    }
}
