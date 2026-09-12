using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class AdminNotificationQueryService : IAdminNotificationQueryService
{
    private readonly EcosystemDbContext _db;
    private readonly IAdminAuditService _audit;
    private readonly ILogger<AdminNotificationQueryService> _logger;

    public AdminNotificationQueryService(
        EcosystemDbContext db,
        IAdminAuditService audit,
        ILogger<AdminNotificationQueryService> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<(IReadOnlyList<AdminNotificationListItemDto> Items, int Total)> ListAsync(
        string? status,
        string? eventType,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        skip = Math.Max(0, skip);
        take = Math.Clamp(take <= 0 ? 50 : take, 1, 200);

        IQueryable<NotificationEvent> query = _db.NotificationEvents.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status)
            && Enum.TryParse(status, ignoreCase: true, out NotificationLifecycleStatus parsedStatus))
        {
            query = query.Where(x => x.Status == parsedStatus);
        }

        if (!string.IsNullOrWhiteSpace(eventType))
        {
            string et = eventType.Trim();
            query = query.Where(x => x.EventType == et);
        }

        int total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        List<NotificationEvent> events = (await query
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .OrderByDescending(x => x.CreatedUtc)
            .Skip(skip)
            .Take(take)
            .ToList();

        List<Guid> ids = events.Select(x => x.Id).ToList();
        List<NotificationDelivery> allDeliveries = await _db.NotificationDeliveries.AsNoTracking()
            .Where(x => ids.Contains(x.NotificationEventId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        Dictionary<Guid, NotificationDelivery> deliveries = allDeliveries
            .GroupBy(x => x.NotificationEventId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.CreatedUtc).First());

        List<AdminNotificationListItemDto> items = events.Select(evt =>
        {
            deliveries.TryGetValue(evt.Id, out NotificationDelivery? delivery);
            return new AdminNotificationListItemDto
            {
                EventId = evt.Id,
                DeliveryId = delivery?.Id,
                EventType = evt.EventType,
                Status = evt.Status.ToString(),
                DeliveryStatus = delivery?.Status.ToString(),
                TemplateKey = delivery?.TemplateKey,
                Recipient = delivery?.Recipient,
                OrganizationId = evt.OrganizationId,
                UserId = evt.UserId,
                DedupeKey = evt.DedupeKey,
                AttemptCount = evt.AttemptCount,
                LastError = evt.LastError,
                CreatedUtc = evt.CreatedUtc,
                DeliveredUtc = evt.DeliveredUtc,
            };
        }).ToList();

        return (items, total);
    }

    public async Task<NotificationEventDto?> GetAsync(Guid eventId, CancellationToken cancellationToken = default)
    {
        NotificationEvent? evt = await _db.NotificationEvents.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == eventId, cancellationToken)
            .ConfigureAwait(false);
        if (evt is null)
        {
            return null;
        }

        List<NotificationDelivery> deliveries = (await _db.NotificationDeliveries.AsNoTracking()
                .Where(x => x.NotificationEventId == eventId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .OrderByDescending(x => x.CreatedUtc)
            .ToList();

        return new NotificationEventDto
        {
            Id = evt.Id,
            EventType = evt.EventType,
            OrganizationId = evt.OrganizationId,
            UserId = evt.UserId,
            DedupeKey = evt.DedupeKey,
            Status = evt.Status.ToString(),
            AttemptCount = evt.AttemptCount,
            LastErrorCategory = evt.LastErrorCategory?.ToString(),
            LastError = evt.LastError,
            OccurredUtc = evt.OccurredUtc,
            CreatedUtc = evt.CreatedUtc,
            DeliveredUtc = evt.DeliveredUtc,
            CorrelationId = evt.CorrelationId,
            Deliveries = deliveries.Select(d => new NotificationDeliveryDto
            {
                Id = d.Id,
                NotificationEventId = d.NotificationEventId,
                Channel = d.Channel.ToString(),
                Recipient = d.Recipient,
                TemplateKey = d.TemplateKey,
                Status = d.Status.ToString(),
                AttemptCount = d.AttemptCount,
                FailureCategory = d.FailureCategory?.ToString(),
                FailureDetail = d.FailureDetail,
                CorrelationId = d.CorrelationId,
                CreatedUtc = d.CreatedUtc,
                SentUtc = d.SentUtc,
            }).ToList(),
        };
    }

    public async Task<bool> RetryAsync(
        Guid eventId,
        Guid operatorId,
        string operatorEmail,
        CancellationToken cancellationToken = default)
    {
        NotificationEvent? evt = await _db.NotificationEvents
            .FirstOrDefaultAsync(x => x.Id == eventId, cancellationToken)
            .ConfigureAwait(false);
        if (evt is null)
        {
            return false;
        }

        if (evt.Status is not (NotificationLifecycleStatus.Failed or NotificationLifecycleStatus.DeadLetter))
        {
            return false;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        evt.Status = NotificationLifecycleStatus.Pending;
        evt.LastError = null;
        evt.LastErrorCategory = null;
        CommercialOutboxHelper.EnqueueDeliverNotification(_db, evt.Id, now);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "Admin.Notification.Retry",
                "NotificationEvent",
                eventId.ToString("D"),
                AdminAuditOutcome.Succeeded,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        _logger.LogInformation(
            "Notification retry enqueued NotificationId={NotificationId} Operator={OperatorEmail} Outcome=RetryQueued",
            eventId,
            operatorEmail);
        return true;
    }
}
