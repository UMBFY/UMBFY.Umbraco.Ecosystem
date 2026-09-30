using UMBFY.Umbraco.EnvironmentManager.Domain.Capabilities;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Domain;

public sealed class EnvironmentDomainTests
{
    [Fact]
    public void ManagedEnvironment_RequiresStableNonEmptyIdentity()
    {
        Assert.Throws<ArgumentException>(() => new ManagedEnvironment(
            Guid.Empty,
            "Prod",
            EnvironmentType.Production,
            new Uri("https://prod.example"),
            true,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow));
    }

    [Fact]
    public void ManagedEnvironment_EndpointIsNotAuthoritativeIdentity()
    {
        var id = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var environment = new ManagedEnvironment(
            id,
            "Staging",
            EnvironmentType.Staging,
            new Uri("https://staging.old.example"),
            true,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);

        var relocated = environment.WithEndpoint(new Uri("https://staging.new.example"), DateTimeOffset.UtcNow);

        Assert.Equal(id, relocated.Id);
        Assert.Equal("https://staging.new.example/", relocated.Endpoint!.AbsoluteUri);
        Assert.False(relocated.IsProduction);
    }

    [Theory]
    [InlineData(EnvironmentType.Local)]
    [InlineData(EnvironmentType.Development)]
    [InlineData(EnvironmentType.Testing)]
    [InlineData(EnvironmentType.Staging)]
    [InlineData(EnvironmentType.Production)]
    [InlineData(EnvironmentType.Custom)]
    public void EnvironmentType_IncludesRequiredValues(EnvironmentType type)
    {
        Assert.True(Enum.IsDefined(type));
    }

    [Fact]
    public void Production_IsExplicitEnvironmentType()
    {
        var environment = new ManagedEnvironment(
            Guid.NewGuid(),
            "Production",
            EnvironmentType.Production,
            null,
            true,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);

        Assert.True(environment.IsProduction);
        Assert.Equal(EnvironmentType.Production, environment.Type);
    }

    [Fact]
    public void CapabilitySet_EmptyDoesNotSupportPromotion()
    {
        var set = EnvironmentCapabilitySet.Empty(Guid.NewGuid());
        Assert.False(set.Supports(EnvironmentCapabilityKind.Promotion));
        Assert.Empty(set.Capabilities);
    }

    [Fact]
    public void Snapshot_RejectsDuplicateStableKeys()
    {
        var item = new SnapshotItem(SnapshotItemKind.DocumentType, "home", "Home", "fp1");
        Assert.Throws<ArgumentException>(() => new EnvironmentSnapshot(
            Guid.NewGuid(),
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            "v1",
            [item, new SnapshotItem(SnapshotItemKind.DocumentType, "home", "Home 2", "fp2")]));
    }

    [Fact]
    public void SnapshotItem_DoesNotAcceptEmptyFingerprint()
    {
        Assert.Throws<ArgumentException>(() =>
            new SnapshotItem(SnapshotItemKind.Content, "node-1", "Node", " "));
    }

    [Fact]
    public void Difference_ModelsSourceTargetDifference()
    {
        var source = new SnapshotItem(SnapshotItemKind.Template, "master", "Master", "aaa");
        var target = new SnapshotItem(SnapshotItemKind.Template, "master", "Master", "bbb");
        var difference = new EnvironmentDifference(
            SnapshotItemKind.Template,
            "master",
            DifferenceState.Modified,
            source,
            target,
            "Fingerprint changed");

        Assert.Equal(DifferenceState.Modified, difference.State);
        Assert.Same(source, difference.Source);
        Assert.Same(target, difference.Target);
    }

    [Theory]
    [InlineData(DifferenceState.Unchanged)]
    [InlineData(DifferenceState.Added)]
    [InlineData(DifferenceState.Modified)]
    [InlineData(DifferenceState.Removed)]
    [InlineData(DifferenceState.Conflict)]
    [InlineData(DifferenceState.Unknown)]
    public void DifferenceState_IncludesRequiredValues(DifferenceState state)
    {
        Assert.True(Enum.IsDefined(state));
    }

    [Fact]
    public void ComparisonResult_RequiresSourceAndTargetIdentities()
    {
        Assert.Throws<ArgumentException>(() => new EnvironmentComparisonResult(
            Guid.Empty,
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            Array.Empty<EnvironmentDifference>()));
    }
}
