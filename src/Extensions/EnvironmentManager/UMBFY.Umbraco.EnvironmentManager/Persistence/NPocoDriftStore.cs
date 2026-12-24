using System.Text.Json;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Drift;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

public sealed class NPocoDriftStore : IDriftStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IScopeProvider _scopeProvider;

    public NPocoDriftStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = Ensure.NotNull(scopeProvider, nameof(scopeProvider));
    }

    public Task<EnvironmentBaseline?> GetBaselineAsync(Guid environmentId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        BaselineDto? dto = scope.Database.SingleOrDefault<BaselineDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.BaselinesTableName} WHERE environmentId = @0",
            environmentId);
        return Task.FromResult(dto is null ? null : FromBaselineDto(dto));
    }

    public Task SaveBaselineAsync(
        EnvironmentBaseline baseline,
        BaselineHistoryEntry historyEntry,
        BaselineHistoryEntry? supersededPrevious,
        DriftEvent baselineEvent,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        BaselineDto? existing = scope.Database.SingleOrDefault<BaselineDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.BaselinesTableName} WHERE environmentId = @0",
            baseline.EnvironmentId);
        if (existing is null)
        {
            scope.Database.Insert(ToBaselineDto(baseline));
        }
        else
        {
            scope.Database.Update(ToBaselineDto(baseline));
        }

        if (supersededPrevious is not null)
        {
            scope.Database.Execute(
                $"""
                 UPDATE {EnvironmentManagerConstants.BaselineHistoryTableName}
                 SET supersededUtc = @0
                 WHERE id = @1 AND supersededUtc IS NULL
                 """,
                supersededPrevious.SupersededUtc!.Value.UtcDateTime,
                supersededPrevious.Id);
        }

        scope.Database.Insert(ToHistoryDto(historyEntry));
        scope.Database.Insert(ToEventDto(baselineEvent));
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<BaselineHistoryEntry>> ListBaselineHistoryAsync(
        Guid environmentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        skip = Math.Max(0, skip);
        take = Math.Clamp(take, 1, 200);
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<BaselineHistoryDto> rows = scope.Database.SkipTake<BaselineHistoryDto>(
            skip,
            take,
            $"""
             SELECT * FROM {EnvironmentManagerConstants.BaselineHistoryTableName}
             WHERE environmentId = @0
             ORDER BY establishedUtc DESC
             """,
            environmentId);
        return Task.FromResult<IReadOnlyList<BaselineHistoryEntry>>(
            rows.Select(FromHistoryDto).ToArray());
    }

    public Task<DriftCheck> SaveCheckAsync(
        DriftCheck check,
        IReadOnlyList<DriftFinding> upsertFindings,
        IReadOnlyList<DriftFinding> resolveFindings,
        IReadOnlyList<DriftEvent> events,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Insert(ToCheckDto(check));
        foreach (DriftFinding finding in upsertFindings)
        {
            DriftFindingDto? existing = scope.Database.SingleOrDefault<DriftFindingDto>(
                $"SELECT * FROM {EnvironmentManagerConstants.DriftFindingsTableName} WHERE id = @0",
                finding.Id);
            if (existing is null)
            {
                scope.Database.Insert(ToFindingDto(finding));
            }
            else
            {
                scope.Database.Update(ToFindingDto(finding));
            }
        }

        foreach (DriftFinding finding in resolveFindings)
        {
            scope.Database.Update(ToFindingDto(finding));
        }

        foreach (DriftEvent evt in events)
        {
            scope.Database.Insert(ToEventDto(evt));
        }

        scope.Complete();
        return Task.FromResult(check);
    }

    public Task<DriftCheck?> GetCheckAsync(Guid checkId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        DriftCheckDto? dto = scope.Database.SingleOrDefault<DriftCheckDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.DriftChecksTableName} WHERE id = @0",
            checkId);
        return Task.FromResult(dto is null ? null : FromCheckDto(dto));
    }

    public Task<DriftCheck?> GetLatestCheckAsync(Guid environmentId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        DriftCheckDto? dto = scope.Database.FirstOrDefault<DriftCheckDto>(
            $"""
             SELECT * FROM {EnvironmentManagerConstants.DriftChecksTableName}
             WHERE environmentId = @0
             ORDER BY startedUtc DESC
             """,
            environmentId);
        return Task.FromResult(dto is null ? null : FromCheckDto(dto));
    }

    public Task<IReadOnlyList<DriftCheck>> ListChecksAsync(
        Guid environmentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        skip = Math.Max(0, skip);
        take = Math.Clamp(take, 1, 200);
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<DriftCheckDto> rows = scope.Database.SkipTake<DriftCheckDto>(
            skip,
            take,
            $"""
             SELECT * FROM {EnvironmentManagerConstants.DriftChecksTableName}
             WHERE environmentId = @0
             ORDER BY startedUtc DESC
             """,
            environmentId);
        return Task.FromResult<IReadOnlyList<DriftCheck>>(
            rows.Select(FromCheckDto).ToArray());
    }

    public Task<DriftFinding?> GetFindingAsync(Guid findingId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        DriftFindingDto? dto = scope.Database.SingleOrDefault<DriftFindingDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.DriftFindingsTableName} WHERE id = @0",
            findingId);
        return Task.FromResult(dto is null ? null : FromFindingDto(dto));
    }

    public Task<IReadOnlyList<DriftFinding>> ListFindingsAsync(
        Guid environmentId,
        DriftFindingStatus? status = null,
        DriftSeverity? severity = null,
        string? kind = null,
        string? differenceState = null,
        string? search = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        skip = Math.Max(0, skip);
        take = Math.Clamp(take, 1, 200);
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        IEnumerable<DriftFinding> query = FilterFindings(
            scope.Database.Fetch<DriftFindingDto>(
                $"SELECT * FROM {EnvironmentManagerConstants.DriftFindingsTableName} WHERE environmentId = @0",
                environmentId).Select(FromFindingDto),
            status,
            severity,
            kind,
            differenceState,
            search);
        return Task.FromResult<IReadOnlyList<DriftFinding>>(
            query.OrderByDescending(f => f.LastDetectedUtc).Skip(skip).Take(take).ToArray());
    }

    public Task<int> CountFindingsAsync(
        Guid environmentId,
        DriftFindingStatus? status = null,
        DriftSeverity? severity = null,
        string? kind = null,
        string? differenceState = null,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        IEnumerable<DriftFinding> query = FilterFindings(
            scope.Database.Fetch<DriftFindingDto>(
                $"SELECT * FROM {EnvironmentManagerConstants.DriftFindingsTableName} WHERE environmentId = @0",
                environmentId).Select(FromFindingDto),
            status,
            severity,
            kind,
            differenceState,
            search);
        return Task.FromResult(query.Count());
    }

    public Task<IReadOnlyList<DriftFinding>> ListOpenFindingsAsync(
        Guid environmentId,
        Guid baselineLineageId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<DriftFindingDto> rows = scope.Database.Fetch<DriftFindingDto>(
            $"""
             SELECT * FROM {EnvironmentManagerConstants.DriftFindingsTableName}
             WHERE environmentId = @0 AND baselineLineageId = @1 AND status IN (@2, @3)
             """,
            environmentId,
            baselineLineageId,
            (int)DriftFindingStatus.Active,
            (int)DriftFindingStatus.Acknowledged);
        return Task.FromResult<IReadOnlyList<DriftFinding>>(rows.Select(FromFindingDto).ToArray());
    }

    public Task<DriftFinding?> FindLatestBySignatureAsync(
        Guid environmentId,
        string signature,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<DriftFindingDto> rows = scope.Database.Fetch<DriftFindingDto>(
            $"""
             SELECT * FROM {EnvironmentManagerConstants.DriftFindingsTableName}
             WHERE environmentId = @0 AND signature = @1
             ORDER BY occurrence DESC, firstDetectedUtc DESC
             """,
            environmentId,
            signature);
        DriftFindingDto? dto = rows.FirstOrDefault();
        return Task.FromResult(dto is null ? null : FromFindingDto(dto));
    }

    public Task<DriftFinding> AcknowledgeFindingAsync(
        DriftFinding finding,
        DriftEvent acknowledgeEvent,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Update(ToFindingDto(finding));
        scope.Database.Insert(ToEventDto(acknowledgeEvent));
        scope.Complete();
        return Task.FromResult(finding);
    }

    public Task<IReadOnlyList<DriftEvent>> ListEventsAsync(
        Guid environmentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        skip = Math.Max(0, skip);
        take = Math.Clamp(take, 1, 200);
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<DriftEventDto> rows = scope.Database.SkipTake<DriftEventDto>(
            skip,
            take,
            $"""
             SELECT * FROM {EnvironmentManagerConstants.DriftEventsTableName}
             WHERE environmentId = @0
             ORDER BY occurredUtc DESC
             """,
            environmentId);
        return Task.FromResult<IReadOnlyList<DriftEvent>>(
            rows.Select(FromEventDto).ToArray());
    }

    public Task ResolveFindingsForBaselineChangeAsync(
        Guid environmentId,
        IReadOnlyList<DriftFinding> findings,
        IReadOnlyList<DriftEvent> events,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        foreach (DriftFinding finding in findings)
        {
            scope.Database.Update(ToFindingDto(finding));
        }

        foreach (DriftEvent evt in events)
        {
            scope.Database.Insert(ToEventDto(evt));
        }

        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<bool> IsSnapshotReferencedAsync(Guid snapshotId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        int baseline = scope.Database.ExecuteScalar<int>(
            $"SELECT COUNT(*) FROM {EnvironmentManagerConstants.BaselinesTableName} WHERE snapshotId = @0",
            snapshotId);
        int history = scope.Database.ExecuteScalar<int>(
            $"SELECT COUNT(*) FROM {EnvironmentManagerConstants.BaselineHistoryTableName} WHERE snapshotId = @0",
            snapshotId);
        int checks = scope.Database.ExecuteScalar<int>(
            $"""
             SELECT COUNT(*) FROM {EnvironmentManagerConstants.DriftChecksTableName}
             WHERE baselineSnapshotId = @0 OR currentSnapshotId = @0
             """,
            snapshotId);
        int findings = scope.Database.ExecuteScalar<int>(
            $"""
             SELECT COUNT(*) FROM {EnvironmentManagerConstants.DriftFindingsTableName}
             WHERE baselineSnapshotId = @0 OR currentSnapshotId = @0
             """,
            snapshotId);
        return Task.FromResult(baseline + history + checks + findings > 0);
    }

    private static IEnumerable<DriftFinding> FilterFindings(
        IEnumerable<DriftFinding> source,
        DriftFindingStatus? status,
        DriftSeverity? severity,
        string? kind,
        string? differenceState,
        string? search)
    {
        IEnumerable<DriftFinding> query = source;
        if (status is not null)
        {
            query = query.Where(f => f.Status == status);
        }

        if (severity is not null)
        {
            query = query.Where(f => f.Severity == severity);
        }

        if (!string.IsNullOrWhiteSpace(kind)
            && Enum.TryParse(kind, true, out SnapshotItemKind parsedKind))
        {
            query = query.Where(f => f.Kind == parsedKind);
        }

        if (!string.IsNullOrWhiteSpace(differenceState)
            && Enum.TryParse(differenceState, true, out DifferenceState parsedState))
        {
            query = query.Where(f => f.DifferenceState == parsedState);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            string needle = search.Trim();
            query = query.Where(f =>
                (f.DisplayName?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                || (f.LogicalIdentity?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                || (f.StableKey?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                || (f.Reason?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        return query;
    }

    private static EnvironmentBaseline FromBaselineDto(BaselineDto dto) =>
        new(
            dto.EnvironmentId,
            dto.SnapshotId,
            dto.Fingerprint,
            Utc(dto.EstablishedUtc),
            dto.EstablishedBy,
            dto.Reason,
            dto.RemoteIdentityAtEstablishment,
            dto.BaselineLineageId);

    private static BaselineDto ToBaselineDto(EnvironmentBaseline baseline) =>
        new()
        {
            EnvironmentId = baseline.EnvironmentId,
            SnapshotId = baseline.SnapshotId,
            Fingerprint = baseline.Fingerprint,
            EstablishedUtc = baseline.EstablishedUtc.UtcDateTime,
            EstablishedBy = baseline.EstablishedBy,
            Reason = baseline.Reason,
            RemoteIdentityAtEstablishment = baseline.RemoteIdentityAtEstablishment,
            BaselineLineageId = baseline.BaselineLineageId,
        };

    private static BaselineHistoryEntry FromHistoryDto(BaselineHistoryDto dto) =>
        new(
            dto.Id,
            dto.EnvironmentId,
            dto.SnapshotId,
            dto.Fingerprint,
            Utc(dto.EstablishedUtc),
            dto.EstablishedBy,
            dto.Reason,
            dto.SupersededUtc is null ? null : Utc(dto.SupersededUtc.Value),
            dto.BaselineLineageId,
            dto.RemoteIdentityAtEstablishment);

    private static BaselineHistoryDto ToHistoryDto(BaselineHistoryEntry entry) =>
        new()
        {
            Id = entry.Id,
            EnvironmentId = entry.EnvironmentId,
            SnapshotId = entry.SnapshotId,
            Fingerprint = entry.Fingerprint,
            EstablishedUtc = entry.EstablishedUtc.UtcDateTime,
            EstablishedBy = entry.EstablishedBy,
            Reason = entry.Reason,
            SupersededUtc = entry.SupersededUtc?.UtcDateTime,
            BaselineLineageId = entry.BaselineLineageId,
            RemoteIdentityAtEstablishment = entry.RemoteIdentityAtEstablishment,
        };

    private static DriftCheck FromCheckDto(DriftCheckDto dto) =>
        new(
            dto.Id,
            dto.EnvironmentId,
            dto.BaselineSnapshotId,
            dto.CurrentSnapshotId,
            dto.ComparisonId,
            (DriftStatus)dto.Status,
            Utc(dto.StartedUtc),
            dto.CompletedUtc is null ? null : Utc(dto.CompletedUtc.Value),
            dto.ActiveFindingCount,
            dto.NewFindingCount,
            dto.ResolvedFindingCount,
            dto.AcknowledgedFindingCount,
            dto.ErrorCode,
            dto.ErrorMessage,
            dto.Actor);

    private static DriftCheckDto ToCheckDto(DriftCheck check) =>
        new()
        {
            Id = check.Id,
            EnvironmentId = check.EnvironmentId,
            BaselineSnapshotId = check.BaselineSnapshotId,
            CurrentSnapshotId = check.CurrentSnapshotId,
            ComparisonId = check.ComparisonId,
            Status = (int)check.Status,
            StartedUtc = check.StartedUtc.UtcDateTime,
            CompletedUtc = check.CompletedUtc?.UtcDateTime,
            ActiveFindingCount = check.ActiveFindingCount,
            NewFindingCount = check.NewFindingCount,
            ResolvedFindingCount = check.ResolvedFindingCount,
            AcknowledgedFindingCount = check.AcknowledgedFindingCount,
            ErrorCode = check.ErrorCode,
            ErrorMessage = check.ErrorMessage,
            Actor = check.Actor,
        };

    private static DriftFinding FromFindingDto(DriftFindingDto dto)
    {
        FieldDifference[] fields = Array.Empty<FieldDifference>();
        if (!string.IsNullOrWhiteSpace(dto.FieldDifferencesJson))
        {
            FieldDto[]? parsed = JsonSerializer.Deserialize<FieldDto[]>(dto.FieldDifferencesJson, JsonOptions);
            fields = (parsed ?? Array.Empty<FieldDto>())
                .Select(f => new FieldDifference(
                    f.Path,
                    Enum.TryParse(f.ChangeType, true, out FieldChangeType change) ? change : FieldChangeType.Changed,
                    f.SourceValue,
                    f.TargetValue))
                .ToArray();
        }

        return new DriftFinding(
            dto.Id,
            dto.EnvironmentId,
            dto.BaselineLineageId,
            dto.Signature,
            (SnapshotItemKind)dto.Kind,
            (DifferenceState)dto.DifferenceState,
            (DriftSeverity)dto.Severity,
            (DriftFindingStatus)dto.Status,
            Utc(dto.FirstDetectedUtc),
            Utc(dto.LastDetectedUtc),
            dto.BaselineSnapshotId,
            dto.CurrentSnapshotId,
            dto.LogicalIdentity,
            dto.StableKey,
            dto.DisplayName,
            dto.ExpectedFingerprint,
            dto.CurrentFingerprint,
            fields,
            dto.Reason,
            dto.ResolvedUtc is null ? null : Utc(dto.ResolvedUtc.Value),
            dto.AcknowledgedBy,
            dto.AcknowledgedUtc is null ? null : Utc(dto.AcknowledgedUtc.Value),
            dto.AcknowledgementNote,
            dto.PreviousFindingId,
            dto.Occurrence);
    }

    private static DriftFindingDto ToFindingDto(DriftFinding finding) =>
        new()
        {
            Id = finding.Id,
            EnvironmentId = finding.EnvironmentId,
            BaselineLineageId = finding.BaselineLineageId,
            Signature = finding.Signature,
            Kind = (int)finding.Kind,
            DifferenceState = (int)finding.DifferenceState,
            Severity = (int)finding.Severity,
            Status = (int)finding.Status,
            FirstDetectedUtc = finding.FirstDetectedUtc.UtcDateTime,
            LastDetectedUtc = finding.LastDetectedUtc.UtcDateTime,
            ResolvedUtc = finding.ResolvedUtc?.UtcDateTime,
            BaselineSnapshotId = finding.BaselineSnapshotId,
            CurrentSnapshotId = finding.CurrentSnapshotId,
            LogicalIdentity = finding.LogicalIdentity,
            StableKey = finding.StableKey,
            DisplayName = finding.DisplayName,
            ExpectedFingerprint = finding.ExpectedFingerprint,
            CurrentFingerprint = finding.CurrentFingerprint,
            FieldDifferencesJson = finding.FieldDifferences.Count == 0
                ? null
                : JsonSerializer.Serialize(
                    finding.FieldDifferences.Select(f => new FieldDto(f.Path, f.ChangeType.ToString(), f.SourceValue, f.TargetValue)),
                    JsonOptions),
            Reason = finding.Reason,
            AcknowledgedBy = finding.AcknowledgedBy,
            AcknowledgedUtc = finding.AcknowledgedUtc?.UtcDateTime,
            AcknowledgementNote = finding.AcknowledgementNote,
            PreviousFindingId = finding.PreviousFindingId,
            Occurrence = finding.Occurrence,
        };

    private static DriftEvent FromEventDto(DriftEventDto dto) =>
        new(dto.Id, dto.EnvironmentId, (DriftEventKind)dto.Kind, Utc(dto.OccurredUtc), dto.FindingId, dto.CheckId, dto.Actor, dto.Detail);

    private static DriftEventDto ToEventDto(DriftEvent evt) =>
        new()
        {
            Id = evt.Id,
            EnvironmentId = evt.EnvironmentId,
            Kind = (int)evt.Kind,
            OccurredUtc = evt.OccurredUtc.UtcDateTime,
            FindingId = evt.FindingId,
            CheckId = evt.CheckId,
            Actor = evt.Actor,
            Detail = evt.Detail,
        };

    private static DateTimeOffset Utc(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private sealed record FieldDto(string Path, string ChangeType, string? SourceValue, string? TargetValue);
}
