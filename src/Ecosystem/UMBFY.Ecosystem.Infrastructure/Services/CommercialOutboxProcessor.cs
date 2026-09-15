using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class CommercialOutboxProcessor : ICommercialOutboxProcessor
{
    private readonly EcosystemDbContext _db;
    private readonly ILicenseIssuanceService _licenseIssuance;
    private readonly INotificationDeliveryService _notificationDelivery;

    public CommercialOutboxProcessor(
        EcosystemDbContext db,
        ILicenseIssuanceService licenseIssuance,
        INotificationDeliveryService notificationDelivery)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _licenseIssuance = licenseIssuance ?? throw new ArgumentNullException(nameof(licenseIssuance));
        _notificationDelivery = notificationDelivery ?? throw new ArgumentNullException(nameof(notificationDelivery));
    }

    public async Task ProcessPendingAsync(CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        List<CommercialOutboxMessage> messages;

        if (_db.Database.IsSqlServer())
        {
            // SQL Server translates DateTimeOffset comparisons server-side.
            messages = await _db.CommercialOutboxMessages
                .Where(x => x.Status == CommercialOutboxStatus.Pending && x.AvailableUtc <= now)
                .OrderBy(x => x.CreatedUtc)
                .Take(20)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            // SQLite: DateTimeOffset comparisons are not reliably translated — filter in memory.
            // Documented provider-specific path (see docs/ecosystem/PRODUCTION-OPERATIONS.md).
            messages = await _db.CommercialOutboxMessages
                .Where(x => x.Status == CommercialOutboxStatus.Pending)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            messages = messages
                .Where(x => x.AvailableUtc <= now)
                .OrderBy(x => x.CreatedUtc)
                .Take(20)
                .ToList();
        }

        foreach (CommercialOutboxMessage message in messages)
        {
            message.Status = CommercialOutboxStatus.Processing;
            message.Attempts++;
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                switch (message.Type)
                {
                    case CommercialOutboxTypes.EntitlementActivated:
                        await ProcessEntitlementActivatedAsync(message, cancellationToken).ConfigureAwait(false);
                        break;
                    case CommercialOutboxTypes.AssignmentCreated:
                        await ProcessAssignmentCreatedAsync(message, cancellationToken).ConfigureAwait(false);
                        break;
                    case CommercialOutboxTypes.DeliverNotification:
                        await _notificationDelivery
                            .ProcessOutboxPayloadAsync(message.PayloadJson, cancellationToken)
                            .ConfigureAwait(false);
                        break;
                }

                message.Status = CommercialOutboxStatus.Completed;
                message.ProcessedUtc = DateTimeOffset.UtcNow;
                message.LastError = null;
            }
            catch (Exception ex)
            {
                message.Status = CommercialOutboxStatus.Pending;
                message.LastError = ex.Message;
                message.AvailableUtc = DateTimeOffset.UtcNow.AddMinutes(Math.Min(message.Attempts * 2, 30));
            }

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task ProcessEntitlementActivatedAsync(
        CommercialOutboxMessage message,
        CancellationToken cancellationToken)
    {
        Guid entitlementId = message.AggregateId;
        List<EntitlementAssignment> assignments = await _db.EntitlementAssignments
            .Where(x => x.EntitlementId == entitlementId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (EntitlementAssignment assignment in assignments)
        {
            await _licenseIssuance.EnsureLicenseForAssignmentAsync(assignment.Id, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private async Task ProcessAssignmentCreatedAsync(
        CommercialOutboxMessage message,
        CancellationToken cancellationToken)
    {
        Guid assignmentId = message.AggregateId;
        if (assignmentId == Guid.Empty)
        {
            using JsonDocument doc = JsonDocument.Parse(message.PayloadJson);
            if (doc.RootElement.TryGetProperty("entitlementAssignmentId", out JsonElement idElement)
                && Guid.TryParse(idElement.GetString(), out Guid parsed))
            {
                assignmentId = parsed;
            }
        }

        if (assignmentId != Guid.Empty)
        {
            await _licenseIssuance.EnsureLicenseForAssignmentAsync(assignmentId, cancellationToken)
                .ConfigureAwait(false);
        }
    }
}
