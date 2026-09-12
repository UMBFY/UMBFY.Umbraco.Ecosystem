using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class NotificationPublisher : INotificationPublisher
{
    private readonly EcosystemDbContext _db;
    private readonly ILogger<NotificationPublisher> _logger;

    public NotificationPublisher(EcosystemDbContext db, ILogger<NotificationPublisher> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<bool> PublishAsync(NotificationPublishRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.EventType);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.DedupeKey);

        string dedupeKey = request.DedupeKey.Trim();
        if (dedupeKey.Length > 256)
        {
            dedupeKey = dedupeKey[..256];
        }

        bool exists = await _db.NotificationEvents.AsNoTracking()
            .AnyAsync(x => x.DedupeKey == dedupeKey, cancellationToken)
            .ConfigureAwait(false);
        if (exists)
        {
            _logger.LogInformation(
                "Notification dedupe hit EventType={EventType} DedupeKey={DedupeKey} CorrelationId={CorrelationId}",
                request.EventType,
                dedupeKey,
                request.CorrelationId);
            return false;
        }

        DateTimeOffset now = request.OccurredUtc ?? DateTimeOffset.UtcNow;
        var evt = new NotificationEvent
        {
            Id = Guid.NewGuid(),
            EventType = Truncate(request.EventType, 64),
            OrganizationId = request.OrganizationId,
            UserId = request.UserId,
            InstallationId = request.InstallationId,
            PackageId = TruncateNullable(request.PackageId, 128),
            RelatedEntityType = TruncateNullable(request.RelatedEntityType, 64),
            RelatedEntityId = TruncateNullable(request.RelatedEntityId, 64),
            OccurredUtc = now,
            CorrelationId = TruncateNullable(request.CorrelationId, 64),
            PayloadJson = string.IsNullOrWhiteSpace(request.PayloadJson) ? "{}" : request.PayloadJson!,
            PayloadVersion = request.PayloadVersion <= 0 ? 1 : request.PayloadVersion,
            DedupeKey = dedupeKey,
            Status = NotificationLifecycleStatus.Pending,
            CreatedUtc = now,
        };

        _db.NotificationEvents.Add(evt);
        CommercialOutboxHelper.EnqueueDeliverNotification(_db, evt.Id, now);

        try
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            _logger.LogInformation(
                "Notification dedupe race EventType={EventType} DedupeKey={DedupeKey}",
                request.EventType,
                dedupeKey);
            _db.Entry(evt).State = EntityState.Detached;
            return false;
        }

        _logger.LogInformation(
            "Notification published NotificationId={NotificationId} EventType={EventType} Category={Category} CorrelationId={CorrelationId} Outcome=Queued",
            evt.Id,
            evt.EventType,
            NotificationCatalog.CategoryFor(evt.EventType),
            evt.CorrelationId);
        return true;
    }

    private static bool IsUniqueViolation(DbUpdateException ex)
    {
        string message = ex.InnerException?.Message ?? ex.Message;
        return message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase)
            || message.Contains("unique", StringComparison.OrdinalIgnoreCase)
            || message.Contains("IX_NotificationEvents_DedupeKey", StringComparison.OrdinalIgnoreCase);
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];

    private static string? TruncateNullable(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : Truncate(value.Trim(), max);
}
