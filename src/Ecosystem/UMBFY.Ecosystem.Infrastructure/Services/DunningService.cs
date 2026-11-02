using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class DunningService : IDunningService
{
    private readonly EcosystemDbContext _db;
    private readonly EcosystemCommerceOptions _options;

    public DunningService(EcosystemDbContext db, IOptions<EcosystemCommerceOptions> options)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
    }

    public async Task OpenOrUpdateForFailureAsync(
        Guid organizationId,
        Guid subscriptionId,
        Guid? invoiceId,
        string? failureCategory,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        DunningCase? dunning = (await _db.DunningCases
                .Where(x => x.SubscriptionId == subscriptionId
                    && x.Status != DunningCaseStatus.Recovered
                    && x.Status != DunningCaseStatus.Closed
                    && x.Status != DunningCaseStatus.Exhausted)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .OrderByDescending(x => x.CreatedUtc)
            .FirstOrDefault();

        int graceDays = Math.Max(1, _options.PastDueGraceDays);

        if (dunning is null)
        {
            dunning = new DunningCase
            {
                Id = Guid.NewGuid(),
                OrganizationId = organizationId,
                SubscriptionId = subscriptionId,
                InvoiceId = invoiceId,
                Status = DunningCaseStatus.Grace,
                FailureStartedUtc = now,
                AttemptCount = 1,
                LastAttemptUtc = now,
                NextAttemptUtc = now.AddDays(1),
                GraceEndsUtc = now.AddDays(graceDays),
                FailureCategory = Truncate(failureCategory, 64),
                CreatedUtc = now,
                UpdatedUtc = now,
            };
            _db.DunningCases.Add(dunning);
            await EnqueueHookAsync(
                    organizationId,
                    subscriptionId,
                    dunning.Id,
                    BillingNotificationKind.PaymentFailed,
                    $"payment-failed:{subscriptionId:N}:{now:yyyyMMdd}",
                    now,
                    cancellationToken)
                .ConfigureAwait(false);
            await EnqueueHookAsync(
                    organizationId,
                    subscriptionId,
                    dunning.Id,
                    BillingNotificationKind.GraceStarted,
                    $"grace-started:{subscriptionId:N}:{dunning.Id:N}",
                    now,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            dunning.AttemptCount += 1;
            dunning.LastAttemptUtc = now;
            dunning.NextAttemptUtc = now.AddDays(1);
            dunning.InvoiceId ??= invoiceId;
            dunning.FailureCategory = Truncate(failureCategory, 64) ?? dunning.FailureCategory;
            dunning.Status = dunning.AttemptCount >= 2 ? DunningCaseStatus.Retrying : DunningCaseStatus.Grace;
            if (dunning.GraceEndsUtc is null)
            {
                dunning.GraceEndsUtc = now.AddDays(graceDays);
            }
            dunning.UpdatedUtc = now;
        }

        await ApplyGraceEntitlementsAsync(subscriptionId, dunning.GraceEndsUtc ?? now.AddDays(graceDays), now, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task RecoverAsync(
        Guid subscriptionId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        List<DunningCase> openCases = await _db.DunningCases
            .Where(x => x.SubscriptionId == subscriptionId
                && x.Status != DunningCaseStatus.Recovered
                && x.Status != DunningCaseStatus.Closed)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (DunningCase dunning in openCases)
        {
            dunning.Status = DunningCaseStatus.Recovered;
            dunning.ResolvedUtc = now;
            dunning.UpdatedUtc = now;
            await EnqueueHookAsync(
                    dunning.OrganizationId,
                    subscriptionId,
                    dunning.Id,
                    BillingNotificationKind.PaymentRecovered,
                    $"payment-recovered:{subscriptionId:N}:{dunning.Id:N}",
                    now,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        OrgSubscription? subscription = await _db.OrgSubscriptions
            .FirstOrDefaultAsync(x => x.Id == subscriptionId, cancellationToken)
            .ConfigureAwait(false);
        if (subscription is not null
            && subscription.Status is SubscriptionStatus.PastDue or SubscriptionStatus.Suspended)
        {
            subscription.Status = SubscriptionStatus.Active;
            subscription.UpdatedUtc = now;
        }

        Entitlement? entitlement = await _db.Entitlements
            .FirstOrDefaultAsync(
                x => x.SourceType == EntitlementSourceType.Subscription && x.SourceId == subscriptionId,
                cancellationToken)
            .ConfigureAwait(false);
        if (entitlement is not null
            && entitlement.Status is EntitlementStatus.Grace or EntitlementStatus.Suspended)
        {
            entitlement.Status = EntitlementStatus.Active;
            entitlement.UpdatedUtc = now;
            List<License> licenses = await _db.Licenses
                .Where(x => x.EntitlementId == entitlement.Id
                    && (x.Status == LicenseStatus.Grace || x.Status == LicenseStatus.Suspended))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            foreach (License license in licenses)
            {
                license.Status = LicenseStatus.Active;
                license.GraceUntilUtc = null;
                license.UpdatedUtc = now;
            }
        }
    }

    public async Task ExhaustGraceAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        List<DunningCase> expired = (await _db.DunningCases
                .Where(x => x.Status == DunningCaseStatus.Grace
                    || x.Status == DunningCaseStatus.Retrying
                    || x.Status == DunningCaseStatus.Open)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .Where(x => x.GraceEndsUtc is DateTimeOffset ends && ends < now)
            .ToList();

        foreach (DunningCase dunning in expired)
        {
            dunning.Status = DunningCaseStatus.Exhausted;
            dunning.ResolvedUtc = now;
            dunning.UpdatedUtc = now;

            Entitlement? entitlement = await _db.Entitlements
                .FirstOrDefaultAsync(
                    x => x.SourceType == EntitlementSourceType.Subscription
                        && x.SourceId == dunning.SubscriptionId,
                    cancellationToken)
                .ConfigureAwait(false);
            if (entitlement is not null)
            {
                entitlement.Status = EntitlementStatus.Suspended;
                entitlement.UpdatedUtc = now;
                List<License> licenses = await _db.Licenses
                    .Where(x => x.EntitlementId == entitlement.Id)
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);
                foreach (License license in licenses)
                {
                    license.Status = LicenseStatus.Suspended;
                    license.UpdatedUtc = now;
                }
            }

            OrgSubscription? subscription = await _db.OrgSubscriptions
                .FirstOrDefaultAsync(x => x.Id == dunning.SubscriptionId, cancellationToken)
                .ConfigureAwait(false);
            if (subscription is not null && subscription.Status != SubscriptionStatus.Canceled)
            {
                subscription.Status = SubscriptionStatus.Suspended;
                subscription.UpdatedUtc = now;
            }

            await EnqueueHookAsync(
                    dunning.OrganizationId,
                    dunning.SubscriptionId,
                    dunning.Id,
                    BillingNotificationKind.EntitlementSuspendedForNonPayment,
                    $"entitlement-suspended:{dunning.SubscriptionId:N}:{dunning.Id:N}",
                    now,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        // Grace ending soon hooks
        DateTimeOffset soon = now.AddDays(Math.Max(1, _options.DunningGraceEndingSoonDays));
        List<DunningCase> endingSoon = (await _db.DunningCases
                .Where(x => x.Status == DunningCaseStatus.Grace
                    || x.Status == DunningCaseStatus.Retrying
                    || x.Status == DunningCaseStatus.Open)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .Where(x => x.GraceEndsUtc is DateTimeOffset ends && ends > now && ends <= soon)
            .ToList();
        foreach (DunningCase dunning in endingSoon)
        {
            await EnqueueHookAsync(
                    dunning.OrganizationId,
                    dunning.SubscriptionId,
                    dunning.Id,
                    BillingNotificationKind.GraceEndingSoon,
                    $"grace-ending:{dunning.SubscriptionId:N}:{dunning.GraceEndsUtc:yyyyMMdd}",
                    now,
                    cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private async Task ApplyGraceEntitlementsAsync(
        Guid subscriptionId,
        DateTimeOffset graceUntil,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        Entitlement? entitlement = await _db.Entitlements
            .FirstOrDefaultAsync(
                x => x.SourceType == EntitlementSourceType.Subscription && x.SourceId == subscriptionId,
                cancellationToken)
            .ConfigureAwait(false);
        if (entitlement is null)
        {
            return;
        }

        entitlement.Status = EntitlementStatus.Grace;
        entitlement.UpdatedUtc = now;
        List<License> licenses = await _db.Licenses
            .Where(x => x.EntitlementId == entitlement.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (License license in licenses)
        {
            license.Status = LicenseStatus.Grace;
            license.GraceUntilUtc = graceUntil;
            license.UpdatedUtc = now;
        }
    }

    private async Task EnqueueHookAsync(
        Guid organizationId,
        Guid? subscriptionId,
        Guid? dunningCaseId,
        BillingNotificationKind kind,
        string payloadKey,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        bool exists = await _db.BillingNotificationHooks.AsNoTracking()
            .AnyAsync(x => x.PayloadKey == payloadKey, cancellationToken)
            .ConfigureAwait(false);
        if (exists)
        {
            return;
        }

        _db.BillingNotificationHooks.Add(new BillingNotificationHook
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            SubscriptionId = subscriptionId,
            DunningCaseId = dunningCaseId,
            Kind = kind,
            PayloadKey = payloadKey,
            CreatedUtc = now,
        });
    }

    private static string? Truncate(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Length <= max ? value : value[..max];
}
