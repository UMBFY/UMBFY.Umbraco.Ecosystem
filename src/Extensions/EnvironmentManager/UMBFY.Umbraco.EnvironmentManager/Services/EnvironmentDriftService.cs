using System.Collections.Concurrent;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Drift;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>
/// Orchestrates baseline management and drift checks using ENV-03 comparison results.
/// Controllers must not implement drift algorithms.
/// </summary>
public sealed class EnvironmentDriftService : IEnvironmentDriftService
{
    private static readonly ConcurrentDictionary<Guid, byte> ActiveChecks = new();

    private readonly IEnvironmentRegistry _registry;
    private readonly ISnapshotStore _snapshots;
    private readonly ISnapshotCaptureService _capture;
    private readonly IComparisonStore _comparisons;
    private readonly SnapshotComparisonEngine _comparisonEngine;
    private readonly DriftEvaluator _evaluator;
    private readonly IDriftStore _drift;

    public EnvironmentDriftService(
        IEnvironmentRegistry registry,
        ISnapshotStore snapshots,
        ISnapshotCaptureService capture,
        IComparisonStore comparisons,
        SnapshotComparisonEngine comparisonEngine,
        DriftEvaluator evaluator,
        IDriftStore drift)
    {
        _registry = Ensure.NotNull(registry, nameof(registry));
        _snapshots = Ensure.NotNull(snapshots, nameof(snapshots));
        _capture = Ensure.NotNull(capture, nameof(capture));
        _comparisons = Ensure.NotNull(comparisons, nameof(comparisons));
        _comparisonEngine = Ensure.NotNull(comparisonEngine, nameof(comparisonEngine));
        _evaluator = Ensure.NotNull(evaluator, nameof(evaluator));
        _drift = Ensure.NotNull(drift, nameof(drift));
    }

    public Task<EnvironmentBaseline?> GetBaselineAsync(Guid environmentId, CancellationToken cancellationToken = default) =>
        _drift.GetBaselineAsync(environmentId, cancellationToken);

