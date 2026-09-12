using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

/// <summary>
/// Routes legacy billing notification hooks through <see cref="INotificationPublisher"/>
/// so delivery uses the lifecycle notification pipeline (no direct email here).
/// </summary>
public sealed class BillingNotificationDeliveryService : IBillingNotificationDeliveryService
{
    private readonly EcosystemDbContext _db;
    private readonly INotificationPublisher _publisher;
    private readonly ILogger<BillingNotificationDeliveryService> _logger;

    public BillingNotificationDeliveryService(
        EcosystemDbContext db,
        INotificationPublisher publisher,
        ILogger<BillingNotificationDeliveryService> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _publisher = publisher ?? throw new ArgumentNullException(nameof(publisher));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<int> DeliverPendingAsync(CancellationToken cancellationToken = default)
    {
        List<BillingNotificationHook> pending = (await _db.BillingNotificationHooks
                .Where(x => x.DeliveredUtc == null)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .OrderBy(x => x.CreatedUtc)
            .Take(50)
            .ToList();

        int delivered = 0;
        DateTimeOffset now = DateTimeOffset.UtcNow;

        foreach (BillingNotificationHook hook in pending)
        {
            try
            {
                string eventType = MapEventType(hook.Kind);
                string dedupe = string.IsNullOrWhiteSpace(hook.PayloadKey)
                    ? $"{eventType}:{hook.Id:N}"
                    : hook.PayloadKey;

                await _publisher.PublishAsync(
                        new NotificationPublishRequest(
                            eventType,
                            dedupe,
                            OrganizationId: hook.OrganizationId,
                            RelatedEntityType: "BillingNotificationHook",
                            RelatedEntityId: hook.Id.ToString("D"),
                            PayloadJson: System.Text.Json.JsonSerializer.Serialize(new
                            {
                                SubscriptionId = hook.SubscriptionId,
                                DunningCaseId = hook.DunningCaseId,
                                Kind = hook.Kind.ToString(),
                            })),
                        cancellationToken)
                    .ConfigureAwait(false);

                hook.DeliveredUtc = now;
                delivered++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed publishing billing notification hook {HookId}.", hook.Id);
            }
        }

        if (delivered > 0)
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return delivered;
    }

    private static string MapEventType(BillingNotificationKind kind) =>
        kind switch
        {
            BillingNotificationKind.PaymentFailed => NotificationEventTypes.PaymentFailed,
            BillingNotificationKind.GraceStarted => NotificationEventTypes.GraceStarted,
            BillingNotificationKind.GraceEndingSoon => NotificationEventTypes.GraceEndingSoon,
            BillingNotificationKind.PaymentRecovered => NotificationEventTypes.PaymentRecovered,
            BillingNotificationKind.EntitlementSuspendedForNonPayment => NotificationEventTypes.EntitlementSuspended,
            _ => NotificationEventTypes.PaymentFailed,
        };
}
