using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Snapshots;
using Xunit;
using EnvironmentType = UMBFY.Umbraco.EnvironmentManager.Domain.Environments.EnvironmentType;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Services;

public sealed class LiveValidationOptionsTests
{
    [Fact]
    public void LiveValidation_Defaults_AreDisabledAndUseStableLocalEnvironmentId()
    {
        var options = new EnvironmentManagerOptions();

        Assert.False(options.LiveValidation.Enabled);
        Assert.Equal(Guid.Parse("11111111-1111-4111-8111-111111111111"), options.LiveValidation.LocalEnvironmentId);
        Assert.Equal("env02Article", options.LiveValidation.DocumentTypeAlias);
        Assert.Equal("title", options.LiveValidation.MutatedPropertyAlias);
    }

    [Fact]
    public void IntegrityValidator_RejectsTamperedCanonicalData_KeepingStaleFingerprint()
    {
        SnapshotItem clean = SnapshotItemFactory.Create(
            SnapshotItemKind.DocumentType,
            Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0001"),
            "ENV02 Article",
            new { alias = "env02Article", mandatory = false },
            logicalAlias: "env02Article");

        var snapshot = new EnvironmentSnapshot(
            Guid.NewGuid(),
            Guid.Parse("11111111-1111-4111-8111-111111111111"),
            DateTimeOffset.UtcNow,
            SnapshotSchemaVersion.CurrentLabel,
            [clean],
            SnapshotCaptureStatus.Completed,
            remoteEnvironmentIdentity: "validation-source");

        var tamperedItem = new SnapshotItem(
            clean.Kind,
            clean.StableKey,
            clean.DisplayName,
            clean.Fingerprint,
            clean.Attributes,
            clean.ParentIdentity,
            clean.CanonicalData + "/*tamper*/",
            clean.LogicalAlias);

        var tampered = new EnvironmentSnapshot(
            Guid.NewGuid(),
            snapshot.EnvironmentId,
            DateTimeOffset.UtcNow,
            snapshot.SchemaVersion,
            [tamperedItem],
            SnapshotCaptureStatus.Completed,
            snapshot.RemoteEnvironmentIdentity,
            stateFingerprint: snapshot.StateFingerprint);

        var environment = new ManagedEnvironment(
            snapshot.EnvironmentId,
            "Live Validation Local",
            EnvironmentType.Local,
            endpoint: null,
            isEnabled: true,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);

        SnapshotIntegrityValidator.ValidationResult result = new SnapshotIntegrityValidator().Validate(tampered, environment);

        Assert.False(result.IsValid);
        Assert.Equal("SnapshotIntegrityFailure", result.ErrorCode);
    }
}
