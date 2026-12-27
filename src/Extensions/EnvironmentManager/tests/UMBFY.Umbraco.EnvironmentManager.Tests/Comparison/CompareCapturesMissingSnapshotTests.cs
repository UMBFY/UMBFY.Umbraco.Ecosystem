using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Services;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Comparison;

/// <summary>
/// Comparing environments that have not been snapshotted yet.
/// </summary>
/// <remarks>
/// Comparing used to fail outright when either side had no snapshot: "Source environment has no
/// successful snapshot." Whichever direction happened to have one worked, so the apparent fix was to
/// swap source and target — which silently compares the wrong way round and then plans a promotion
/// in that direction. Snapshots are housekeeping nobody asked about, and asking to compare already
/// implies taking one.
/// </remarks>
public sealed class CompareCapturesMissingSnapshotTests
{
    private static readonly Guid SourceId = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid TargetId = Guid.Parse("22222222-2222-4222-8222-222222222222");

    [Fact]
    public async Task A_source_with_no_snapshot_is_snapshotted_rather_than_refused()
    {
        var registry = new FakeRegistry();
        var snapshots = new FakeSnapshotStore();
        snapshots.Latest[TargetId] = Snapshot(TargetId);
        var capture = new FakeCapture();

        EnvironmentComparison comparison = await Service(registry, snapshots, capture)
            .CompareAsync(new ComparisonRequest(SourceId, TargetId, UseLatestSuccessfulSnapshots: true), "alice");

        Assert.Equal(SourceId, comparison.SourceEnvironmentId);
        Assert.Equal(TargetId, comparison.TargetEnvironmentId);
        Assert.Equal([SourceId], capture.Captured);
        Assert.Equal("alice", capture.LastActor);
    }

    [Fact]
    public async Task A_target_with_no_snapshot_is_snapshotted_too()
    {
        var snapshots = new FakeSnapshotStore();
        snapshots.Latest[SourceId] = Snapshot(SourceId);
        var capture = new FakeCapture();

        await Service(new FakeRegistry(), snapshots, capture)
            .CompareAsync(new ComparisonRequest(SourceId, TargetId, UseLatestSuccessfulSnapshots: true));

        Assert.Equal([TargetId], capture.Captured);
    }

    [Fact]
    public async Task An_existing_snapshot_is_reused_rather_than_recaptured()
    {
        // Capturing reads the whole environment, and a remote one over HTTP. Comparing twice in a row
        // must not pay that cost, and the second comparison must see the same state as the first.
        var snapshots = new FakeSnapshotStore();
        snapshots.Latest[SourceId] = Snapshot(SourceId);
        snapshots.Latest[TargetId] = Snapshot(TargetId);
        var capture = new FakeCapture();

        await Service(new FakeRegistry(), snapshots, capture)
            .CompareAsync(new ComparisonRequest(SourceId, TargetId, UseLatestSuccessfulSnapshots: true));

        Assert.Empty(capture.Captured);
    }

    [Fact]
    public async Task A_capture_that_fails_names_the_environment_and_the_reason()
    {
        // The operator sees this message and nothing else, so "has no successful snapshot" was no
        // help: it named neither which environment nor what to do about it.
        var snapshots = new FakeSnapshotStore();
        snapshots.Latest[TargetId] = Snapshot(TargetId);
        var capture = new FakeCapture
        {
            Result = id => Snapshot(id, SnapshotCaptureStatus.Failed, "Endpoint refused the connection."),
        };

        InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Service(new FakeRegistry(), snapshots, capture)
                .CompareAsync(new ComparisonRequest(SourceId, TargetId, UseLatestSuccessfulSnapshots: true)));

