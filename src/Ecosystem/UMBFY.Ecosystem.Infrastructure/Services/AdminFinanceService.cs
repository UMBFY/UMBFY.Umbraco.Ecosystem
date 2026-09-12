using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class AdminFinanceService : IAdminFinanceService
{
    private readonly EcosystemDbContext _db;
    private readonly IRefundService _refunds;
    private readonly IBillingReconciliationService _reconciliation;
    private readonly IAdminAuditService _audit;
    private readonly IDunningService _dunning;
    private readonly EcosystemCommerceOptions _options;
    private readonly IHostEnvironment _environment;

    public AdminFinanceService(
        EcosystemDbContext db,
        IRefundService refunds,
        IBillingReconciliationService reconciliation,
        IAdminAuditService audit,
        IDunningService dunning,
        IOptions<EcosystemCommerceOptions> options,
        IHostEnvironment environment)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _refunds = refunds ?? throw new ArgumentNullException(nameof(refunds));
        _reconciliation = reconciliation ?? throw new ArgumentNullException(nameof(reconciliation));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
        _dunning = dunning ?? throw new ArgumentNullException(nameof(dunning));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
    }

    public async Task<AdminFinanceOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        int pastDue = await _db.Invoices.AsNoTracking()
            .CountAsync(x => x.Status == InvoiceStatus.PastDue, cancellationToken)
            .ConfigureAwait(false);
        int openDunning = await _db.DunningCases.AsNoTracking()
            .CountAsync(
                x => x.Status == DunningCaseStatus.Open
                    || x.Status == DunningCaseStatus.Retrying
                    || x.Status == DunningCaseStatus.Grace,
                cancellationToken)
            .ConfigureAwait(false);
        int failedRefunds = await _db.Refunds.AsNoTracking()
            .CountAsync(x => x.Status == RefundStatus.Failed, cancellationToken)
            .ConfigureAwait(false);

        
        int pendingRefunds = await _db.Refunds.AsNoTracking()
            .CountAsync(x => x.Status == RefundStatus.Pending, cancellationToken)
            .ConfigureAwait(false);
        List<DunningCase> openDunningCases = await _db.DunningCases.AsNoTracking()
            .Where(x => x.Status == DunningCaseStatus.Open
                || x.Status == DunningCaseStatus.Retrying
                || x.Status == DunningCaseStatus.Grace
                || x.Status == DunningCaseStatus.Exhausted)
            .Take(200)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        int entitlementDrift = 0;
        foreach (DunningCase dunning in openDunningCases)
        {
            Entitlement? entitlement = await _db.Entitlements.AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.SourceType == EntitlementSourceType.Subscription
                        && x.SourceId == dunning.SubscriptionId,
                    cancellationToken)
                .ConfigureAwait(false);
            if (dunning.Status is DunningCaseStatus.Open or DunningCaseStatus.Retrying or DunningCaseStatus.Grace
                && entitlement is { Status: EntitlementStatus.Active })
            {
                entitlementDrift++;
            }
            else if (dunning.Status == DunningCaseStatus.Exhausted
                && entitlement is { Status: EntitlementStatus.Active or EntitlementStatus.Grace })
            {
                entitlementDrift++;
            }
        }

        int unreconciledDrift = pendingRefunds + entitlementDrift;

