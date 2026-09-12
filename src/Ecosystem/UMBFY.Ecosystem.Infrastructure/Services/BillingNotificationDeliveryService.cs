using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class BillingNotificationDeliveryService : IBillingNotificationDeliveryService
{
    private readonly EcosystemDbContext _db;
    private readonly IEmailSender _email;
    private readonly ILogger<BillingNotificationDeliveryService> _logger;

    public BillingNotificationDeliveryService(
        EcosystemDbContext db,
        IEmailSender email,
        ILogger<BillingNotificationDeliveryService> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _email = email ?? throw new ArgumentNullException(nameof(email));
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
            string? to = await ResolveRecipientAsync(hook.OrganizationId, cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(to))
            {
                _logger.LogWarning(
                    "Billing notification {HookId} skipped: no recipient for org {OrganizationId}.",
                    hook.Id,
                    hook.OrganizationId);
                continue;
            }

            (string subject, string body) = BuildMessage(hook);
            try
            {
                if (_email.IsConfigured)
                {
                    await _email.SendAsync(
                            new EmailMessage
                            {
                                To = to,
                                Subject = subject,
                                PlainTextBody = body,
                            },
                            cancellationToken)
                        .ConfigureAwait(false);
                }
                else
                {
                    _logger.LogInformation(
                        "Billing notification {Kind} for org {OrganizationId} recorded without email transport.",
                        hook.Kind,
                        hook.OrganizationId);
                }

                hook.DeliveredUtc = now;
                delivered++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed delivering billing notification {HookId}.", hook.Id);
            }
        }

        if (delivered > 0)
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return delivered;
    }

    private async Task<string?> ResolveRecipientAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        BillingAccount? account = await _db.BillingAccounts.AsNoTracking()
            .FirstOrDefaultAsync(x => x.OrganizationId == organizationId, cancellationToken)
            .ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(account?.BillingEmail))
        {
            return account!.BillingEmail.Trim();
        }

        string? owner = await (
                from m in _db.OrganizationMemberships.AsNoTracking()
                join u in _db.PortalUsers.AsNoTracking() on m.UserId equals u.Id
                where m.OrganizationId == organizationId && m.Role == OrganizationMembershipRole.Owner
                orderby m.CreatedUtc
                select u.Email)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return string.IsNullOrWhiteSpace(owner) ? null : owner.Trim();
    }

    private static (string Subject, string Body) BuildMessage(BillingNotificationHook hook)
    {
        string kind = hook.Kind switch
        {
            BillingNotificationKind.PaymentFailed => "Payment failed",
            BillingNotificationKind.GraceStarted => "Billing grace period started",
            BillingNotificationKind.GraceEndingSoon => "Billing grace period ending soon",
            BillingNotificationKind.PaymentRecovered => "Payment recovered",
            BillingNotificationKind.EntitlementSuspendedForNonPayment => "Access suspended for non-payment",
            _ => "Billing notice",
        };

        return (
            $"UMBFY billing: {kind}",
            $"Organization {hook.OrganizationId:D}\nEvent: {kind}\nReference: {hook.PayloadKey}\nSubscription: {hook.SubscriptionId}\n");
    }
}