    public async Task<EnvironmentBaseline> SetBaselineAsync(
        Guid environmentId,
        Guid snapshotId,
        string? reason = null,
        string? actor = null,
        CancellationToken cancellationToken = default)
    {
        ManagedEnvironment environment = await RequireEnvironmentAsync(environmentId, cancellationToken).ConfigureAwait(false);
        EnvironmentSnapshot snapshot = await _snapshots.GetByIdAsync(environmentId, snapshotId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Snapshot was not found for this environment.");
        if (snapshot.Scope is not null)
        {
            throw new InvalidOperationException("Drift is about the schema. Use a snapshot without content.");
        }

        if (!snapshot.IsSuccessful)
        {
            throw new InvalidOperationException(
                $"Snapshot '{snapshotId}' is not Completed (status={snapshot.Status}).");
        }

        if (!SnapshotSchemaVersion.IsCompatible(snapshot.SchemaVersion))
        {
            throw new InvalidOperationException($"Unsupported snapshot schema '{snapshot.SchemaVersion}'.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        EnvironmentBaseline? previous = await _drift.GetBaselineAsync(environmentId, cancellationToken).ConfigureAwait(false);
        var baseline = new EnvironmentBaseline(
            environmentId,
            snapshot.SnapshotId,
            snapshot.StateFingerprint,
            now,
            actor,
            reason,
            environment.Connection.VerifiedRemoteIdentity ?? environment.Connection.ExpectedRemoteIdentity,
            baselineLineageId: Guid.NewGuid());

        BaselineHistoryEntry? superseded = null;
        if (previous is not null)
        {
            IReadOnlyList<BaselineHistoryEntry> history = await _drift
                .ListBaselineHistoryAsync(environmentId, 0, 1, cancellationToken)
                .ConfigureAwait(false);
            BaselineHistoryEntry? currentHistory = history.FirstOrDefault(h => h.IsCurrent);
            if (currentHistory is not null)
            {
                superseded = new BaselineHistoryEntry(
                    currentHistory.Id,
                    currentHistory.EnvironmentId,
                    currentHistory.SnapshotId,
                    currentHistory.Fingerprint,
                    currentHistory.EstablishedUtc,
                    currentHistory.EstablishedBy,
                    currentHistory.Reason,
                    now,
                    currentHistory.BaselineLineageId,
                    currentHistory.RemoteIdentityAtEstablishment);
            }

            // Resolve open findings from the previous baseline lineage (baseline change supersedes them).
            IReadOnlyList<DriftFinding> open = await _drift
                .ListOpenFindingsAsync(environmentId, previous.BaselineLineageId, cancellationToken)
                .ConfigureAwait(false);
            if (open.Count > 0)
            {
                DriftFinding[] resolved = open.Select(f => new DriftFinding(
                    f.Id,
                    f.EnvironmentId,
                    f.BaselineLineageId,
                    f.Signature,
                    f.Kind,
                    f.DifferenceState,
                    f.Severity,
                    DriftFindingStatus.Resolved,
                    f.FirstDetectedUtc,
                    f.LastDetectedUtc,
                    f.BaselineSnapshotId,
                    f.CurrentSnapshotId,
                    f.LogicalIdentity,
                    f.StableKey,
                    f.DisplayName,
                    f.ExpectedFingerprint,
                    f.CurrentFingerprint,
                    f.FieldDifferences,
                    "Resolved because the baseline was explicitly changed.",
                    now,
                    f.AcknowledgedBy,
                    f.AcknowledgedUtc,
                    f.AcknowledgementNote,
                    f.PreviousFindingId,
                    f.Occurrence)).ToArray();
                DriftEvent[] resolveEvents = resolved.Select(f => new DriftEvent(
                    Guid.NewGuid(),
                    environmentId,
                    DriftEventKind.DriftResolved,
                    now,
                    f.Id,
                    actor: actor,
                    detail: "Baseline changed.")).ToArray();
                await _drift.ResolveFindingsForBaselineChangeAsync(environmentId, resolved, resolveEvents, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        var historyEntry = new BaselineHistoryEntry(
            Guid.NewGuid(),
            environmentId,
            baseline.SnapshotId,
            baseline.Fingerprint,
            now,
            actor,
            reason,
            supersededUtc: null,
            baseline.BaselineLineageId,
            baseline.RemoteIdentityAtEstablishment);

        var evt = new DriftEvent(
            Guid.NewGuid(),
            environmentId,
            previous is null ? DriftEventKind.BaselineEstablished : DriftEventKind.BaselineChanged,
            now,
            actor: actor,
            detail: previous is null
                ? $"Baseline set to snapshot {snapshotId:D}."
                : $"Baseline changed from {previous.SnapshotId:D} to {snapshotId:D}.");

        await _drift.SaveBaselineAsync(baseline, historyEntry, superseded, evt, cancellationToken).ConfigureAwait(false);
        return baseline;
    }

    public Task<IReadOnlyList<BaselineHistoryEntry>> GetBaselineHistoryAsync(
        Guid environmentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default) =>
        _drift.ListBaselineHistoryAsync(environmentId, skip, take, cancellationToken);

    public async Task<DriftCheck> CheckDriftAsync(
        Guid environmentId,
        Guid? currentSnapshotId = null,
        bool captureFreshSnapshot = true,
        string? actor = null,
        CancellationToken cancellationToken = default)
    {
        if (!ActiveChecks.TryAdd(environmentId, 0))
        {
            throw new InvalidOperationException("A drift check is already running for this environment.");
        }

        DateTimeOffset started = DateTimeOffset.UtcNow;
        Guid checkId = Guid.NewGuid();
        try
        {
            ManagedEnvironment environment = await RequireEnvironmentAsync(environmentId, cancellationToken)
                .ConfigureAwait(false);
            EnvironmentBaseline? baseline = await _drift.GetBaselineAsync(environmentId, cancellationToken)
                .ConfigureAwait(false);
            if (baseline is null)
            {
                return await PersistFailedAsync(
                        checkId,
                        environmentId,
                        started,
                        "NoBaseline",
                        "No expected baseline has been established.",
                        actor,
                        cancellationToken)
                    .ConfigureAwait(false);
            }

            // Identity safety: do not reuse a baseline when verified remote identity changed.
            string? currentIdentity = environment.Connection.VerifiedRemoteIdentity
                                      ?? environment.Connection.ExpectedRemoteIdentity;
            if (!string.IsNullOrWhiteSpace(baseline.RemoteIdentityAtEstablishment)
                && !string.IsNullOrWhiteSpace(currentIdentity)
                && !string.Equals(baseline.RemoteIdentityAtEstablishment, currentIdentity, StringComparison.Ordinal))
            {
                return await PersistFailedAsync(
                        checkId,
                        environmentId,
                        started,
                        "IdentityMismatch",
                        $"Baseline was established for identity '{baseline.RemoteIdentityAtEstablishment}' but environment identity is now '{currentIdentity}'. Re-establish the baseline explicitly.",
                        actor,
                        cancellationToken)
                    .ConfigureAwait(false);
            }

            EnvironmentSnapshot expected = await _snapshots
                .GetByIdAsync(environmentId, baseline.SnapshotId, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new InvalidOperationException("Baseline snapshot is missing.");

            EnvironmentSnapshot current;
            if (currentSnapshotId is not null && currentSnapshotId != Guid.Empty && !captureFreshSnapshot)
            {
                current = await _snapshots.GetByIdAsync(environmentId, currentSnapshotId.Value, cancellationToken)
                    .ConfigureAwait(false)
                    ?? throw new InvalidOperationException("Current snapshot was not found.");
                if (current.Scope is not null)
                {
                    throw new InvalidOperationException("Drift is about the schema. Use a snapshot without content.");
                }
            }
            else
            {
                current = await _capture.CaptureAsync(environmentId, actor: actor ?? "drift-check", cancellationToken)
                    .ConfigureAwait(false);
            }

            if (!current.IsSuccessful)
            {
                return await PersistFailedAsync(
                        checkId,
                        environmentId,
                        started,
                        current.ErrorCode ?? "SnapshotFailed",
                        current.ErrorMessage ?? "Current snapshot capture failed.",
                        actor,
                        cancellationToken,
                        baseline.SnapshotId,
                        current.SnapshotId)
                    .ConfigureAwait(false);
            }

            // Rebind expected snapshot environment id to match current for comparison model constraints.
            var expectedForCompare = new EnvironmentSnapshot(
                expected.SnapshotId,
                environmentId,
                expected.CapturedUtc,
                expected.SchemaVersion,
                expected.Items,
                expected.Status,
                expected.RemoteEnvironmentIdentity,
                expected.UmbracoVersion,
                expected.PackageVersion,
                expected.StateFingerprint,
                expected.ErrorCode,
                expected.ErrorMessage,
                expected.CollectorDurationsMs);

            var currentForCompare = new EnvironmentSnapshot(
                current.SnapshotId,
                environmentId,
                current.CapturedUtc,
                current.SchemaVersion,
                current.Items,
                current.Status,
                current.RemoteEnvironmentIdentity,
                current.UmbracoVersion,
                current.PackageVersion,
                current.StateFingerprint,
                current.ErrorCode,
                current.ErrorMessage,
                current.CollectorDurationsMs);

            EnvironmentComparison comparison = _comparisonEngine.Compare(
                expectedForCompare,
                currentForCompare,
                comparisonId: Guid.NewGuid(),
                createdUtc: DateTimeOffset.UtcNow);
            await _comparisons.SaveAsync(comparison, cancellationToken).ConfigureAwait(false);

            DriftEvaluationResult evaluation = _evaluator.Evaluate(
                environmentId,
                comparison,
                baseline.BaselineLineageId,
                DateTimeOffset.UtcNow);

            DateTimeOffset now = DateTimeOffset.UtcNow;
            IReadOnlyList<DriftFinding> open = await _drift
                .ListOpenFindingsAsync(environmentId, baseline.BaselineLineageId, cancellationToken)
                .ConfigureAwait(false);
            var openBySignature = open.ToDictionary(f => f.Signature, StringComparer.Ordinal);
            var seenSignatures = new HashSet<string>(StringComparer.Ordinal);

            var upserts = new List<DriftFinding>();
            var events = new List<DriftEvent>();
            int newCount = 0;
            int acknowledgedCount = 0;

            foreach (DriftFindingCandidate candidate in evaluation.Candidates)
            {
                seenSignatures.Add(candidate.Signature);
                if (openBySignature.TryGetValue(candidate.Signature, out DriftFinding? existing))
                {
                    var updated = new DriftFinding(
                        existing.Id,
                        existing.EnvironmentId,
                        existing.BaselineLineageId,
                        existing.Signature,
                        candidate.Kind,
                        candidate.DifferenceState,
                        candidate.Severity,
                        existing.Status, // preserve Active/Acknowledged
                        existing.FirstDetectedUtc,
                        now,
                        baseline.SnapshotId,
                        current.SnapshotId,
                        candidate.LogicalIdentity,
                        candidate.StableKey,
                        candidate.DisplayName,
                        candidate.ExpectedFingerprint,
                        candidate.CurrentFingerprint,
                        candidate.FieldDifferences,
                        candidate.Reason,
                        resolvedUtc: null,
                        existing.AcknowledgedBy,
                        existing.AcknowledgedUtc,
                        existing.AcknowledgementNote,
                        existing.PreviousFindingId,
                        existing.Occurrence);
                    upserts.Add(updated);
                    if (updated.Status == DriftFindingStatus.Acknowledged)
                    {
                        acknowledgedCount++;
                    }

                    events.Add(new DriftEvent(
                        Guid.NewGuid(),
                        environmentId,
                        DriftEventKind.DriftDetected,
                        now,
                        updated.Id,
                        checkId,
                        actor,
                        "Existing drift still present."));
                    continue;
                }

                DriftFinding? previous = await _drift
                    .FindLatestBySignatureAsync(environmentId, candidate.Signature, cancellationToken)
                    .ConfigureAwait(false);

                bool reopen = previous is not null && previous.Status == DriftFindingStatus.Resolved;
                var finding = new DriftFinding(
                    Guid.NewGuid(),
                    environmentId,
                    baseline.BaselineLineageId,
                    candidate.Signature,
                    candidate.Kind,
                    candidate.DifferenceState,
                    candidate.Severity,
                    DriftFindingStatus.Active,
                    now,
                    now,
                    baseline.SnapshotId,
                    current.SnapshotId,
                    candidate.LogicalIdentity,
                    candidate.StableKey,
                    candidate.DisplayName,
                    candidate.ExpectedFingerprint,
                    candidate.CurrentFingerprint,
                    candidate.FieldDifferences,
                    candidate.Reason,
                    previousFindingId: reopen ? previous!.Id : null,
                    occurrence: reopen ? previous!.Occurrence + 1 : 1);
                upserts.Add(finding);
                newCount++;
                events.Add(new DriftEvent(
                    Guid.NewGuid(),
                    environmentId,
                    reopen ? DriftEventKind.DriftReopened : DriftEventKind.DriftDetected,
                    now,
                    finding.Id,
                    checkId,
                    actor,
                    reopen ? "Previously resolved drift reappeared." : "New drift finding."));
            }

            var resolved = new List<DriftFinding>();
            foreach (DriftFinding openFinding in open.Where(f => !seenSignatures.Contains(f.Signature)))
            {
                var closed = new DriftFinding(
                    openFinding.Id,
                    openFinding.EnvironmentId,
                    openFinding.BaselineLineageId,
                    openFinding.Signature,
                    openFinding.Kind,
                    openFinding.DifferenceState,
                    openFinding.Severity,
                    DriftFindingStatus.Resolved,
                    openFinding.FirstDetectedUtc,
                    openFinding.LastDetectedUtc,
                    openFinding.BaselineSnapshotId,
                    current.SnapshotId,
                    openFinding.LogicalIdentity,
                    openFinding.StableKey,
                    openFinding.DisplayName,
                    openFinding.ExpectedFingerprint,
                    openFinding.CurrentFingerprint,
                    openFinding.FieldDifferences,
                    openFinding.Reason,
                    now,
                    openFinding.AcknowledgedBy,
                    openFinding.AcknowledgedUtc,
                    openFinding.AcknowledgementNote,
                    openFinding.PreviousFindingId,
                    openFinding.Occurrence);
                resolved.Add(closed);
                events.Add(new DriftEvent(
                    Guid.NewGuid(),
                    environmentId,
                    DriftEventKind.DriftResolved,
                    now,
                    closed.Id,
                    checkId,
                    actor,
                    "Drift no longer present against expected baseline."));
            }

            int activeCount = upserts.Count(f => f.Status is DriftFindingStatus.Active or DriftFindingStatus.Acknowledged);
            events.Add(new DriftEvent(
                Guid.NewGuid(),
                environmentId,
                DriftEventKind.DriftCheckCompleted,
                now,
                checkId: checkId,
                actor: actor,
                detail: $"Status={evaluation.Status}; new={newCount}; resolved={resolved.Count}; active={activeCount}."));

            var check = new DriftCheck(
                checkId,
                environmentId,
                baseline.SnapshotId,
                current.SnapshotId,
                comparison.Id,
                evaluation.Status,
                started,
                now,
                activeCount,
                newCount,
                resolved.Count,
                acknowledgedCount,
                actor: actor);

            return await _drift.SaveCheckAsync(check, upserts, resolved, events, cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("already running", StringComparison.OrdinalIgnoreCase))
        {
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return await PersistFailedAsync(
                    checkId,
                    environmentId,
                    started,
                    "DriftCheckFailed",
                    ex.Message,
                    actor,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            ActiveChecks.TryRemove(environmentId, out _);
        }
    }

    public async Task<DriftSummary> GetSummaryAsync(Guid environmentId, CancellationToken cancellationToken = default)
    {
        EnvironmentBaseline? baseline = await _drift.GetBaselineAsync(environmentId, cancellationToken).ConfigureAwait(false);
        DriftCheck? latest = await _drift.GetLatestCheckAsync(environmentId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<DriftFinding> findings = await _drift
            .ListFindingsAsync(environmentId, take: 200, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        int active = findings.Count(f => f.Status == DriftFindingStatus.Active);
        int acknowledged = findings.Count(f => f.Status == DriftFindingStatus.Acknowledged);
        int resolved = findings.Count(f => f.Status == DriftFindingStatus.Resolved);
        IEnumerable<DriftFinding> open = findings.Where(f => f.Status is DriftFindingStatus.Active or DriftFindingStatus.Acknowledged);

        DriftStatus status = latest?.Status
                             ?? (baseline is null ? DriftStatus.Unknown : DriftStatus.Clean);

        return new DriftSummary(
            status,
            active,
            acknowledged,
            resolved,
            open.Count(f => f.Severity == DriftSeverity.Info),
            open.Count(f => f.Severity == DriftSeverity.Low),
            open.Count(f => f.Severity == DriftSeverity.Medium),
            open.Count(f => f.Severity == DriftSeverity.High),
            open.Count(f => f.Severity == DriftSeverity.Critical),
            latest?.CompletedUtc ?? latest?.StartedUtc,
            baseline?.SnapshotId,
            baseline?.EstablishedUtc);
    }

    public Task<DriftCheck?> GetCheckAsync(Guid checkId, CancellationToken cancellationToken = default) =>
        _drift.GetCheckAsync(checkId, cancellationToken);

    public Task<IReadOnlyList<DriftCheck>> ListChecksAsync(
        Guid environmentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default) =>
        _drift.ListChecksAsync(environmentId, skip, take, cancellationToken);

    public Task<DriftFinding?> GetFindingAsync(Guid findingId, CancellationToken cancellationToken = default) =>
        _drift.GetFindingAsync(findingId, cancellationToken);

    public Task<IReadOnlyList<DriftFinding>> ListFindingsAsync(
        Guid environmentId,
        DriftFindingStatus? status = null,
        DriftSeverity? severity = null,
        SnapshotItemKind? kind = null,
        string? differenceState = null,
        string? search = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default) =>
        _drift.ListFindingsAsync(
            environmentId,
            status,
            severity,
            kind?.ToString(),
            differenceState,
            search,
            skip,
            take,
            cancellationToken);

    public async Task<DriftFinding> AcknowledgeFindingAsync(
        Guid findingId,
        string? note = null,
        string? actor = null,
        CancellationToken cancellationToken = default)
    {
        DriftFinding finding = await _drift.GetFindingAsync(findingId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Finding '{findingId}' was not found.");

        if (finding.Status == DriftFindingStatus.Resolved)
        {
            throw new InvalidOperationException("Resolved findings cannot be acknowledged.");
        }

        if (!string.IsNullOrWhiteSpace(note) && note.Length > EnvironmentManagerConstants.MaxAcknowledgementNoteLength)
        {
            throw new InvalidOperationException(
                $"Acknowledgement note exceeds {EnvironmentManagerConstants.MaxAcknowledgementNoteLength} characters.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        var acknowledged = new DriftFinding(
            finding.Id,
            finding.EnvironmentId,
            finding.BaselineLineageId,
            finding.Signature,
            finding.Kind,
            finding.DifferenceState,
            finding.Severity,
            DriftFindingStatus.Acknowledged,
            finding.FirstDetectedUtc,
            finding.LastDetectedUtc,
            finding.BaselineSnapshotId,
            finding.CurrentSnapshotId,
            finding.LogicalIdentity,
            finding.StableKey,
            finding.DisplayName,
            finding.ExpectedFingerprint,
            finding.CurrentFingerprint,
            finding.FieldDifferences,
            finding.Reason,
            finding.ResolvedUtc,
            actor,
            now,
            note,
            finding.PreviousFindingId,
            finding.Occurrence);

        var evt = new DriftEvent(
            Guid.NewGuid(),
            finding.EnvironmentId,
            DriftEventKind.DriftAcknowledged,
            now,
            finding.Id,
            actor: actor,
            detail: string.IsNullOrWhiteSpace(note) ? "Finding acknowledged." : note.Trim());

        return await _drift.AcknowledgeFindingAsync(acknowledged, evt, cancellationToken).ConfigureAwait(false);
    }

    public Task<IReadOnlyList<DriftEvent>> ListEventsAsync(
        Guid environmentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default) =>
        _drift.ListEventsAsync(environmentId, skip, take, cancellationToken);

    private async Task<ManagedEnvironment> RequireEnvironmentAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        ManagedEnvironment? environment = await _registry.GetByIdAsync(environmentId, cancellationToken).ConfigureAwait(false);
        return environment ?? throw new InvalidOperationException("Environment was not found.");
    }

    private async Task<DriftCheck> PersistFailedAsync(
        Guid checkId,
        Guid environmentId,
        DateTimeOffset started,
        string errorCode,
        string errorMessage,
        string? actor,
        CancellationToken cancellationToken,
        Guid? baselineSnapshotId = null,
        Guid? currentSnapshotId = null)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var check = new DriftCheck(
            checkId,
            environmentId,
            baselineSnapshotId,
            currentSnapshotId,
            comparisonId: null,
            DriftStatus.Failed,
            started,
            now,
            errorCode: errorCode,
            errorMessage: errorMessage,
            actor: actor);
        var evt = new DriftEvent(
            Guid.NewGuid(),
            environmentId,
            DriftEventKind.DriftCheckFailed,
            now,
            checkId: checkId,
            actor: actor,
            detail: $"{errorCode}: {errorMessage}");
        return await _drift.SaveCheckAsync(check, Array.Empty<DriftFinding>(), Array.Empty<DriftFinding>(), [evt], cancellationToken)
            .ConfigureAwait(false);
    }
}