        Assert.Contains("Production", ex.Message, StringComparison.Ordinal);
        Assert.Contains("Endpoint refused the connection.", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_capture_already_in_flight_is_reported_as_a_wait()
    {
        // Two operators comparing at once is not a failure of either comparison.
        var snapshots = new FakeSnapshotStore();
        snapshots.Latest[TargetId] = Snapshot(TargetId);
        var capture = new FakeCapture
        {
            Result = _ => throw new InvalidOperationException("A capture is already running for this environment."),
        };

        InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Service(new FakeRegistry(), snapshots, capture)
                .CompareAsync(new ComparisonRequest(SourceId, TargetId, UseLatestSuccessfulSnapshots: true)));

        Assert.Contains("Compare again once it finishes.", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_explicitly_named_snapshot_is_never_replaced_by_a_fresh_capture()
    {
        // Naming a snapshot means comparing that exact state — often an older one, deliberately.
        // Capturing instead would answer a different question.
        var snapshots = new FakeSnapshotStore();
        Guid missing = Guid.Parse("33333333-3333-4333-8333-333333333333");
        snapshots.Latest[TargetId] = Snapshot(TargetId);
        var capture = new FakeCapture();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Service(new FakeRegistry(), snapshots, capture).CompareAsync(
                new ComparisonRequest(SourceId, TargetId, missing, null, UseLatestSuccessfulSnapshots: true)));

        Assert.Empty(capture.Captured);
    }

    private static EnvironmentComparisonService Service(
        FakeRegistry registry,
        FakeSnapshotStore snapshots,
        FakeCapture capture) =>
        new(registry, snapshots, new FakeComparisonStore(), new SnapshotComparisonEngine(), capture);

    private static EnvironmentSnapshot Snapshot(
        Guid environmentId,
        SnapshotCaptureStatus status = SnapshotCaptureStatus.Completed,
        string? errorMessage = null) =>
        new(
            Guid.NewGuid(),
            environmentId,
            DateTimeOffset.UnixEpoch,
            SnapshotSchemaVersion.CurrentLabel,
            [],
            status,
            errorMessage: errorMessage);

    private sealed class FakeRegistry : IEnvironmentRegistry
    {
        public Task<ManagedEnvironment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<ManagedEnvironment?>(new ManagedEnvironment(
                id,
                id == SourceId ? "Production" : "Local",
                id == SourceId ? EnvironmentType.Production : EnvironmentType.Local,
                null,
                true,
                DateTimeOffset.UnixEpoch,
                DateTimeOffset.UnixEpoch));

        public Task<IReadOnlyList<ManagedEnvironment>> GetAllAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ManagedEnvironment?> GetByVerifiedRemoteIdentityAsync(
            string remoteIdentity,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<ManagedEnvironment> RegisterAsync(
            EnvironmentRegistrationRequest request,
            EnvironmentConnectionState connection,
            string? actor = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<ManagedEnvironment?> UpdateAsync(
            Guid id,
            string name,
            EnvironmentType type,
            Uri? endpoint,
            bool isEnabled,
            EnvironmentConnectionState connection,
            string? actor = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ManagedEnvironment?> UpdateConnectionStateAsync(
            Guid id,
            EnvironmentConnectionState connection,
            string? actor = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class FakeSnapshotStore : ISnapshotStore
    {
        public Dictionary<Guid, EnvironmentSnapshot> Latest { get; } = [];

        public Task<EnvironmentSnapshot?> GetLatestSuccessfulAsync(
            Guid environmentId,
            ContentScope? scope,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<EnvironmentSnapshot?> GetLatestSuccessfulAsync(
            Guid environmentId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Latest.TryGetValue(environmentId, out EnvironmentSnapshot? s) ? s : null);

        public Task<EnvironmentSnapshot?> GetByIdAsync(
            Guid environmentId,
            Guid snapshotId,
            CancellationToken cancellationToken = default) => Task.FromResult<EnvironmentSnapshot?>(null);

        public Task<EnvironmentSnapshot> SaveAsync(
            EnvironmentSnapshot snapshot,
            CancellationToken cancellationToken = default) => Task.FromResult(snapshot);

        public Task<EnvironmentSnapshot?> GetBySnapshotIdAsync(
            Guid snapshotId,
            CancellationToken cancellationToken = default) => Task.FromResult<EnvironmentSnapshot?>(null);

        public Task<IReadOnlyList<SnapshotListEntry>> ListAsync(
            Guid environmentId,
            int skip = 0,
            int take = 50,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SnapshotListEntry>>([]);

        public Task<int> CountAsync(Guid environmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult(0);
    }

    private sealed class FakeComparisonStore : IComparisonStore
    {
        public Task<EnvironmentComparison> SaveAsync(
            EnvironmentComparison comparison,
            CancellationToken cancellationToken = default) => Task.FromResult(comparison);

        public Task<EnvironmentComparison?> GetByIdAsync(
            Guid comparisonId,
            CancellationToken cancellationToken = default) => Task.FromResult<EnvironmentComparison?>(null);

        public Task<EnvironmentComparison?> GetLatestForPairAsync(
            Guid sourceEnvironmentId,
            Guid targetEnvironmentId,
            CancellationToken cancellationToken = default) => Task.FromResult<EnvironmentComparison?>(null);

        public Task<IReadOnlyList<ComparisonListEntry>> ListAsync(
            Guid? sourceEnvironmentId = null,
            Guid? targetEnvironmentId = null,
            int skip = 0,
            int take = 50,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ComparisonListEntry>>([]);

        public Task<int> CountAsync(
            Guid? sourceEnvironmentId = null,
            Guid? targetEnvironmentId = null,
            CancellationToken cancellationToken = default) => Task.FromResult(0);

        public Task<bool> IsSnapshotReferencedAsync(
            Guid snapshotId,
            CancellationToken cancellationToken = default) => Task.FromResult(false);
    }

    private sealed class FakeCapture : ISnapshotCaptureService
    {
        public List<Guid> Captured { get; } = [];

        public string? LastActor { get; private set; }

        public Func<Guid, EnvironmentSnapshot> Result { get; init; } = id => Snapshot(id);

        public Task<EnvironmentSnapshot> CaptureAsync(
            Guid environmentId,
            ContentScope? scope,
            string? actor,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<EnvironmentSnapshot> CaptureAsync(
            Guid environmentId,
            string? actor = null,
            CancellationToken cancellationToken = default)
        {
            Captured.Add(environmentId);
            LastActor = actor;
            return Task.FromResult(Result(environmentId));
        }

        public Task<EnvironmentSnapshot> BuildLocalInstallSnapshotAsync(ContentScope? scope = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EnvironmentSnapshot?> GetAsync(
            Guid environmentId,
            Guid snapshotId,
            CancellationToken cancellationToken = default) => Task.FromResult<EnvironmentSnapshot?>(null);

        public Task<EnvironmentSnapshot?> GetLatestAsync(
            Guid environmentId,
            CancellationToken cancellationToken = default) => Task.FromResult<EnvironmentSnapshot?>(null);

        public Task<IReadOnlyList<SnapshotListEntry>> ListAsync(
            Guid environmentId,
            int skip = 0,
            int take = 50,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SnapshotListEntry>>([]);

        public Task<int> CountAsync(Guid environmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult(0);
    }
}