return new AdminFinanceOverviewDto
        {
            PastDueInvoiceCount = pastDue,
            OpenDunningCount = openDunning,
            FailedRefundCount = failedRefunds,
            UnreconciledDriftCount = unreconciledDrift,
        };
    }

    public async Task<IReadOnlyList<AdminInvoiceSummaryDto>> ListInvoicesAsync(
        string? status,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        take = Math.Clamp(take <= 0 ? 50 : take, 1, 200);
        skip = Math.Max(0, skip);

        IQueryable<Invoice> query = _db.Invoices.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status)
            && Enum.TryParse(status, ignoreCase: true, out InvoiceStatus parsed))
        {
            query = query.Where(x => x.Status == parsed);
        }

        List<Invoice> invoices = (await query
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .OrderByDescending(x => x.IssuedUtc ?? x.CreatedUtc)
            .Skip(skip)
            .Take(take)
            .ToList();

        Dictionary<Guid, string> orgNames = await LoadOrgNamesAsync(
                invoices.Select(x => x.OrganizationId).Distinct(),
                cancellationToken)
            .ConfigureAwait(false);

        return invoices.Select(x => MapInvoice(x, orgNames)).ToList();
    }

    public async Task<AdminInvoiceDetailDto?> GetInvoiceAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default)
    {
        Invoice? invoice = await _db.Invoices.AsNoTracking()
            .Include(x => x.Lines)
            .FirstOrDefaultAsync(x => x.Id == invoiceId, cancellationToken)
            .ConfigureAwait(false);
        if (invoice is null)
        {
            return null;
        }

        Dictionary<Guid, string> orgNames = await LoadOrgNamesAsync([invoice.OrganizationId], cancellationToken)
            .ConfigureAwait(false);

        List<PaymentRecord> payments = (await _db.PaymentRecords.AsNoTracking()
                .Where(x => x.InvoiceId == invoiceId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .OrderByDescending(x => x.CreatedUtc)
            .ToList();

        List<Refund> refunds = (await _db.Refunds.AsNoTracking()
                .Where(x => x.InvoiceId == invoiceId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .OrderByDescending(x => x.RequestedUtc)
            .ToList();

        string? entitlementStatus = null;
        if (invoice.SubscriptionId is Guid subscriptionId)
        {
            Entitlement? entitlement = await _db.Entitlements.AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.SourceType == EntitlementSourceType.Subscription && x.SourceId == subscriptionId,
                    cancellationToken)
                .ConfigureAwait(false);
            entitlementStatus = entitlement?.Status.ToString();
        }

        
        List<CreditNote> creditNotes = (await _db.CreditNotes.AsNoTracking()
                .Where(x => x.InvoiceId == invoiceId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .OrderByDescending(x => x.CreatedUtc)
            .ToList();

return new AdminInvoiceDetailDto
        {
            Invoice = MapInvoice(invoice, orgNames),
            Lines = invoice.Lines.Select(line => new PortalInvoiceLineDto
            {
                Description = line.Description,
                Quantity = line.Quantity,
                UnitAmountMinor = line.UnitAmountMinor,
                TaxMinor = line.TaxMinor,
                TotalMinor = line.TotalMinor,
                PeriodStartUtc = line.PeriodStartUtc,
                PeriodEndUtc = line.PeriodEndUtc,
            }).ToList(),
            Payments = payments.Select(MapPayment).ToList(),
            CreditNotes = creditNotes.Select(MapCreditNote).ToList(),
            Refunds = refunds.Select(MapRefund).ToList(),
            ProviderInvoiceReference = invoice.ProviderInvoiceReference,
            HostedInvoiceUrl = BillingUrlGuard.Sanitize(invoice.HostedInvoiceUrl, _options, _environment),
            EntitlementStatus = entitlementStatus,
            TaxMinor = invoice.TaxMinor,
            TaxInclusive = invoice.TaxInclusive,
            TaxJurisdiction = invoice.TaxJurisdiction,
        };
    }

    public async Task<IReadOnlyList<AdminPaymentSummaryDto>> ListPaymentsAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        take = Math.Clamp(take <= 0 ? 50 : take, 1, 200);
        skip = Math.Max(0, skip);

        List<PaymentRecord> payments = (await _db.PaymentRecords.AsNoTracking()
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .OrderByDescending(x => x.CreatedUtc)
            .Skip(skip)
            .Take(take)
            .ToList();
        return payments.Select(MapPayment).ToList();
    }

    public async Task<IReadOnlyList<AdminDunningSummaryDto>> ListDunningAsync(
        string? status,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        take = Math.Clamp(take <= 0 ? 50 : take, 1, 200);
        skip = Math.Max(0, skip);

        IQueryable<DunningCase> query = _db.DunningCases.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status)
            && Enum.TryParse(status, ignoreCase: true, out DunningCaseStatus parsed))
        {
            query = query.Where(x => x.Status == parsed);
        }

        List<DunningCase> cases = (await query
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .OrderByDescending(x => x.FailureStartedUtc)
            .Skip(skip)
            .Take(take)
            .ToList();

        Dictionary<Guid, string> orgNames = await LoadOrgNamesAsync(
                cases.Select(x => x.OrganizationId).Distinct(),
                cancellationToken)
            .ConfigureAwait(false);

        var results = new List<AdminDunningSummaryDto>();
        foreach (DunningCase item in cases)
        {
            Entitlement? entitlement = await _db.Entitlements.AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.SourceType == EntitlementSourceType.Subscription
                        && x.SourceId == item.SubscriptionId,
                    cancellationToken)
                .ConfigureAwait(false);
            results.Add(MapDunning(item, orgNames, entitlement?.Status.ToString()));
        }

        return results;
    }

    public async Task<AdminDunningSummaryDto?> GetDunningAsync(
        Guid dunningId,
        CancellationToken cancellationToken = default)
    {
        DunningCase? item = await _db.DunningCases.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == dunningId, cancellationToken)
            .ConfigureAwait(false);
        if (item is null)
        {
            return null;
        }

        Dictionary<Guid, string> orgNames = await LoadOrgNamesAsync([item.OrganizationId], cancellationToken)
            .ConfigureAwait(false);
        Entitlement? entitlement = await _db.Entitlements.AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.SourceType == EntitlementSourceType.Subscription
                    && x.SourceId == item.SubscriptionId,
                cancellationToken)
            .ConfigureAwait(false);
        return MapDunning(item, orgNames, entitlement?.Status.ToString());
    }

    public async Task CloseDunningAsync(
        Guid operatorId,
        string operatorEmail,
        Guid dunningId,
        string? reason,
        CancellationToken cancellationToken = default)
    {
        DunningCase dunning = await _db.DunningCases
            .FirstOrDefaultAsync(x => x.Id == dunningId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Dunning case not found.");

        DateTimeOffset now = DateTimeOffset.UtcNow;
        dunning.Status = DunningCaseStatus.Closed;
        dunning.ResolvedUtc = now;
        dunning.UpdatedUtc = now;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "finance.dunning.close",
                "DunningCase",
                dunningId.ToString(),
                AdminAuditOutcome.Succeeded,
                reason,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<AdminRefundSummaryDto> CreateRefundAsync(
        Guid operatorId,
        string operatorEmail,
        Guid paymentId,
        CreateRefundRequest request,
        CancellationToken cancellationToken = default) =>
        _refunds.CreateRefundAsync(operatorId, operatorEmail, paymentId, request, cancellationToken);

    public async Task<IReadOnlyList<AdminRefundSummaryDto>> ListRefundsAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        take = Math.Clamp(take <= 0 ? 50 : take, 1, 200);
        skip = Math.Max(0, skip);

        List<Refund> refunds = (await _db.Refunds.AsNoTracking()
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .OrderByDescending(x => x.RequestedUtc)
            .Skip(skip)
            .Take(take)
            .ToList();
        return refunds.Select(MapRefund).ToList();
    }

    public async Task<BillingReconciliationReportDto> RunReconciliationAsync(
        Guid operatorId,
        string operatorEmail,
        CancellationToken cancellationToken = default)
    {
        BillingReconciliationReportDto report = await _reconciliation.ReconcileAsync(cancellationToken)
            .ConfigureAwait(false);
        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "finance.reconciliation.run",
                "Billing",
                null,
                AdminAuditOutcome.Succeeded,
                $"drift={report.DriftCount};repaired={report.RepairedCount}",
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return report;
    }

    public async Task SuspendEntitlementForDunningAsync(
        Guid operatorId,
        string operatorEmail,
        Guid dunningId,
        CancellationToken cancellationToken = default)
    {
        DunningCase dunning = await _db.DunningCases
            .FirstOrDefaultAsync(x => x.Id == dunningId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Dunning case not found.");

        dunning.GraceEndsUtc = DateTimeOffset.UtcNow.AddSeconds(-1);
        dunning.UpdatedUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _dunning.ExhaustGraceAsync(DateTimeOffset.UtcNow, cancellationToken).ConfigureAwait(false);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "finance.dunning.suspend",
                "DunningCase",
                dunningId.ToString(),
                AdminAuditOutcome.Succeeded,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task RestoreEntitlementForDunningAsync(
        Guid operatorId,
        string operatorEmail,
        Guid dunningId,
        CancellationToken cancellationToken = default)
    {
        DunningCase dunning = await _db.DunningCases
            .FirstOrDefaultAsync(x => x.Id == dunningId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Dunning case not found.");

        await _dunning.RecoverAsync(dunning.SubscriptionId, DateTimeOffset.UtcNow, cancellationToken)
            .ConfigureAwait(false);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "finance.dunning.restore",
                "DunningCase",
                dunningId.ToString(),
                AdminAuditOutcome.Succeeded,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<Dictionary<Guid, string>> LoadOrgNamesAsync(
        IEnumerable<Guid> organizationIds,
        CancellationToken cancellationToken)
    {
        List<Guid> ids = organizationIds.ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        return await _db.Organizations.AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Name, cancellationToken)
            .ConfigureAwait(false);
    }

    private static AdminInvoiceSummaryDto MapInvoice(Invoice invoice, IReadOnlyDictionary<Guid, string> orgNames) =>
        new()
        {
            Id = invoice.Id,
            OrganizationId = invoice.OrganizationId,
            OrganizationName = orgNames.GetValueOrDefault(invoice.OrganizationId),
            InvoiceNumber = invoice.InvoiceNumber,
            Status = invoice.Status.ToString(),
            Currency = invoice.Currency,
            TotalMinor = invoice.TotalMinor,
            AmountPaidMinor = invoice.AmountPaidMinor,
            AmountRefundedMinor = invoice.AmountRefundedMinor,
            IssuedUtc = invoice.IssuedUtc,
            SubscriptionId = invoice.SubscriptionId,
        };

    private static AdminPaymentSummaryDto MapPayment(PaymentRecord payment) =>
        new()
        {
            Id = payment.Id,
            OrganizationId = payment.OrganizationId,
            InvoiceId = payment.InvoiceId,
            Status = payment.Status.ToString(),
            Currency = payment.Currency,
            AmountMinor = payment.AmountMinor,
            AmountRefundedMinor = payment.AmountRefundedMinor,
            RefundableMinor = Math.Max(0, payment.AmountMinor - payment.AmountRefundedMinor),
            ProviderPaymentReference = payment.ProviderPaymentReference,
            PaymentMethodBrand = payment.PaymentMethodBrand,
            PaymentMethodLast4 = payment.PaymentMethodLast4,
            PaidUtc = payment.PaidUtc,
            FailureCategory = payment.FailureCategory,
        };

    private static AdminRefundSummaryDto MapRefund(Refund refund) =>
        new()
        {
            Id = refund.Id,
            PaymentId = refund.PaymentId,
            InvoiceId = refund.InvoiceId,
            Status = refund.Status.ToString(),
            Currency = refund.Currency,
            AmountMinor = refund.AmountMinor,
            Reason = refund.Reason,
            ProviderRefundReference = refund.ProviderRefundReference,
            RequestedUtc = refund.RequestedUtc,
            CompletedUtc = refund.CompletedUtc,
        };

    private static AdminDunningSummaryDto MapDunning(
        DunningCase item,
        IReadOnlyDictionary<Guid, string> orgNames,
        string? entitlementStatus) =>
        new()
        {
            Id = item.Id,
            OrganizationId = item.OrganizationId,
            OrganizationName = orgNames.GetValueOrDefault(item.OrganizationId),
            SubscriptionId = item.SubscriptionId,
            InvoiceId = item.InvoiceId,
            Status = item.Status.ToString(),
            AttemptCount = item.AttemptCount,
            FailureStartedUtc = item.FailureStartedUtc,
            GraceEndsUtc = item.GraceEndsUtc,
            FailureCategory = item.FailureCategory,
            EntitlementStatus = entitlementStatus,
        };

    public async Task<IReadOnlyList<CreditNoteSummaryDto>> ListCreditNotesAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        take = Math.Clamp(take <= 0 ? 50 : take, 1, 200);
        skip = Math.Max(0, skip);

        List<CreditNote> notes = (await _db.CreditNotes.AsNoTracking()
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .OrderByDescending(x => x.CreatedUtc)
            .Skip(skip)
            .Take(take)
            .ToList();
        return notes.Select(MapCreditNote).ToList();
    }

    private static CreditNoteSummaryDto MapCreditNote(CreditNote note) =>
        new()
        {
            Id = note.Id,
            InvoiceId = note.InvoiceId,
            OrganizationId = note.OrganizationId,
            Status = note.Status.ToString(),
            Currency = note.Currency,
            AmountMinor = note.AmountMinor,
            Reason = note.Reason,
            ProviderCreditNoteReference = note.ProviderCreditNoteReference,
            CreatedUtc = note.CreatedUtc,
        };

}
