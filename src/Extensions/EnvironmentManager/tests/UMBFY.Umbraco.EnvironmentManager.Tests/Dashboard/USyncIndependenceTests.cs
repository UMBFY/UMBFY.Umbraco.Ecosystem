using System.Reflection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Bootstrap;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Services;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Dashboard;

/// <summary>
/// ENV-12 uSync-independence evidence: supported schema promotion/bootstrap must not require uSync types.
/// </summary>
public sealed class USyncIndependenceTests
{
    [Fact]
    public void PackageAssembly_HasNoUSyncTypeReferences()
    {
        Assembly assembly = typeof(EnvironmentManagerConstants).Assembly;
        string[] referenced = assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
        Assert.DoesNotContain(referenced, name => name.Contains("uSync", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referenced, name => name.Contains("Jumoo", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void MutationSupportMatrix_SupportsCoreSchemaKinds_WithoutUSync()
    {
        SnapshotItemKind[] supported =
        [
            SnapshotItemKind.DocumentType,
            SnapshotItemKind.ElementType,
            SnapshotItemKind.DataType,
            SnapshotItemKind.Template,
            SnapshotItemKind.DictionaryItem,
            SnapshotItemKind.Language,
        ];

        foreach (SnapshotItemKind kind in supported)
        {
            Assert.True(MutationSupportMatrix.IsSupported(kind, Domain.Planning.PlanOperation.Create), kind.ToString());
            Assert.True(MutationSupportMatrix.IsSupported(kind, Domain.Planning.PlanOperation.Update), kind.ToString());
            Assert.True(MutationSupportMatrix.IsSupported(kind, Domain.Planning.PlanOperation.Delete), kind.ToString());
        }

        Assert.False(MutationSupportMatrix.IsSupported(SnapshotItemKind.Composition, Domain.Planning.PlanOperation.Create));
        Assert.False(MutationSupportMatrix.IsSupported(SnapshotItemKind.Domain, Domain.Planning.PlanOperation.Create));
    }

    [Fact]
    public void BootstrapCandidateEvaluator_TreatsEmptyTargetWithSourceAsCandidate()
    {
        var sourceItems = new[]
        {
            SnapshotItemFactory.CreateWithIdentity(
                SnapshotItemKind.DataType,
                "datatype:aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0c01",
                "ENV12 DT",
                new { key = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0c01"), name = "ENV12 DT", editorAlias = "Umbraco.Label" },
                "ENV12 DT"),
        };
        EnvironmentSnapshot source = new(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, SnapshotSchemaVersion.CurrentLabel, sourceItems);
        EnvironmentSnapshot target = new(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, SnapshotSchemaVersion.CurrentLabel, Array.Empty<SnapshotItem>());

        BootstrapReadiness readiness = BootstrapCandidateEvaluator.Evaluate(source, target, identityMatched: true, protocolCompatible: true);
        Assert.Equal(BootstrapReadiness.ReadyForReview, readiness);
    }
}
