using System.Net;
using System.Text;
using System.Text.Json;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Clients;

public interface IAdminApiClient
{
    Task<AdminAuthResponseDto?> LoginAsync(string email, string password, CancellationToken cancellationToken = default);

    Task<AdminAuthResponseDto?> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);

    Task LogoutAsync(Guid? sessionId, CancellationToken cancellationToken = default);

    Task<AdminOperatorDto?> MeAsync(CancellationToken cancellationToken = default);

    Task<AdminDashboardDto?> GetDashboardAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminSearchResultDto>> SearchAsync(string query, CancellationToken cancellationToken = default);

    Task<AdminPagedResultDto<AdminOrganizationSummaryDto>?> ListOrganizationsAsync(
        string? query,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<AdminOrganizationDetailDto?> GetOrganizationAsync(Guid id, CancellationToken cancellationToken = default);

    Task<AdminPagedResultDto<AdminInstallationSummaryDto>?> ListInstallationsAsync(
        string? health,
        string? environment,
        string? query,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<AdminPagedResultDto<AdminInstallationSummaryDto>?> ListInstallationsAsync(
        AdminInstallationListQuery filter,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<AdminInstallationDetailDto?> GetInstallationAsync(Guid id, CancellationToken cancellationToken = default);

    Task<AdminUsageSummaryDto?> GetUsageAsync(int days, CancellationToken cancellationToken = default);

    Task<AdminConnectedUsageDto?> GetConnectedUsageAsync(int days, CancellationToken cancellationToken = default);

    Task<AdminPagedResultDto<AdminSubscriptionSummaryDto>?> ListSubscriptionsAsync(
        string? status,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<AdminSubscriptionSummaryDto?> GetSubscriptionAsync(Guid id, CancellationToken cancellationToken = default);

    Task ReconcileSubscriptionsAsync(Guid? subscriptionId, string? reason, CancellationToken cancellationToken = default);

    Task<AdminPagedResultDto<AdminLicenseSummaryDto>?> ListLicensesAsync(
        string? status,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<AdminLicenseSummaryDto?> GetLicenseAsync(Guid id, CancellationToken cancellationToken = default);

    Task RevokeLicenseAsync(Guid id, string reason, CancellationToken cancellationToken = default);

    Task SuspendLicenseAsync(Guid id, string reason, CancellationToken cancellationToken = default);

    Task ResumeLicenseAsync(Guid id, string reason, CancellationToken cancellationToken = default);

    Task ReconcileLicenseAsync(Guid id, string? reason, CancellationToken cancellationToken = default);

    Task<AdminPagedResultDto<AdminReleaseSummaryDto>?> ListReleasesAsync(
        string? packageId,
        string? status,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<AdminReleaseSummaryDto?> UpsertReleaseAsync(
        PublishPackageReleaseRequest request,
        CancellationToken cancellationToken = default);

    Task PublishReleaseAsync(Guid id, CancellationToken cancellationToken = default);

    Task DeprecateReleaseAsync(Guid id, string? reason, CancellationToken cancellationToken = default);

    Task WithdrawReleaseAsync(Guid id, string reason, CancellationToken cancellationToken = default);

    Task<AdminPagedResultDto<AdminSupportSummaryDto>?> ListSupportAsync(
        string? status,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<AdminSupportDetailDto?> GetSupportAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Operators, for the assignee picker.</summary>
    Task<IReadOnlyList<AdminOperatorSummaryDto>> ListOperatorsAsync(CancellationToken cancellationToken = default);

    Task SetSupportStatusAsync(Guid id, string status, CancellationToken cancellationToken = default);

    Task AssignSupportAsync(Guid id, Guid operatorId, CancellationToken cancellationToken = default);

    Task<AdminPagedResultDto<AdminFeedbackSummaryDto>?> ListFeedbackAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminRatingSummaryDto>> ListRatingsAsync(CancellationToken cancellationToken = default);

    /// <summary>Packages a product can license, so the id is chosen rather than typed.</summary>
    Task<IReadOnlyList<AdminCatalogPackageDto>> ListCatalogPackagesAsync(CancellationToken cancellationToken = default);

    Task<AdminPackageSyncResultDto?> SyncPackagesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminProductSummaryDto>> ListProductsAsync(CancellationToken cancellationToken = default);

    Task<AdminProductDetailDto?> GetProductAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Creates an active product, plan and draft price in one call.</summary>
    Task<AdminQuickSetupResultDto?> QuickSetupProductAsync(
        AdminQuickSetupProductRequest request,
        CancellationToken cancellationToken = default);

    Task<AdminProductDetailDto?> CreateProductAsync(CreateAdminProductRequest request, CancellationToken cancellationToken = default);

    Task<AdminProductDetailDto?> UpdateProductAsync(Guid id, UpdateAdminProductRequest request, CancellationToken cancellationToken = default);

    Task ActivateProductAsync(Guid id, CancellationToken cancellationToken = default);

    Task RetireProductAsync(Guid id, CancellationToken cancellationToken = default);

    Task<AdminPlanDetailDto?> CreatePlanAsync(Guid productId, CreateAdminPlanRequest request, CancellationToken cancellationToken = default);

    Task<AdminPlanDetailDto?> GetPlanAsync(Guid id, CancellationToken cancellationToken = default);

    Task<AdminPlanDetailDto?> UpdatePlanAsync(Guid id, UpdateAdminPlanRequest request, CancellationToken cancellationToken = default);

    Task<AdminPlanDetailDto?> UpdatePlanCapabilitiesAsync(Guid id, UpdateAdminPlanCapabilitiesRequest request, CancellationToken cancellationToken = default);

    Task<AdminPlanDetailDto?> UpdatePlanAllowancesAsync(Guid id, UpdateAdminPlanAllowancesRequest request, CancellationToken cancellationToken = default);

    Task<AdminLicenceKeysDto?> GetLicenceKeysAsync(CancellationToken cancellationToken = default);

    Task<AdminIssuedLicenceKeyDto?> IssueLicenceKeyAsync(IssueAdminLicenceKeyRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gives an organization an entitlement directly, with no payment provider involved.
    /// </summary>
    Task<AdminGrantedEntitlementDto?> GrantEntitlementAsync(
        AdminGrantEntitlementRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>What a plan includes, and what else it could include.</summary>
    Task<AdminPlanBundleDto?> GetPlanBundleAsync(Guid planId, CancellationToken cancellationToken = default);

    Task AddBundleItemAsync(Guid planId, Guid includedPlanId, CancellationToken cancellationToken = default);

    Task RemoveBundleItemAsync(Guid planId, Guid includedPlanId, CancellationToken cancellationToken = default);

    Task ActivatePlanAsync(Guid id, CancellationToken cancellationToken = default);

    Task RetirePlanAsync(Guid id, CancellationToken cancellationToken = default);

    Task<AdminPriceSummaryDto?> CreatePriceAsync(Guid planId, CreateAdminPriceRequest request, CancellationToken cancellationToken = default);

    Task<AdminPriceSummaryDto?> PublishPriceAsync(Guid id, CancellationToken cancellationToken = default);

    Task RetirePriceAsync(Guid id, CancellationToken cancellationToken = default);

    Task<AdminPriceSummaryDto?> SyncPriceAsync(Guid id, CancellationToken cancellationToken = default);

    Task<AdminPaymentProviderStatusDto?> GetPaymentProviderStatusAsync(string provider, CancellationToken cancellationToken = default);

    Task<AdminPaymentProviderTestResultDto?> TestPaymentProviderAsync(string provider, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminPaymentEventDto>> ListPaymentEventsAsync(int take = 50, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminOperationJobDto>> ListJobsAsync(CancellationToken cancellationToken = default);

    Task<AdminDatabaseStatusDto?> GetDatabaseStatusAsync(CancellationToken cancellationToken = default);

    Task<AdminOperationalStatusDto?> GetOperationsStatusAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminOutboxMessageDto>> ListOutboxAsync(CancellationToken cancellationToken = default);

    Task<AdminBackupStatusDto?> GetBackupStatusAsync(CancellationToken cancellationToken = default);

    Task AcknowledgeOutboxAsync(Guid messageId, CancellationToken cancellationToken = default);

    Task TriggerBackupAsync(CancellationToken cancellationToken = default);

    Task VerifyBackupAsync(CancellationToken cancellationToken = default);

    Task RetryOutboxAsync(CancellationToken cancellationToken = default);

    Task RetryReconciliationAsync(CancellationToken cancellationToken = default);

    Task<AdminPagedResultDto<AdminNotificationListItemDto>?> ListNotificationsAsync(
        string? status,
        string? eventType,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<NotificationEventDto?> GetNotificationAsync(Guid id, CancellationToken cancellationToken = default);

    Task RetryNotificationAsync(Guid id, CancellationToken cancellationToken = default);

    Task<SupportPublicReplyDto?> AddSupportPublicReplyAsync(Guid id, string body, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminInternalNoteDto>> ListNotesAsync(
        string targetType,
        string targetId,
        CancellationToken cancellationToken = default);

    Task<AdminInternalNoteDto?> AddNoteAsync(
        string targetType,
        string targetId,
        string body,
        CancellationToken cancellationToken = default);

    Task<AdminPagedResultDto<AdminAuditEventDto>?> QueryAuditAsync(
        string? operatorEmail,
        string? action,
        string? targetType,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<AdminFinanceOverviewDto?> GetFinanceOverviewAsync(CancellationToken cancellationToken = default);

    Task<PurchasePageDto?> ListFinancePurchasesAsync(int skip, int take, CancellationToken cancellationToken = default);

    Task<AdminPurchaseDetailDto?> GetFinancePurchaseAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminInvoiceSummaryDto>> ListFinanceInvoicesAsync(
        string? status,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<AdminInvoiceDetailDto?> GetFinanceInvoiceAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminPaymentSummaryDto>> ListFinancePaymentsAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminDunningSummaryDto>> ListFinanceDunningAsync(
        string? status,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<AdminDunningSummaryDto?> GetFinanceDunningAsync(Guid id, CancellationToken cancellationToken = default);

    Task CloseFinanceDunningAsync(Guid id, string? reason, CancellationToken cancellationToken = default);

    Task SuspendFinanceDunningAsync(Guid id, CancellationToken cancellationToken = default);

    Task RestoreFinanceDunningAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CreditNoteSummaryDto>> ListFinanceCreditNotesAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<AdminRefundSummaryDto?> CreateFinanceRefundAsync(
        Guid paymentId,
        long amountMinor,
        string reason,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminRefundSummaryDto>> ListFinanceRefundsAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<BillingReconciliationReportDto?> RunFinanceReconciliationAsync(CancellationToken cancellationToken = default);
}

public sealed class AdminApiException : Exception
{
    public AdminApiException(HttpStatusCode statusCode, string message)
        : base(message)
    {
        StatusCode = statusCode;
    }

    public HttpStatusCode StatusCode { get; }
}

public sealed class AdminApiClient : IAdminApiClient
{
    private readonly HttpClient _http;
    private readonly JsonSerializerOptions _json;

    public AdminApiClient(HttpClient http, JsonSerializerOptions json)
    {
        _http = http;
        _json = json;
    }

    public Task<AdminAuthResponseDto?> LoginAsync(string email, string password, CancellationToken cancellationToken = default) =>
        PostAsync<AdminAuthResponseDto>("api/admin/v1/auth/login", new { email, password }, cancellationToken);

    public Task<AdminAuthResponseDto?> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default) =>
        PostAsync<AdminAuthResponseDto>("api/admin/v1/auth/refresh", new { refreshToken }, cancellationToken);

    public async Task LogoutAsync(Guid? sessionId, CancellationToken cancellationToken = default) =>
        await PostAsync<object>(
                "api/admin/v1/auth/logout",
                new { sessionId = sessionId ?? Guid.Empty, currentSessionId = sessionId ?? Guid.Empty },
                cancellationToken)
            .ConfigureAwait(false);

    public Task<AdminOperatorDto?> MeAsync(CancellationToken cancellationToken = default) =>
        GetAsync<AdminOperatorDto>("api/admin/v1/auth/me", cancellationToken);

    public Task<AdminDashboardDto?> GetDashboardAsync(CancellationToken cancellationToken = default) =>
        GetAsync<AdminDashboardDto>("api/admin/v1/dashboard", cancellationToken);

    public Task<IReadOnlyList<AdminSearchResultDto>> SearchAsync(string query, CancellationToken cancellationToken = default) =>
        GetListAsync<AdminSearchResultDto>($"api/admin/v1/search?q={Uri.EscapeDataString(query)}", cancellationToken);

    public Task<AdminPagedResultDto<AdminOrganizationSummaryDto>?> ListOrganizationsAsync(
        string? query,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        var qs = new StringBuilder($"api/admin/v1/organizations?skip={skip}&take={take}");
        if (!string.IsNullOrWhiteSpace(query))
        {
            qs.Append("&query=").Append(Uri.EscapeDataString(query));
        }

        return GetAsync<AdminPagedResultDto<AdminOrganizationSummaryDto>>(qs.ToString(), cancellationToken);
    }

    public Task<AdminOrganizationDetailDto?> GetOrganizationAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetAsync<AdminOrganizationDetailDto>($"api/admin/v1/organizations/{id:D}", cancellationToken);

    public Task<AdminPagedResultDto<AdminInstallationSummaryDto>?> ListInstallationsAsync(
        string? health,
        string? environment,
        string? query,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        return ListInstallationsAsync(
            new AdminInstallationListQuery { Health = health, Environment = environment, Query = query },
            skip,
            take,
            cancellationToken);
    }

    public Task<AdminPagedResultDto<AdminInstallationSummaryDto>?> ListInstallationsAsync(
        AdminInstallationListQuery filter,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var qs = new StringBuilder($"api/admin/v1/installations?skip={skip}&take={take}");
        Append(qs, "health", filter.Health);
        Append(qs, "environment", filter.Environment);
        Append(qs, "query", filter.Query);
        Append(qs, "license", filter.License);
        Append(qs, "packageId", filter.PackageId);
        return GetAsync<AdminPagedResultDto<AdminInstallationSummaryDto>>(qs.ToString(), cancellationToken);
    }

    public Task<AdminUsageSummaryDto?> GetUsageAsync(int days, CancellationToken cancellationToken = default) =>
        GetAsync<AdminUsageSummaryDto>($"api/admin/v1/usage?days={days}", cancellationToken);

    public Task<AdminConnectedUsageDto?> GetConnectedUsageAsync(int days, CancellationToken cancellationToken = default) =>
        GetAsync<AdminConnectedUsageDto>($"api/admin/v1/usage/connected?days={days}", cancellationToken);

    public Task<AdminInstallationDetailDto?> GetInstallationAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetAsync<AdminInstallationDetailDto>($"api/admin/v1/installations/{id:D}", cancellationToken);

    public Task<AdminPagedResultDto<AdminSubscriptionSummaryDto>?> ListSubscriptionsAsync(
        string? status,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        var qs = new StringBuilder($"api/admin/v1/subscriptions?skip={skip}&take={take}");
        Append(qs, "status", status);
        return GetAsync<AdminPagedResultDto<AdminSubscriptionSummaryDto>>(qs.ToString(), cancellationToken);
    }

    public Task<AdminSubscriptionSummaryDto?> GetSubscriptionAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetAsync<AdminSubscriptionSummaryDto>($"api/admin/v1/subscriptions/{id:D}", cancellationToken);

    public async Task ReconcileSubscriptionsAsync(
        Guid? subscriptionId,
        string? reason,
        CancellationToken cancellationToken = default) =>
        await PostAsync<object>(
                "api/admin/v1/subscriptions/reconcile",
                new { subscriptionId, reason },
                cancellationToken)
            .ConfigureAwait(false);

    public Task<AdminPagedResultDto<AdminLicenseSummaryDto>?> ListLicensesAsync(
        string? status,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        var qs = new StringBuilder($"api/admin/v1/licenses?skip={skip}&take={take}");
        Append(qs, "status", status);
        return GetAsync<AdminPagedResultDto<AdminLicenseSummaryDto>>(qs.ToString(), cancellationToken);
    }

    public Task<AdminLicenseSummaryDto?> GetLicenseAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetAsync<AdminLicenseSummaryDto>($"api/admin/v1/licenses/{id:D}", cancellationToken);

    public async Task RevokeLicenseAsync(Guid id, string reason, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/admin/v1/licenses/{id:D}/revoke", new { reason }, cancellationToken)
            .ConfigureAwait(false);

    public async Task SuspendLicenseAsync(Guid id, string reason, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/admin/v1/licenses/{id:D}/suspend", new { reason }, cancellationToken)
            .ConfigureAwait(false);

    public async Task ResumeLicenseAsync(Guid id, string reason, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/admin/v1/licenses/{id:D}/resume", new { reason }, cancellationToken)
            .ConfigureAwait(false);

    public async Task ReconcileLicenseAsync(Guid id, string? reason, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/admin/v1/licenses/{id:D}/reconcile", new { reason }, cancellationToken)
            .ConfigureAwait(false);

    public Task<AdminPagedResultDto<AdminReleaseSummaryDto>?> ListReleasesAsync(
        string? packageId,
        string? status,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        var qs = new StringBuilder($"api/admin/v1/releases?skip={skip}&take={take}");
        Append(qs, "packageId", packageId);
        Append(qs, "status", status);
        return GetAsync<AdminPagedResultDto<AdminReleaseSummaryDto>>(qs.ToString(), cancellationToken);
    }

    public Task<AdminReleaseSummaryDto?> UpsertReleaseAsync(
        PublishPackageReleaseRequest request,
        CancellationToken cancellationToken = default) =>
        PostAsync<AdminReleaseSummaryDto>("api/admin/v1/releases", request, cancellationToken);

    public async Task PublishReleaseAsync(Guid id, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/admin/v1/releases/{id:D}/publish", new { }, cancellationToken)
            .ConfigureAwait(false);

    public async Task DeprecateReleaseAsync(Guid id, string? reason, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/admin/v1/releases/{id:D}/deprecate", new { reason }, cancellationToken)
            .ConfigureAwait(false);

    public async Task WithdrawReleaseAsync(Guid id, string reason, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/admin/v1/releases/{id:D}/withdraw", new { reason }, cancellationToken)
            .ConfigureAwait(false);

    public Task<AdminPagedResultDto<AdminSupportSummaryDto>?> ListSupportAsync(
        string? status,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        var qs = new StringBuilder($"api/admin/v1/support?skip={skip}&take={take}");
        Append(qs, "status", status);
        return GetAsync<AdminPagedResultDto<AdminSupportSummaryDto>>(qs.ToString(), cancellationToken);
    }

    public Task<AdminSupportDetailDto?> GetSupportAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetAsync<AdminSupportDetailDto>($"api/admin/v1/support/{id:D}", cancellationToken);

    public Task<IReadOnlyList<AdminOperatorSummaryDto>> ListOperatorsAsync(
        CancellationToken cancellationToken = default) =>
        GetListAsync<AdminOperatorSummaryDto>("api/admin/v1/operators", cancellationToken);

    public async Task SetSupportStatusAsync(Guid id, string status, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/admin/v1/support/{id:D}/status", new { status }, cancellationToken)
            .ConfigureAwait(false);

    public async Task AssignSupportAsync(Guid id, Guid operatorId, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/admin/v1/support/{id:D}/assign", new { operatorId }, cancellationToken)
            .ConfigureAwait(false);

    public Task<SupportPublicReplyDto?> AddSupportPublicReplyAsync(
        Guid id,
        string body,
        CancellationToken cancellationToken = default) =>
        PostAsync<SupportPublicReplyDto>($"api/admin/v1/support/{id:D}/public-replies", new { body }, cancellationToken);

    public Task<AdminPagedResultDto<AdminFeedbackSummaryDto>?> ListFeedbackAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default) =>
        GetAsync<AdminPagedResultDto<AdminFeedbackSummaryDto>>(
            $"api/admin/v1/feedback?skip={skip}&take={take}",
            cancellationToken);

    public Task<IReadOnlyList<AdminRatingSummaryDto>> ListRatingsAsync(CancellationToken cancellationToken = default) =>
        GetListAsync<AdminRatingSummaryDto>("api/admin/v1/ratings", cancellationToken);

    public Task<IReadOnlyList<AdminCatalogPackageDto>> ListCatalogPackagesAsync(
        CancellationToken cancellationToken = default) =>
        GetListAsync<AdminCatalogPackageDto>("api/admin/v1/packages", cancellationToken);

    public Task<AdminPackageSyncResultDto?> SyncPackagesAsync(CancellationToken cancellationToken = default) =>
        PostAsync<AdminPackageSyncResultDto>("api/admin/v1/catalog/sync-packages", new { }, cancellationToken);

    public Task<IReadOnlyList<AdminProductSummaryDto>> ListProductsAsync(CancellationToken cancellationToken = default) =>
        GetListAsync<AdminProductSummaryDto>("api/admin/v1/products", cancellationToken);

    public Task<AdminProductDetailDto?> GetProductAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetAsync<AdminProductDetailDto>($"api/admin/v1/products/{id:D}", cancellationToken);

    public Task<AdminQuickSetupResultDto?> QuickSetupProductAsync(
        AdminQuickSetupProductRequest request,
        CancellationToken cancellationToken = default) =>
        PostAsync<AdminQuickSetupResultDto>("api/admin/v1/catalog/quick-setup", request, cancellationToken);

    public Task<AdminProductDetailDto?> CreateProductAsync(
        CreateAdminProductRequest request,
        CancellationToken cancellationToken = default) =>
        PostAsync<AdminProductDetailDto>("api/admin/v1/products", request, cancellationToken);

    public Task<AdminProductDetailDto?> UpdateProductAsync(
        Guid id,
        UpdateAdminProductRequest request,
        CancellationToken cancellationToken = default) =>
        PutAsync<AdminProductDetailDto>($"api/admin/v1/products/{id:D}", request, cancellationToken);

    public async Task ActivateProductAsync(Guid id, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/admin/v1/products/{id:D}/activate", new { }, cancellationToken)
            .ConfigureAwait(false);

    public async Task RetireProductAsync(Guid id, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/admin/v1/products/{id:D}/retire", new { }, cancellationToken)
            .ConfigureAwait(false);

    public Task<AdminPlanDetailDto?> CreatePlanAsync(
        Guid productId,
        CreateAdminPlanRequest request,
        CancellationToken cancellationToken = default) =>
        PostAsync<AdminPlanDetailDto>($"api/admin/v1/products/{productId:D}/plans", request, cancellationToken);

    public Task<AdminPlanDetailDto?> GetPlanAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetAsync<AdminPlanDetailDto>($"api/admin/v1/plans/{id:D}", cancellationToken);

    public Task<AdminPlanDetailDto?> UpdatePlanAsync(
        Guid id,
        UpdateAdminPlanRequest request,
        CancellationToken cancellationToken = default) =>
        PutAsync<AdminPlanDetailDto>($"api/admin/v1/plans/{id:D}", request, cancellationToken);

    public Task<AdminPlanDetailDto?> UpdatePlanCapabilitiesAsync(
        Guid id,
        UpdateAdminPlanCapabilitiesRequest request,
        CancellationToken cancellationToken = default) =>
        PutAsync<AdminPlanDetailDto>($"api/admin/v1/plans/{id:D}/capabilities", request, cancellationToken);

    public Task<AdminPlanDetailDto?> UpdatePlanAllowancesAsync(
        Guid id,
        UpdateAdminPlanAllowancesRequest request,
        CancellationToken cancellationToken = default) =>
        PutAsync<AdminPlanDetailDto>($"api/admin/v1/plans/{id:D}/allowances", request, cancellationToken);

    public Task<AdminLicenceKeysDto?> GetLicenceKeysAsync(CancellationToken cancellationToken = default) =>
        GetAsync<AdminLicenceKeysDto>("api/admin/v1/licence-keys", cancellationToken);

    public Task<AdminIssuedLicenceKeyDto?> IssueLicenceKeyAsync(
        IssueAdminLicenceKeyRequest request,
        CancellationToken cancellationToken = default) =>
        PostAsync<AdminIssuedLicenceKeyDto>("api/admin/v1/licence-keys", request, cancellationToken);

    public Task<AdminGrantedEntitlementDto?> GrantEntitlementAsync(
        AdminGrantEntitlementRequest request,
        CancellationToken cancellationToken = default) =>
        PostAsync<AdminGrantedEntitlementDto>("api/admin/v1/entitlements/grant", request, cancellationToken);

    public Task<AdminPlanBundleDto?> GetPlanBundleAsync(Guid planId, CancellationToken cancellationToken = default) =>
        GetAsync<AdminPlanBundleDto>($"api/admin/v1/plans/{planId:D}/bundle", cancellationToken);

    public async Task AddBundleItemAsync(
        Guid planId,
        Guid includedPlanId,
        CancellationToken cancellationToken = default) =>
        await PostAsync<object>(
                $"api/admin/v1/plans/{planId:D}/bundle/items",
                new { includedPlanId },
                cancellationToken)
            .ConfigureAwait(false);

    public async Task RemoveBundleItemAsync(
        Guid planId,
        Guid includedPlanId,
        CancellationToken cancellationToken = default) =>
        await DeleteAsync($"api/admin/v1/plans/{planId:D}/bundle/items/{includedPlanId:D}", cancellationToken)
            .ConfigureAwait(false);

    public async Task ActivatePlanAsync(Guid id, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/admin/v1/plans/{id:D}/activate", new { }, cancellationToken)
            .ConfigureAwait(false);

    public async Task RetirePlanAsync(Guid id, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/admin/v1/plans/{id:D}/retire", new { }, cancellationToken)
            .ConfigureAwait(false);

    public Task<AdminPriceSummaryDto?> CreatePriceAsync(
        Guid planId,
        CreateAdminPriceRequest request,
        CancellationToken cancellationToken = default) =>
        PostAsync<AdminPriceSummaryDto>($"api/admin/v1/plans/{planId:D}/prices", request, cancellationToken);

    public Task<AdminPriceSummaryDto?> PublishPriceAsync(Guid id, CancellationToken cancellationToken = default) =>
        PostAsync<AdminPriceSummaryDto>($"api/admin/v1/prices/{id:D}/publish", new { }, cancellationToken);

    public async Task RetirePriceAsync(Guid id, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/admin/v1/prices/{id:D}/retire", new { }, cancellationToken)
            .ConfigureAwait(false);

    public Task<AdminPriceSummaryDto?> SyncPriceAsync(Guid id, CancellationToken cancellationToken = default) =>
        PostAsync<AdminPriceSummaryDto>($"api/admin/v1/prices/{id:D}/sync", new { }, cancellationToken);

    public Task<AdminPaymentProviderStatusDto?> GetPaymentProviderStatusAsync(
        string provider,
        CancellationToken cancellationToken = default) =>
        GetAsync<AdminPaymentProviderStatusDto>(
            $"api/admin/v1/payment-providers/{Uri.EscapeDataString(provider)}/status",
            cancellationToken);

    public Task<AdminPaymentProviderTestResultDto?> TestPaymentProviderAsync(
        string provider,
        CancellationToken cancellationToken = default) =>
        PostAsync<AdminPaymentProviderTestResultDto>(
            $"api/admin/v1/payment-providers/{Uri.EscapeDataString(provider)}/test",
            new { },
            cancellationToken);

    public Task<IReadOnlyList<AdminPaymentEventDto>> ListPaymentEventsAsync(
        int take = 50,
        CancellationToken cancellationToken = default) =>
        GetListAsync<AdminPaymentEventDto>($"api/admin/v1/payment-providers/events?take={take}", cancellationToken);

    public Task<IReadOnlyList<AdminOperationJobDto>> ListJobsAsync(CancellationToken cancellationToken = default) =>
        GetListAsync<AdminOperationJobDto>("api/admin/v1/operations/jobs", cancellationToken);

    public Task<AdminDatabaseStatusDto?> GetDatabaseStatusAsync(CancellationToken cancellationToken = default) =>
        GetAsync<AdminDatabaseStatusDto>("api/admin/v1/operations/database", cancellationToken);

    public Task<AdminOperationalStatusDto?> GetOperationsStatusAsync(CancellationToken cancellationToken = default) =>
        GetAsync<AdminOperationalStatusDto>("api/admin/v1/operations/status", cancellationToken);

    public Task<IReadOnlyList<AdminOutboxMessageDto>> ListOutboxAsync(CancellationToken cancellationToken = default) =>
        GetListAsync<AdminOutboxMessageDto>("api/admin/v1/operations/outbox", cancellationToken);

    public Task<AdminBackupStatusDto?> GetBackupStatusAsync(CancellationToken cancellationToken = default) =>
        GetAsync<AdminBackupStatusDto>("api/admin/v1/operations/backups", cancellationToken);

    public async Task AcknowledgeOutboxAsync(Guid messageId, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/admin/v1/operations/outbox/{messageId:D}/acknowledge", new { }, cancellationToken)
            .ConfigureAwait(false);

    public async Task TriggerBackupAsync(CancellationToken cancellationToken = default) =>
        await PostAsync<object>("api/admin/v1/operations/backups/run", new { }, cancellationToken)
            .ConfigureAwait(false);

    public async Task VerifyBackupAsync(CancellationToken cancellationToken = default) =>
        await PostAsync<object>("api/admin/v1/operations/backups/verify", new { }, cancellationToken)
            .ConfigureAwait(false);

    public async Task RetryOutboxAsync(CancellationToken cancellationToken = default) =>
        await PostAsync<object>("api/admin/v1/operations/outbox/retry", new { }, cancellationToken)
            .ConfigureAwait(false);

    public async Task RetryReconciliationAsync(CancellationToken cancellationToken = default) =>
        await PostAsync<object>("api/admin/v1/operations/reconciliation/retry", new { }, cancellationToken)
            .ConfigureAwait(false);

    public Task<AdminPagedResultDto<AdminNotificationListItemDto>?> ListNotificationsAsync(
        string? status,
        string? eventType,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        var qs = new StringBuilder("api/admin/v1/notifications?");
        if (!string.IsNullOrWhiteSpace(status))
        {
            qs.Append("status=").Append(Uri.EscapeDataString(status)).Append('&');
        }

        if (!string.IsNullOrWhiteSpace(eventType))
        {
            qs.Append("eventType=").Append(Uri.EscapeDataString(eventType)).Append('&');
        }

        qs.Append("skip=").Append(skip).Append("&take=").Append(take);
        return GetAsync<AdminPagedResultDto<AdminNotificationListItemDto>>(qs.ToString(), cancellationToken);
    }

    public Task<NotificationEventDto?> GetNotificationAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetAsync<NotificationEventDto>($"api/admin/v1/notifications/{id:D}", cancellationToken);

    public async Task RetryNotificationAsync(Guid id, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/admin/v1/notifications/{id:D}/retry", new { }, cancellationToken)
            .ConfigureAwait(false);

    public Task<IReadOnlyList<AdminInternalNoteDto>> ListNotesAsync(
        string targetType,
        string targetId,
        CancellationToken cancellationToken = default) =>
        GetListAsync<AdminInternalNoteDto>(
            $"api/admin/v1/notes?targetType={Uri.EscapeDataString(targetType)}&targetId={Uri.EscapeDataString(targetId)}",
            cancellationToken);

    public Task<AdminInternalNoteDto?> AddNoteAsync(
        string targetType,
        string targetId,
        string body,
        CancellationToken cancellationToken = default) =>
        PostAsync<AdminInternalNoteDto>(
            "api/admin/v1/notes",
            new { targetType, targetId, body },
            cancellationToken);

    public Task<AdminPagedResultDto<AdminAuditEventDto>?> QueryAuditAsync(
        string? operatorEmail,
        string? action,
        string? targetType,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        var qs = new StringBuilder($"api/admin/v1/audit?skip={skip}&take={take}");
        Append(qs, "operatorEmail", operatorEmail);
        Append(qs, "action", action);
        Append(qs, "targetType", targetType);
        if (fromUtc is not null)
        {
            qs.Append("&fromUtc=").Append(Uri.EscapeDataString(fromUtc.Value.ToString("O")));
        }

        if (toUtc is not null)
        {
            qs.Append("&toUtc=").Append(Uri.EscapeDataString(toUtc.Value.ToString("O")));
        }

        return GetAsync<AdminPagedResultDto<AdminAuditEventDto>>(qs.ToString(), cancellationToken);
    }

    public Task<AdminFinanceOverviewDto?> GetFinanceOverviewAsync(CancellationToken cancellationToken = default) =>
        GetAsync<AdminFinanceOverviewDto>("api/admin/v1/finance/overview", cancellationToken);

    public Task<PurchasePageDto?> ListFinancePurchasesAsync(int skip, int take,
        CancellationToken cancellationToken = default) =>
        GetAsync<PurchasePageDto>($"api/admin/v1/finance/purchases?skip={skip}&take={take}", cancellationToken);

    public Task<AdminPurchaseDetailDto?> GetFinancePurchaseAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetAsync<AdminPurchaseDetailDto>($"api/admin/v1/finance/purchases/{id:D}", cancellationToken);

    public Task<IReadOnlyList<AdminInvoiceSummaryDto>> ListFinanceInvoicesAsync(
        string? status,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        var qs = new StringBuilder($"api/admin/v1/finance/invoices?skip={skip}&take={take}");
        Append(qs, "status", status);
        return GetListAsync<AdminInvoiceSummaryDto>(qs.ToString(), cancellationToken);
    }

    public Task<AdminInvoiceDetailDto?> GetFinanceInvoiceAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetAsync<AdminInvoiceDetailDto>($"api/admin/v1/finance/invoices/{id:D}", cancellationToken);

    public Task<IReadOnlyList<AdminPaymentSummaryDto>> ListFinancePaymentsAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default) =>
        GetListAsync<AdminPaymentSummaryDto>($"api/admin/v1/finance/payments?skip={skip}&take={take}", cancellationToken);

    public Task<IReadOnlyList<AdminDunningSummaryDto>> ListFinanceDunningAsync(
        string? status,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        var qs = new StringBuilder($"api/admin/v1/finance/dunning?skip={skip}&take={take}");
        Append(qs, "status", status);
        return GetListAsync<AdminDunningSummaryDto>(qs.ToString(), cancellationToken);
    }

    public Task<AdminDunningSummaryDto?> GetFinanceDunningAsync(Guid id, CancellationToken cancellationToken = default) =>
        GetAsync<AdminDunningSummaryDto>($"api/admin/v1/finance/dunning/{id:D}", cancellationToken);

    public async Task CloseFinanceDunningAsync(Guid id, string? reason, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/admin/v1/finance/dunning/{id:D}/close", new { reason }, cancellationToken)
            .ConfigureAwait(false);

    public Task<AdminRefundSummaryDto?> CreateFinanceRefundAsync(
        Guid paymentId,
        long amountMinor,
        string reason,
        CancellationToken cancellationToken = default) =>
        PostAsync<AdminRefundSummaryDto>(
            $"api/admin/v1/finance/payments/{paymentId:D}/refunds",
            new { amountMinor, reason },
            cancellationToken);

    public Task<IReadOnlyList<AdminRefundSummaryDto>> ListFinanceRefundsAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default) =>
        GetListAsync<AdminRefundSummaryDto>($"api/admin/v1/finance/refunds?skip={skip}&take={take}", cancellationToken);

    public Task<BillingReconciliationReportDto?> RunFinanceReconciliationAsync(CancellationToken cancellationToken = default) =>
        PostAsync<BillingReconciliationReportDto>("api/admin/v1/finance/reconciliation/run", new { }, cancellationToken);

    private static void Append(StringBuilder qs, string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            qs.Append('&').Append(name).Append('=').Append(Uri.EscapeDataString(value));
        }
    }


    public async Task SuspendFinanceDunningAsync(Guid id, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/admin/v1/finance/dunning/{id:D}/suspend", new { }, cancellationToken)
            .ConfigureAwait(false);

    public async Task RestoreFinanceDunningAsync(Guid id, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/admin/v1/finance/dunning/{id:D}/restore", new { }, cancellationToken)
            .ConfigureAwait(false);

    public Task<IReadOnlyList<CreditNoteSummaryDto>> ListFinanceCreditNotesAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default) =>
        GetListAsync<CreditNoteSummaryDto>($"api/admin/v1/finance/credit-notes?skip={skip}&take={take}", cancellationToken);

    private async Task<T?> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync(path, cancellationToken).ConfigureAwait(false);
        await EnsureSuccessAsync(response).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NoContent)
        {
            return default;
        }

        return await response.Content.ReadFromJsonAsync<T>(_json, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<T>> GetListAsync<T>(string path, CancellationToken cancellationToken)
    {
        T[]? items = await GetAsync<T[]>(path, cancellationToken).ConfigureAwait(false);
        return items ?? [];
    }

    private async Task<T?> PostAsync<T>(string path, object body, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http
            .PostAsJsonAsync(path, body, _json, cancellationToken)
            .ConfigureAwait(false);
        return await ReadResponseAsync<T>(response, cancellationToken).ConfigureAwait(false);
    }

    private async Task<T?> PutAsync<T>(string path, object body, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http
            .PutAsJsonAsync(path, body, _json, cancellationToken)
            .ConfigureAwait(false);
        return await ReadResponseAsync<T>(response, cancellationToken).ConfigureAwait(false);
    }

    private async Task DeleteAsync(string path, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.DeleteAsync(path, cancellationToken)
            .ConfigureAwait(false);
        await EnsureSuccessAsync(response).ConfigureAwait(false);
    }

    private async Task<T?> ReadResponseAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await EnsureSuccessAsync(response).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NoContent
            || response.Content.Headers.ContentLength == 0)
        {
            return default;
        }

        string raw = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return default;
        }

        return JsonSerializer.Deserialize<T>(raw, _json);
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        string message = body;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out JsonElement error))
            {
                message = error.GetString() ?? body;
            }
        }
        catch
        {
            // keep raw body
        }

        throw new AdminApiException(response.StatusCode, string.IsNullOrWhiteSpace(message) ? response.ReasonPhrase ?? "Request failed." : message);
    }
}

/// <summary>Filters of Admin's installation list.</summary>
public sealed class AdminInstallationListQuery
{
    public string? Health { get; init; }

    public string? Environment { get; init; }

    public string? Query { get; init; }

    /// <summary><c>Licensed</c>, <c>Trial</c>, <c>Grace</c>, <c>Expired</c>, <c>None</c> or <c>Unlicensed</c>.</summary>
    public string? License { get; init; }

    public string? PackageId { get; init; }
}
