using System.Collections.Concurrent;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Credentials;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

public sealed class NPocoCredentialAuditStore : ICredentialAuditStore
{
    private readonly IScopeProvider _scopeProvider;

    public NPocoCredentialAuditStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = Ensure.NotNull(scopeProvider, nameof(scopeProvider));
    }

    public Task AppendAsync(CredentialAuditEntry entry, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(entry, nameof(entry));

        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Insert(new CredentialAuditDto
        {
            Id = entry.Id,
            EnvironmentId = entry.EnvironmentId,
            EventKind = (int)entry.EventKind,
            Actor = entry.Actor,
            OccurredUtc = entry.OccurredUtc.UtcDateTime,
            Detail = entry.Detail,
        });
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<CredentialAuditEntry>> ListAsync(
        Guid environmentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        take = Math.Clamp(take, 1, 200);
        skip = Math.Max(0, skip);

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<CredentialAuditDto> rows = scope.Database.SkipTake<CredentialAuditDto>(
            skip,
            take,
            $"""
             SELECT * FROM {EnvironmentManagerConstants.CredentialAuditsTableName}
             WHERE environmentId = @0
             ORDER BY occurredUtc DESC
             """,
            environmentId);
        return Task.FromResult<IReadOnlyList<CredentialAuditEntry>>(
            rows.Select(FromDto).ToArray());
    }

    public Task<DateTimeOffset?> GetLastUsedUtcAsync(Guid environmentId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        CredentialAuditDto? row = scope.Database.FirstOrDefault<CredentialAuditDto>(
            $"""
             SELECT * FROM {EnvironmentManagerConstants.CredentialAuditsTableName}
             WHERE environmentId = @0 AND eventKind = @1
             ORDER BY occurredUtc DESC
             """,
            environmentId,
            (int)CredentialAuditEventKind.Used);
        return Task.FromResult(row is null
            ? (DateTimeOffset?)null
            : new DateTimeOffset(DateTime.SpecifyKind(row.OccurredUtc, DateTimeKind.Utc)));
    }

    public Task<CredentialAuditEntry?> GetLatestAsync(
        Guid environmentId,
        CredentialAuditEventKind? kind = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        CredentialAuditDto? row = kind is null
            ? scope.Database.FirstOrDefault<CredentialAuditDto>(
                $"""
                 SELECT * FROM {EnvironmentManagerConstants.CredentialAuditsTableName}
                 WHERE environmentId = @0
                 ORDER BY occurredUtc DESC
                 """,
                environmentId)
            : scope.Database.FirstOrDefault<CredentialAuditDto>(
                $"""
                 SELECT * FROM {EnvironmentManagerConstants.CredentialAuditsTableName}
                 WHERE environmentId = @0 AND eventKind = @1
                 ORDER BY occurredUtc DESC
                 """,
                environmentId,
                (int)kind.Value);
        return Task.FromResult(row is null ? null : FromDto(row));
    }

    private static CredentialAuditEntry FromDto(CredentialAuditDto dto) =>
        new(
            dto.Id,
            dto.EnvironmentId,
            (CredentialAuditEventKind)dto.EventKind,
            dto.Actor,
            new DateTimeOffset(DateTime.SpecifyKind(dto.OccurredUtc, DateTimeKind.Utc)),
            dto.Detail);
}

/// <summary>In-memory credential audit store for unit tests.</summary>
public sealed class InMemoryCredentialAuditStore : ICredentialAuditStore
{
    private readonly ConcurrentBag<CredentialAuditEntry> _items = [];

    public Task AppendAsync(CredentialAuditEntry entry, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _items.Add(entry);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<CredentialAuditEntry>> ListAsync(
        Guid environmentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        take = Math.Clamp(take, 1, 200);
        skip = Math.Max(0, skip);
        return Task.FromResult<IReadOnlyList<CredentialAuditEntry>>(
            _items.Where(e => e.EnvironmentId == environmentId)
                .OrderByDescending(e => e.OccurredUtc)
                .Skip(skip)
                .Take(take)
                .ToArray());
    }

    public Task<DateTimeOffset?> GetLastUsedUtcAsync(Guid environmentId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        DateTimeOffset? last = _items
            .Where(e => e.EnvironmentId == environmentId && e.EventKind == CredentialAuditEventKind.Used)
            .OrderByDescending(e => e.OccurredUtc)
            .Select(e => (DateTimeOffset?)e.OccurredUtc)
            .FirstOrDefault();
        return Task.FromResult(last);
    }

    public Task<CredentialAuditEntry?> GetLatestAsync(
        Guid environmentId,
        CredentialAuditEventKind? kind = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CredentialAuditEntry? entry = _items
            .Where(e => e.EnvironmentId == environmentId && (kind is null || e.EventKind == kind))
            .OrderByDescending(e => e.OccurredUtc)
            .FirstOrDefault();
        return Task.FromResult(entry);
    }
}
