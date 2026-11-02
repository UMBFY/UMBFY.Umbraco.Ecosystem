using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IBillingAccountService
{
    Task<BillingAccountDto> GetOrCreateAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<BillingAccountDto> UpdateAsync(
        Guid userId,
        Guid organizationId,
        UpdateBillingAccountRequest request,
        CancellationToken cancellationToken = default);
}

public interface IPortalBillingService
{
    Task<PortalBillingOverviewDto> GetOverviewAsync(Guid userId, Guid organizationId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalInvoiceSummaryDto>> ListInvoicesAsync(Guid userId, Guid organizationId, CancellationToken cancellationToken = default);

    Task<PortalInvoiceDetailDto?> GetInvoiceAsync(Guid userId, Guid organizationId, Guid invoiceId, CancellationToken cancellationToken = default);

    Task<BillingAccountDto> GetAccountAsync(Guid userId, Guid organizationId, CancellationToken cancellationToken = default);

    Task<BillingAccountDto> UpdateAccountAsync(Guid userId, Guid organizationId, UpdateBillingAccountRequest request, CancellationToken cancellationToken = default);

    Task<ProviderPaymentMethodSessionResult> CreatePaymentMethodSessionAsync(Guid userId, Guid organizationId, string returnUrl, CancellationToken cancellationToken = default);
}

public interface IRefundService
{
    Task<AdminRefundSummaryDto> CreateRefundAsync(
        Guid operatorId,
        string operatorEmail,
        Guid paymentId,
        CreateRefundRequest request,
        CancellationToken cancellationToken = default);

    Task ApplyProviderRefundWebhookAsync(
        PaymentWebhookResult result,
        PaymentProviderKind provider,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);
}

public interface IBillingLedgerService
{
    Task ApplyWebhookAsync(
        PaymentWebhookResult result,
        PaymentProviderKind providerKind,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);
}

public interface IDunningService
{
    Task OpenOrUpdateForFailureAsync(
        Guid organizationId,
        Guid subscriptionId,
        Guid? invoiceId,
        string? failureCategory,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);

    Task RecoverAsync(Guid subscriptionId, DateTimeOffset now, CancellationToken cancellationToken = default);

    Task ExhaustGraceAsync(DateTimeOffset now, CancellationToken cancellationToken = default);
}

public interface IBillingReconciliationService
{
    Task<BillingReconciliationReportDto> ReconcileAsync(CancellationToken cancellationToken = default);
}

public interface IAdminFinanceService
{
    Task<AdminFinanceOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminInvoiceSummaryDto>> ListInvoicesAsync(string? status, int skip, int take, CancellationToken cancellationToken = default);

    Task<AdminInvoiceDetailDto?> GetInvoiceAsync(Guid invoiceId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminPaymentSummaryDto>> ListPaymentsAsync(int skip, int take, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminDunningSummaryDto>> ListDunningAsync(string? status, int skip, int take, CancellationToken cancellationToken = default);

    Task<AdminDunningSummaryDto?> GetDunningAsync(Guid dunningId, CancellationToken cancellationToken = default);

    Task CloseDunningAsync(Guid operatorId, string operatorEmail, Guid dunningId, string? reason, CancellationToken cancellationToken = default);

    Task<AdminRefundSummaryDto> CreateRefundAsync(
        Guid operatorId,
        string operatorEmail,
        Guid paymentId,
        CreateRefundRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminRefundSummaryDto>> ListRefundsAsync(int skip, int take, CancellationToken cancellationToken = default);

    Task<BillingReconciliationReportDto> RunReconciliationAsync(Guid operatorId, string operatorEmail, CancellationToken cancellationToken = default);

    Task SuspendEntitlementForDunningAsync(
        Guid operatorId,
        string operatorEmail,
        Guid dunningId,
        CancellationToken cancellationToken = default);

    Task RestoreEntitlementForDunningAsync(
        Guid operatorId,
        string operatorEmail,
        Guid dunningId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CreditNoteSummaryDto>> ListCreditNotesAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default);
}


public interface IBillingNotificationDeliveryService
{
    Task<int> DeliverPendingAsync(CancellationToken cancellationToken = default);
}
