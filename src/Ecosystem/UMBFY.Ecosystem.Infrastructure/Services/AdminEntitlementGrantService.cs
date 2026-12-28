using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

/// <summary>
/// Grants an organization an entitlement directly, with no payment provider involved.
/// </summary>
/// <remarks>
/// The entitlement is the unit the rest of the platform works in: the customer assigns it to an
/// installation, which issues the licence the Hub reads. A grant therefore creates an entitlement
/// and nothing else — no subscription, no invoice, no provider record. Queries that walk from a
/// subscription to its entitlements filter on <c>SourceType</c> first, so a granted entitlement is
/// correctly invisible to billing, dunning and reconciliation rather than appearing as an
/// unpaid subscription.
/// </remarks>
public sealed class AdminEntitlementGrantService : IAdminEntitlementGrantService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly EcosystemDbContext _db;
    private readonly IAdminAuditService _audit;
    private readonly TimeProvider _time;

    public AdminEntitlementGrantService(EcosystemDbContext db, IAdminAuditService audit, TimeProvider time)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
        _time = time ?? throw new ArgumentNullException(nameof(time));
    }

    public async Task<AdminGrantedEntitlementDto> GrantAsync(
        Guid operatorId,
        string operatorEmail,
        AdminGrantEntitlementRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.OrganizationId == Guid.Empty || request.PlanId == Guid.Empty)
        {
            throw new ArgumentException("organizationId and planId are required.", nameof(request));
        }

        DateTimeOffset now = _time.GetUtcNow();

        if (request.ValidUntilUtc is { } until && until <= now)
        {
            throw new ArgumentException("validUntilUtc must be in the future.", nameof(request));
        }

        Organization organization = await _db.Organizations
            .FirstOrDefaultAsync(x => x.Id == request.OrganizationId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Organization not found.");

        if (organization.Status != OrganizationStatus.Active)
        {
            throw new InvalidOperationException("Organization is not active.");
        }

        ProductPlan plan = await _db.ProductPlans
            .FirstOrDefaultAsync(x => x.Id == request.PlanId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Plan not found.");

        if (plan.Status != ProductPlanStatus.Active)
        {
            throw new InvalidOperationException("Plan must be Active before it can be granted.");
        }

        if (plan.BillingType == BillingType.Free)
        {
            throw new InvalidOperationException(
                "A free plan is given to connected websites automatically, so it is not granted by hand.");
        }

        Product product = await _db.Products
            .FirstOrDefaultAsync(x => x.Id == plan.ProductId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Product not found.");

        if (product.Status != ProductCatalogStatus.Active)
        {
            throw new InvalidOperationException("Product must be Active before one of its plans can be granted.");
        }

        // An organization holding two live entitlements for the same plan would silently double its
        // installation allowance, so refuse rather than stack them. Extending an existing grant is a
        // separate, explicit action.
        bool alreadyEntitled = await _db.Entitlements
            .AnyAsync(
                x => x.OrganizationId == organization.Id
                    && x.PlanId == plan.Id
                    && (x.Status == EntitlementStatus.Active || x.Status == EntitlementStatus.Grace),
                cancellationToken)
            .ConfigureAwait(false);
        if (alreadyEntitled)
        {
            throw new InvalidOperationException(
                "This organization already holds a live entitlement for this plan.");
        }

        Guid entitlementId = Guid.NewGuid();
        var entitlement = new Entitlement
        {
            Id = entitlementId,
            OrganizationId = organization.Id,
            ProductId = product.Id,
            PlanId = plan.Id,
            SourceType = EntitlementSourceType.ManualGrant,
            // No subscription stands behind a grant, so the entitlement is its own source and the
            // id points at itself rather than at a row that does not exist. It must not be
            // Guid.Empty: (OrganizationId, SourceType, SourceId) is unique, so every grant sharing
            // one id would let an organization hold exactly one grant for all time, and the second
            // would fail on a database constraint rather than anything the operator could act on.
            SourceId = entitlementId,
            Status = EntitlementStatus.Active,
            ValidFromUtc = now,
            ValidUntilUtc = request.ValidUntilUtc,
            InstallationLimit = plan.InstallationLimit,
            CreatedUtc = now,
            UpdatedUtc = now,
        };

        _db.Entitlements.Add(entitlement);
        CommercialOutboxHelper.EnqueueEntitlementActivated(_db, entitlement.Id, now);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "entitlement.grant",
                "Entitlement",
                entitlement.Id.ToString("D"),
                AdminAuditOutcome.Succeeded,
                reason: request.Reason,
                detailJson: JsonSerializer.Serialize(
                    new
                    {
                        organizationId = organization.Id,
                        organizationName = organization.Name,
                        productId = product.Id,
                        planId = plan.Id,
                        planName = plan.Name,
                        validUntilUtc = request.ValidUntilUtc,
                        installationLimit = plan.InstallationLimit,
                    },
                    Json),
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        return new AdminGrantedEntitlementDto
        {
            EntitlementId = entitlement.Id,
            OrganizationId = organization.Id,
            ProductId = product.Id,
            PlanId = plan.Id,
            ProductName = product.Name,
            PlanName = plan.Name,
            Status = entitlement.Status.ToString(),
            ValidFromUtc = now,
            ValidUntilUtc = entitlement.ValidUntilUtc,
            InstallationLimit = entitlement.InstallationLimit,
        };
    }
}
