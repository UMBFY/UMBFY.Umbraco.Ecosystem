using UMBFY.Umbraco.SiteTransfer.Domain.Cluster;
using UMBFY.Umbraco.SiteTransfer.Domain.Hosting;
using Xunit;

namespace UMBFY.Umbraco.SiteTransfer.Tests.Cluster;

public sealed class VersionCompatibilityEvaluatorTests
{
    [Fact]
    public void Evaluate_MatchingVersions_IsCompatible()
    {
        var nodes = new[]
        {
            Node("n1", "18.1.1", "0.2.0"),
            Node("n2", "18.1.1", "0.2.0"),
        };

        (bool compatible, IReadOnlyList<string> warnings) = VersionCompatibilityEvaluator.Evaluate(nodes);
        Assert.True(compatible);
        Assert.Empty(warnings);
    }

    [Fact]
    public void Evaluate_PackageMismatch_Blocks()
    {
        var nodes = new[]
        {
            Node("n1", "18.1.1", "0.2.0"),
            Node("n2", "18.1.1", "0.3.0"),
        };

        (bool compatible, IReadOnlyList<string> warnings) = VersionCompatibilityEvaluator.Evaluate(nodes);
        Assert.False(compatible);
        Assert.Contains(warnings, w => w.Contains("Site Transfer version mismatch", StringComparison.Ordinal));
    }

    [Fact]
    public void Evaluate_NoConfirmedNodes_Blocks()
    {
        (bool compatible, _) = VersionCompatibilityEvaluator.Evaluate([]);
        Assert.False(compatible);
    }

    private static EnvironmentNode Node(string id, string umbraco, string package) =>
        new(
            id,
            machineIdentity: "m",
            instanceIdentity: id,
            NodeRole.Single,
            applicationVersion: null,
            umbraco,
            package,
            DateTimeOffset.UtcNow,
            NodeHealthStatus.Healthy,
            cacheStatus: "Unknown",
            HostingProvider.Docker,
            NodeObservationKind.Confirmed);
}
