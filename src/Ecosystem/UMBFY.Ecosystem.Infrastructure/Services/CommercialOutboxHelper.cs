using System.Text.Json;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

internal static class CommercialOutboxTypes
{
    public const string EntitlementActivated = "EntitlementActivated";
    public const string AssignmentCreated = "AssignmentCreated";
}

internal static class CommercialOutboxHelper
{
    public static void EnqueueEntitlementActivated(EcosystemDbContext db, Guid entitlementId, DateTimeOffset now)
    {
        db.CommercialOutboxMessages.Add(new CommercialOutboxMessage
        {
            Id = Guid.NewGuid(),
            Type = CommercialOutboxTypes.EntitlementActivated,
            AggregateId = entitlementId,
            PayloadJson = JsonSerializer.Serialize(new { entitlementId }),
            Status = CommercialOutboxStatus.Pending,
            CreatedUtc = now,
            AvailableUtc = now,
        });
    }

    public static void EnqueueAssignmentCreated(
        EcosystemDbContext db,
        Guid entitlementAssignmentId,
        DateTimeOffset now)
    {
        db.CommercialOutboxMessages.Add(new CommercialOutboxMessage
        {
            Id = Guid.NewGuid(),
            Type = CommercialOutboxTypes.AssignmentCreated,
            AggregateId = entitlementAssignmentId,
            PayloadJson = JsonSerializer.Serialize(new { entitlementAssignmentId }),
            Status = CommercialOutboxStatus.Pending,
            CreatedUtc = now,
            AvailableUtc = now,
        });
    }
}
