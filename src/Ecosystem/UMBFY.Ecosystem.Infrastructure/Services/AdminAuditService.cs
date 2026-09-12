using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class AdminAuditService : IAdminAuditService
{
    private readonly EcosystemDbContext _db;

    public AdminAuditService(EcosystemDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task WriteAsync(
        Guid? operatorId,
        string? operatorEmail,
        string action,
        string targetType,
        string? targetId,
        AdminAuditOutcome outcome,
        string? reason = null,
        string? correlationId = null,
        string? detailJson = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetType);

        _db.AdminAuditEvents.Add(new AdminAuditEvent
        {
            Id = Guid.NewGuid(),
            TimestampUtc = DateTimeOffset.UtcNow,
            OperatorId = operatorId,
            OperatorEmail = Truncate(operatorEmail, 320),
            Action = Truncate(action.Trim(), 128)!,
            TargetType = Truncate(targetType.Trim(), 64)!,
            TargetId = Truncate(targetId, 64),
            Outcome = outcome,
            Reason = Truncate(reason, 2000),
            CorrelationId = Truncate(correlationId, 64),
            DetailJson = detailJson,
        });
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<AdminPagedResultDto<AdminAuditEventDto>> QueryAsync(
        string? operatorEmail,
        string? action,
        string? targetType,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        (skip, take) = AdminPaging.Normalize(skip, take);

        IQueryable<AdminAuditEvent> query = _db.AdminAuditEvents.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(operatorEmail))
        {
            string email = operatorEmail.Trim().ToLowerInvariant();
            query = query.Where(x => x.OperatorEmail != null && x.OperatorEmail.ToLower() == email);
        }

        if (!string.IsNullOrWhiteSpace(action))
        {
            string a = action.Trim();
            query = query.Where(x => x.Action == a);
        }

        if (!string.IsNullOrWhiteSpace(targetType))
        {
            string t = targetType.Trim();
            query = query.Where(x => x.TargetType == t);
        }

        // Filter DateTimeOffset client-side where needed for SQLite compatibility.
        List<AdminAuditEvent> all = await query.ToListAsync(cancellationToken).ConfigureAwait(false);
        IEnumerable<AdminAuditEvent> filtered = all;
        if (fromUtc is not null)
        {
            filtered = filtered.Where(x => x.TimestampUtc >= fromUtc.Value);
        }

        if (toUtc is not null)
        {
            filtered = filtered.Where(x => x.TimestampUtc <= toUtc.Value);
        }

        List<AdminAuditEvent> ordered = filtered
            .OrderByDescending(x => x.TimestampUtc)
            .ToList();
        int total = ordered.Count;
        List<AdminAuditEventDto> items = ordered
            .Skip(skip)
            .Take(take)
            .Select(Map)
            .ToList();

        return new AdminPagedResultDto<AdminAuditEventDto>
        {
            Items = items,
            Total = total,
            Skip = skip,
            Take = take,
        };
    }

    internal static AdminAuditEventDto Map(AdminAuditEvent e) => new()
    {
        Id = e.Id,
        TimestampUtc = e.TimestampUtc,
        OperatorId = e.OperatorId,
        OperatorEmail = e.OperatorEmail,
        Action = e.Action,
        TargetType = e.TargetType,
        TargetId = e.TargetId,
        Outcome = e.Outcome.ToString(),
        Reason = e.Reason,
        CorrelationId = e.CorrelationId,
    };

    private static string? Truncate(string? value, int max) =>
        string.IsNullOrEmpty(value) ? value : value.Length <= max ? value : value[..max];
}

internal static class AdminPaging
{
    public static (int Skip, int Take) Normalize(int skip, int take)
    {
        skip = Math.Max(0, skip);
        take = Math.Clamp(take, 1, 100);
        return (skip, take);
    }
}

internal static class AdminInstallationHealth
{
    public static InstallationHealthState Evaluate(
        DateTimeOffset? lastSeenUtc,
        DateTimeOffset now,
        int staleMinutes,
        int offlineMinutes)
    {
        if (lastSeenUtc is null)
        {
            return InstallationHealthState.Unknown;
        }

        int stale = Math.Clamp(staleMinutes, 1, 60 * 24 * 30);
        int offline = Math.Max(stale + 1, Math.Clamp(offlineMinutes, 2, 60 * 24 * 90));
        TimeSpan age = now - lastSeenUtc.Value;
        if (age <= TimeSpan.FromMinutes(stale))
        {
            return InstallationHealthState.Healthy;
        }

        if (age <= TimeSpan.FromMinutes(offline))
        {
            return InstallationHealthState.Stale;
        }

        return InstallationHealthState.Offline;
    }
}
