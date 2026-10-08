using UMBFY.Umbraco.EnvironmentManager.Domain.Bootstrap;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Health;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Services;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Dashboard;

public sealed class BootstrapCandidateTests
{
    [Fact]
    public void Evaluate_TargetWithSchema_IsNotCandidate()
    {
        Guid sourceId = Guid.Parse("d1111111-1111-4111-8111-111111111111");
        Guid targetId = Guid.Parse("d2222222-2222-4222-8222-222222222222");

        ManagedEnvironment source = Env(sourceId, "Source");
        ManagedEnvironment target = Env(targetId, "Target");

        EnvironmentSnapshot sourceSnap = Snap(sourceId,
        [
            new SnapshotItem(SnapshotItemKind.DocumentType, "home", "Home", "fp1"),
            new SnapshotItem(SnapshotItemKind.DataType, "text", "Text", "fp2"),
        ]);
        EnvironmentSnapshot targetSnap = Snap(targetId,
        [
            new SnapshotItem(SnapshotItemKind.DocumentType, "legacy", "Legacy", "fp3"),
            new SnapshotItem(SnapshotItemKind.DocumentType, "page", "Page", "fp4"),
            new SnapshotItem(SnapshotItemKind.DataType, "label", "Label", "fp5"),
        ]);

        BootstrapPreview preview = BootstrapCandidateEvaluator.Evaluate(
            source,
            target,
            sourceSnap,
            targetSnap,
            EnvironmentCapabilityCatalog.CreateEnv12Set(sourceId),
            EnvironmentCapabilityCatalog.CreateEnv12Set(targetId),
            nearZeroThreshold: 2);

        Assert.False(preview.IsBootstrapCandidate);
        Assert.Equal(BootstrapReadiness.NotCandidate, preview.Readiness);
        Assert.True(preview.TargetManagedItemCount > 2);
    }

    [Fact]
    public void Evaluate_EmptyTarget_WithSourceItems_IsReadyForReview()
    {
        Guid sourceId = Guid.Parse("d3333333-3333-4333-8333-333333333333");
        Guid targetId = Guid.Parse("d4444444-4444-4444-8444-444444444444");

        BootstrapPreview preview = BootstrapCandidateEvaluator.Evaluate(
            Env(sourceId, "Source"),
            Env(targetId, "Target"),
            Snap(sourceId, [new SnapshotItem(SnapshotItemKind.DocumentType, "home", "Home", "fp1")]),
            Snap(targetId, []),
            EnvironmentCapabilityCatalog.CreateEnv12Set(sourceId),
            EnvironmentCapabilityCatalog.CreateEnv12Set(targetId),
            nearZeroThreshold: 2);

        Assert.True(preview.IsBootstrapCandidate);
        Assert.Equal(BootstrapReadiness.ReadyForReview, preview.Readiness);
        Assert.Equal(0, preview.TargetManagedItemCount);
    }

    private static ManagedEnvironment Env(Guid id, string name) =>
        new(
            id,
            name,
            EnvironmentType.Staging,
            null,
            true,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            connection: new EnvironmentConnectionState(
                AuthenticationType.None,
                null,
                name.ToLowerInvariant(),
                name.ToLowerInvariant(),
                ConnectionStatus.Healthy,
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow,
                "18.0",
                "0.12",
                1,
                HealthState.Healthy,
                "ok",
                EnvironmentCapabilityCatalog.LocalCapabilityNames));

    private static EnvironmentSnapshot Snap(Guid environmentId, SnapshotItem[] items) =>
        new(
            Guid.NewGuid(),
            environmentId,
            DateTimeOffset.UtcNow,
            "v1",
            items,
            SnapshotCaptureStatus.Completed);
}
