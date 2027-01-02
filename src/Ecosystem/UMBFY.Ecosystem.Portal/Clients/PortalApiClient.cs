using System.Net;
using System.Text.Json;
using UMBFY.Ecosystem.Portal.Models;

namespace UMBFY.Ecosystem.Portal.Clients;

public interface IPortalApiClient
{
    Task<RegisterResponseDto?> RegisterAsync(
        string email,
        string displayName,
        string password,
        string organizationName,
        CancellationToken cancellationToken = default);

    Task<AuthResponseDto?> LoginAsync(string email, string password, CancellationToken cancellationToken = default);

    Task VerifyEmailAsync(string email, string token, CancellationToken cancellationToken = default);

    Task ResendVerificationAsync(string email, CancellationToken cancellationToken = default);

    Task ForgotPasswordAsync(string email, CancellationToken cancellationToken = default);

    Task ResetPasswordAsync(string email, string token, string newPassword, CancellationToken cancellationToken = default);

    Task<AuthResponseDto?> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);

    Task ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalAuthSessionDto>> ListSessionsAsync(CancellationToken cancellationToken = default);

    Task RevokeSessionAsync(Guid sessionId, CancellationToken cancellationToken = default);

    Task RevokeOtherSessionsAsync(Guid currentSessionId, CancellationToken cancellationToken = default);

    Task LogoutAsync(Guid? currentSessionId, CancellationToken cancellationToken = default);

    Task<PortalUserDto?> MeAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalOrganizationDto>> ListOrganizationsAsync(CancellationToken cancellationToken = default);

    Task<PortalOrganizationDto?> GetOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalMemberDto>> ListMembersAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<PortalDashboardDto?> GetDashboardAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NotificationPreferenceDto>> GetNotificationPreferencesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NotificationPreferenceDto>> UpdateNotificationPreferencesAsync(
        IReadOnlyList<NotificationPreferenceDto> updates,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalInstallationDto>> ListInstallationsAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<PortalInstallationDto?> GetInstallationAsync(Guid organizationId, Guid installationId, CancellationToken cancellationToken = default);

    Task<PortalActivationPendingDto?> GetActivationAsync(string code, CancellationToken cancellationToken = default);

    Task<PortalActivationConfirmResultDto?> ConfirmActivationAsync(
        string code,
        Guid organizationId,
        string? displayName = null,
        string? domain = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalPackageDto>> ListPackagesAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<PortalPackageDto?> GetPackageAsync(Guid organizationId, string packageId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalPackageReleaseDto>> ListPackageReleasesAsync(
        Guid organizationId,
        string packageId,
        CancellationToken cancellationToken = default);

    Task<PortalInstallationUpdatesDto?> GetInstallationUpdatesAsync(
        Guid organizationId,
        Guid installationId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalLicenseDto>> ListLicensesAsync(Guid organizationId, string? status = null, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalSupportDto>> ListSupportAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<PortalSupportDto?> GetSupportAsync(Guid organizationId, Guid submissionId, CancellationToken cancellationToken = default);

    Task<PortalSupportDto?> CreateSupportAsync(Guid organizationId, CreateSupportRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalProductDto>> ListProductsAsync(CancellationToken cancellationToken = default);

    /// <summary>The public pricing catalogue; needs no sign-in.</summary>
    Task<IReadOnlyList<PublicPricingProductDto>> GetPublicPricingAsync(CancellationToken cancellationToken = default);

    Task<PortalProductDto?> GetProductAsync(Guid productId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalPlanDto>> ListPlansAsync(Guid productId, CancellationToken cancellationToken = default);

    Task<PortalCheckoutResultDto?> CreateCheckoutAsync(
        Guid organizationId,
        Guid planId,
        Guid priceId,
        bool startTrial,
        string successUrl,
        string cancelUrl,
        CancellationToken cancellationToken = default);

    Task CompleteTestCheckoutAsync(
        Guid organizationId,
        Guid checkoutSessionId,
        CancellationToken cancellationToken = default);

    Task<PortalPurchasePageDto?> ListPurchasesAsync(Guid organizationId, int skip, int take,
        CancellationToken cancellationToken = default);

    Task<PortalPurchaseDetailDto?> GetPurchaseAsync(Guid organizationId, Guid purchaseId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalSubscriptionDto>> ListSubscriptionsAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default);

    Task<PortalSubscriptionDto?> GetSubscriptionAsync(
        Guid organizationId,
        Guid subscriptionId,
        CancellationToken cancellationToken = default);

    Task<PortalSubscriptionDto?> CancelSubscriptionAsync(
        Guid organizationId,
        Guid subscriptionId,
        bool cancelAtPeriodEnd,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalEntitlementDto>> ListEntitlementsAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default);

    Task<PortalEntitlementDto?> GetEntitlementAsync(
        Guid organizationId,
        Guid entitlementId,
        CancellationToken cancellationToken = default);

    Task<PortalEntitlementAssignmentDto?> AssignEntitlementAsync(
        Guid organizationId,
        Guid entitlementId,
        Guid installationId,
        CancellationToken cancellationToken = default);

    Task UnassignEntitlementAsync(
        Guid organizationId,
        Guid entitlementId,
        Guid assignmentId,
        CancellationToken cancellationToken = default);

    Task<PortalBillingOverviewDto?> GetBillingOverviewAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalInvoiceSummaryDto>> ListBillingInvoicesAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default);

    Task<PortalInvoiceDetailDto?> GetBillingInvoiceAsync(
        Guid organizationId,
        Guid invoiceId,
        CancellationToken cancellationToken = default);

    Task<PortalBillingAccountDto?> GetBillingAccountAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default);

    Task<PortalBillingAccountDto?> UpdateBillingAccountAsync(
        Guid organizationId,
        object request,
        CancellationToken cancellationToken = default);

    Task<PortalPaymentMethodSessionDto?> CreatePaymentMethodSessionAsync(
        Guid organizationId,
        string returnUrl,
        CancellationToken cancellationToken = default);
}

public sealed class PortalApiException : Exception
{
    public PortalApiException(HttpStatusCode statusCode, string message, string? code = null)
        : base(message)
    {
        StatusCode = statusCode;
        Code = code;
    }

    public HttpStatusCode StatusCode { get; }

    public string? Code { get; }
}

public sealed class PortalApiClient : IPortalApiClient
{
    private readonly HttpClient _http;
    private readonly JsonSerializerOptions _json;

    public PortalApiClient(HttpClient http, JsonSerializerOptions json)
    {
        _http = http;
        _json = json;
    }

    public Task<RegisterResponseDto?> RegisterAsync(
        string email,
        string displayName,
        string password,
        string organizationName,
        CancellationToken cancellationToken = default) =>
        PostAsync<RegisterResponseDto>(
            "api/portal/v1/auth/register",
            new { email, displayName, password, organizationName },
            cancellationToken);

    public Task<AuthResponseDto?> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default) =>
        PostAsync<AuthResponseDto>("api/portal/v1/auth/login", new { email, password }, cancellationToken);

    public async Task VerifyEmailAsync(string email, string token, CancellationToken cancellationToken = default) =>
        await PostAsync<object>("api/portal/v1/auth/verify-email", new { email, token }, cancellationToken)
            .ConfigureAwait(false);

    public async Task ResendVerificationAsync(string email, CancellationToken cancellationToken = default) =>
        await PostAsync<object>("api/portal/v1/auth/resend-verification", new { email }, cancellationToken)
            .ConfigureAwait(false);

    public async Task ForgotPasswordAsync(string email, CancellationToken cancellationToken = default) =>
        await PostAsync<object>("api/portal/v1/auth/forgot-password", new { email }, cancellationToken)
            .ConfigureAwait(false);

    public async Task ResetPasswordAsync(
        string email,
        string token,
        string newPassword,
        CancellationToken cancellationToken = default) =>
        await PostAsync<object>(
                "api/portal/v1/auth/reset-password",
                new { email, token, newPassword },
                cancellationToken)
            .ConfigureAwait(false);

    public Task<AuthResponseDto?> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default) =>
        PostAsync<AuthResponseDto>("api/portal/v1/auth/refresh", new { refreshToken }, cancellationToken);

    public async Task ChangePasswordAsync(
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default) =>
        await PostAsync<object>(
                "api/portal/v1/auth/change-password",
                new { currentPassword, newPassword },
                cancellationToken)
            .ConfigureAwait(false);

    public Task<IReadOnlyList<PortalAuthSessionDto>> ListSessionsAsync(CancellationToken cancellationToken = default) =>
        GetListAsync<PortalAuthSessionDto>("api/portal/v1/auth/sessions", cancellationToken);

    public async Task RevokeSessionAsync(Guid sessionId, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/portal/v1/auth/sessions/{sessionId:D}/revoke", new { }, cancellationToken)
            .ConfigureAwait(false);

    public async Task RevokeOtherSessionsAsync(Guid currentSessionId, CancellationToken cancellationToken = default) =>
        await PostAsync<object>(
                "api/portal/v1/auth/sessions/revoke-others",
                new { currentSessionId },
                cancellationToken)
            .ConfigureAwait(false);

    public async Task LogoutAsync(Guid? currentSessionId, CancellationToken cancellationToken = default) =>
        await PostAsync<object>(
                "api/portal/v1/auth/logout",
                new { currentSessionId = currentSessionId ?? Guid.Empty },
                cancellationToken)
            .ConfigureAwait(false);

    public Task<PortalUserDto?> MeAsync(CancellationToken cancellationToken = default) =>
        GetAsync<PortalUserDto>("api/portal/v1/auth/me", cancellationToken);

    public Task<IReadOnlyList<PortalOrganizationDto>> ListOrganizationsAsync(CancellationToken cancellationToken = default) =>
        GetListAsync<PortalOrganizationDto>("api/portal/v1/organizations", cancellationToken);

    public Task<PortalOrganizationDto?> GetOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        GetAsync<PortalOrganizationDto>($"api/portal/v1/organizations/{organizationId:D}", cancellationToken);

    public Task<IReadOnlyList<PortalMemberDto>> ListMembersAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        GetListAsync<PortalMemberDto>($"api/portal/v1/organizations/{organizationId:D}/members", cancellationToken);

    public Task<PortalDashboardDto?> GetDashboardAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        GetAsync<PortalDashboardDto>($"api/portal/v1/organizations/{organizationId:D}/dashboard", cancellationToken);

    public Task<IReadOnlyList<NotificationPreferenceDto>> GetNotificationPreferencesAsync(
        CancellationToken cancellationToken = default) =>
        GetListAsync<NotificationPreferenceDto>("api/portal/v1/me/notification-preferences", cancellationToken);

    public async Task<IReadOnlyList<NotificationPreferenceDto>> UpdateNotificationPreferencesAsync(
        IReadOnlyList<NotificationPreferenceDto> updates,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<NotificationPreferenceDto>? result = await PutAsync<IReadOnlyList<NotificationPreferenceDto>>(
                "api/portal/v1/me/notification-preferences",
                updates.Select(x => new { category = x.Category, emailEnabled = x.EmailEnabled }).ToList(),
                cancellationToken)
            .ConfigureAwait(false);
        return result ?? [];
    }

    public Task<IReadOnlyList<PortalInstallationDto>> ListInstallationsAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        GetListAsync<PortalInstallationDto>($"api/portal/v1/organizations/{organizationId:D}/installations", cancellationToken);

    public Task<PortalInstallationDto?> GetInstallationAsync(
        Guid organizationId,
        Guid installationId,
        CancellationToken cancellationToken = default) =>
        GetAsync<PortalInstallationDto>(
            $"api/portal/v1/organizations/{organizationId:D}/installations/{installationId:D}",
            cancellationToken);

    public Task<PortalActivationPendingDto?> GetActivationAsync(
        string code,
        CancellationToken cancellationToken = default) =>
        GetAsync<PortalActivationPendingDto>(
            $"api/portal/v1/activation/{Uri.EscapeDataString(code)}",
            cancellationToken);

    public Task<PortalActivationConfirmResultDto?> ConfirmActivationAsync(
        string code,
        Guid organizationId,
        string? displayName = null,
        string? domain = null,
        CancellationToken cancellationToken = default) =>
        PostAsync<PortalActivationConfirmResultDto>(
            $"api/portal/v1/activation/{Uri.EscapeDataString(code)}/confirm",
            new { organizationId, displayName, domain },
            cancellationToken);

    public Task<IReadOnlyList<PortalPackageDto>> ListPackagesAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        GetListAsync<PortalPackageDto>($"api/portal/v1/organizations/{organizationId:D}/packages", cancellationToken);

    public Task<PortalPackageDto?> GetPackageAsync(
        Guid organizationId,
        string packageId,
        CancellationToken cancellationToken = default) =>
        GetAsync<PortalPackageDto>(
            $"api/portal/v1/organizations/{organizationId:D}/packages/{Uri.EscapeDataString(packageId)}",
            cancellationToken);

    public Task<IReadOnlyList<PortalPackageReleaseDto>> ListPackageReleasesAsync(
        Guid organizationId,
        string packageId,
        CancellationToken cancellationToken = default) =>
        GetListAsync<PortalPackageReleaseDto>(
            $"api/portal/v1/organizations/{organizationId:D}/packages/{Uri.EscapeDataString(packageId)}/releases",
            cancellationToken);

    public Task<PortalInstallationUpdatesDto?> GetInstallationUpdatesAsync(
        Guid organizationId,
        Guid installationId,
        CancellationToken cancellationToken = default) =>
        GetAsync<PortalInstallationUpdatesDto>(
            $"api/portal/v1/organizations/{organizationId:D}/installations/{installationId:D}/updates",
            cancellationToken);

    public Task<IReadOnlyList<PortalLicenseDto>> ListLicensesAsync(
        Guid organizationId,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        string path = $"api/portal/v1/organizations/{organizationId:D}/licenses";
        if (!string.IsNullOrWhiteSpace(status))
        {
            path += "?status=" + Uri.EscapeDataString(status);
        }

        return GetListAsync<PortalLicenseDto>(path, cancellationToken);
    }

    public Task<IReadOnlyList<PortalSupportDto>> ListSupportAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default) =>
        GetListAsync<PortalSupportDto>($"api/portal/v1/organizations/{organizationId:D}/support", cancellationToken);

    public Task<PortalSupportDto?> GetSupportAsync(
        Guid organizationId,
        Guid submissionId,
        CancellationToken cancellationToken = default) =>
        GetAsync<PortalSupportDto>(
            $"api/portal/v1/organizations/{organizationId:D}/support/{submissionId:D}",
            cancellationToken);

    public Task<PortalSupportDto?> CreateSupportAsync(
        Guid organizationId,
        CreateSupportRequest request,
        CancellationToken cancellationToken = default) =>
        PostAsync<PortalSupportDto>(
            $"api/portal/v1/organizations/{organizationId:D}/support",
            request,
            cancellationToken);

    public Task<IReadOnlyList<PortalProductDto>> ListProductsAsync(CancellationToken cancellationToken = default) =>
        GetListAsync<PortalProductDto>("api/portal/v1/products", cancellationToken);

    public Task<PortalProductDto?> GetProductAsync(Guid productId, CancellationToken cancellationToken = default) =>
        GetAsync<PortalProductDto>($"api/portal/v1/products/{productId:D}", cancellationToken);

    public Task<IReadOnlyList<PublicPricingProductDto>> GetPublicPricingAsync(CancellationToken cancellationToken = default) =>
        GetListAsync<PublicPricingProductDto>("api/public/v1/pricing", cancellationToken);

    public Task<IReadOnlyList<PortalPlanDto>> ListPlansAsync(Guid productId, CancellationToken cancellationToken = default) =>
        GetListAsync<PortalPlanDto>($"api/portal/v1/products/{productId:D}/plans", cancellationToken);

    public Task<PortalCheckoutResultDto?> CreateCheckoutAsync(
        Guid organizationId,
        Guid planId,
        Guid priceId,
        bool startTrial,
        string successUrl,
        string cancelUrl,
        CancellationToken cancellationToken = default) =>
        PostAsync<PortalCheckoutResultDto>(
            $"api/portal/v1/organizations/{organizationId:D}/checkout",
            new { planId, priceId, startTrial, successUrl, cancelUrl },
            cancellationToken);

    public async Task CompleteTestCheckoutAsync(
        Guid organizationId,
        Guid checkoutSessionId,
        CancellationToken cancellationToken = default) =>
        await PostAsync<object>(
                $"api/portal/v1/organizations/{organizationId:D}/checkout/{checkoutSessionId:D}/complete-test",
                new { },
                cancellationToken)
            .ConfigureAwait(false);

    public Task<PortalPurchasePageDto?> ListPurchasesAsync(Guid organizationId, int skip, int take,
        CancellationToken cancellationToken = default) =>
        GetAsync<PortalPurchasePageDto>($"api/portal/v1/organizations/{organizationId:D}/purchases?skip={skip}&take={take}", cancellationToken);

    public Task<PortalPurchaseDetailDto?> GetPurchaseAsync(Guid organizationId, Guid purchaseId,
        CancellationToken cancellationToken = default) =>
        GetAsync<PortalPurchaseDetailDto>($"api/portal/v1/organizations/{organizationId:D}/purchases/{purchaseId:D}", cancellationToken);

    public Task<IReadOnlyList<PortalSubscriptionDto>> ListSubscriptionsAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default) =>
        GetListAsync<PortalSubscriptionDto>(
            $"api/portal/v1/organizations/{organizationId:D}/subscriptions",
            cancellationToken);

    public Task<PortalSubscriptionDto?> GetSubscriptionAsync(
        Guid organizationId,
        Guid subscriptionId,
        CancellationToken cancellationToken = default) =>
        GetAsync<PortalSubscriptionDto>(
            $"api/portal/v1/organizations/{organizationId:D}/subscriptions/{subscriptionId:D}",
            cancellationToken);

    public Task<PortalSubscriptionDto?> CancelSubscriptionAsync(
        Guid organizationId,
        Guid subscriptionId,
        bool cancelAtPeriodEnd,
        CancellationToken cancellationToken = default) =>
        PostAsync<PortalSubscriptionDto>(
            $"api/portal/v1/organizations/{organizationId:D}/subscriptions/{subscriptionId:D}/cancel",
            new { cancelAtPeriodEnd },
            cancellationToken);

    public Task<IReadOnlyList<PortalEntitlementDto>> ListEntitlementsAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default) =>
        GetListAsync<PortalEntitlementDto>(
            $"api/portal/v1/organizations/{organizationId:D}/entitlements",
            cancellationToken);

    public Task<PortalEntitlementDto?> GetEntitlementAsync(
        Guid organizationId,
        Guid entitlementId,
        CancellationToken cancellationToken = default) =>
        GetAsync<PortalEntitlementDto>(
            $"api/portal/v1/organizations/{organizationId:D}/entitlements/{entitlementId:D}",
            cancellationToken);

    public Task<PortalEntitlementAssignmentDto?> AssignEntitlementAsync(
        Guid organizationId,
        Guid entitlementId,
        Guid installationId,
        CancellationToken cancellationToken = default) =>
        PostAsync<PortalEntitlementAssignmentDto>(
            $"api/portal/v1/organizations/{organizationId:D}/entitlements/{entitlementId:D}/assignments",
            new { installationId },
            cancellationToken);

    public async Task UnassignEntitlementAsync(
        Guid organizationId,
        Guid entitlementId,
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using HttpResponseMessage response = await _http
                .DeleteAsync(
                    $"api/portal/v1/organizations/{organizationId:D}/entitlements/{entitlementId:D}/assignments/{assignmentId:D}",
                    cancellationToken)
                .ConfigureAwait(false);
            await ReadAsync<object>(response, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw CreateUnavailableException(ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw CreateUnavailableException(ex);
        }
    }

    public Task<PortalBillingOverviewDto?> GetBillingOverviewAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default) =>
        GetAsync<PortalBillingOverviewDto>(
            $"api/portal/v1/organizations/{organizationId:D}/billing/overview",
            cancellationToken);

    public Task<IReadOnlyList<PortalInvoiceSummaryDto>> ListBillingInvoicesAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default) =>
        GetListAsync<PortalInvoiceSummaryDto>(
            $"api/portal/v1/organizations/{organizationId:D}/billing/invoices",
            cancellationToken);

    public Task<PortalInvoiceDetailDto?> GetBillingInvoiceAsync(
        Guid organizationId,
        Guid invoiceId,
        CancellationToken cancellationToken = default) =>
        GetAsync<PortalInvoiceDetailDto>(
            $"api/portal/v1/organizations/{organizationId:D}/billing/invoices/{invoiceId:D}",
            cancellationToken);

    public Task<PortalBillingAccountDto?> GetBillingAccountAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default) =>
        GetAsync<PortalBillingAccountDto>(
            $"api/portal/v1/organizations/{organizationId:D}/billing/account",
            cancellationToken);

    public Task<PortalBillingAccountDto?> UpdateBillingAccountAsync(
        Guid organizationId,
        object request,
        CancellationToken cancellationToken = default) =>
        PutAsync<PortalBillingAccountDto>(
            $"api/portal/v1/organizations/{organizationId:D}/billing/account",
            request,
            cancellationToken);

    public Task<PortalPaymentMethodSessionDto?> CreatePaymentMethodSessionAsync(
        Guid organizationId,
        string returnUrl,
        CancellationToken cancellationToken = default) =>
        PostAsync<PortalPaymentMethodSessionDto>(
            $"api/portal/v1/organizations/{organizationId:D}/billing/payment-method-session",
            new { returnUrl },
            cancellationToken);

    private async Task<T?> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await _http.GetAsync(path, cancellationToken).ConfigureAwait(false);
            return await ReadAsync<T>(response, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw CreateUnavailableException(ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw CreateUnavailableException(ex);
        }
    }

    private async Task<IReadOnlyList<T>> GetListAsync<T>(string path, CancellationToken cancellationToken)
    {
        T[]? items = await GetAsync<T[]>(path, cancellationToken).ConfigureAwait(false);
        return items ?? [];
    }

    private async Task<T?> PostAsync<T>(string path, object body, CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await _http
                .PostAsJsonAsync(path, body, _json, cancellationToken)
                .ConfigureAwait(false);
            return await ReadAsync<T>(response, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw CreateUnavailableException(ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw CreateUnavailableException(ex);
        }
    }

    private async Task<T?> PutAsync<T>(string path, object body, CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await _http
                .PutAsJsonAsync(path, body, _json, cancellationToken)
                .ConfigureAwait(false);
            return await ReadAsync<T>(response, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw CreateUnavailableException(ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw CreateUnavailableException(ex);
        }
    }

    private static PortalApiException CreateUnavailableException(Exception _) =>
        new(
            HttpStatusCode.ServiceUnavailable,
            "The UMBFY Ecosystem API is unavailable. Start UMBFY.Ecosystem.Api (http://localhost:5088) and try again.",
            "api_unavailable");

    private async Task<T?> ReadAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode is HttpStatusCode.NotFound)
        {
            return default;
        }

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            string? code = null;
            string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                using JsonDocument doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
                if (doc.RootElement.TryGetProperty("code", out JsonElement codeEl))
                {
                    code = codeEl.GetString();
                }

                if (doc.RootElement.TryGetProperty("error", out JsonElement errorEl))
                {
                    string? error = errorEl.GetString();
                    if (!string.IsNullOrWhiteSpace(error))
                    {
                        throw new PortalApiException(response.StatusCode, error, code);
                    }
                }
            }
            catch (PortalApiException)
            {
                throw;
            }
            catch (JsonException)
            {
                // fall through
            }

            throw new PortalApiException(response.StatusCode, "You do not have access to this resource.", code);
        }

        if (!response.IsSuccessStatusCode)
        {
            string error = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            string message = $"Portal API returned {(int)response.StatusCode}.";
            try
            {
                using JsonDocument doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(error) ? "{}" : error);
                if (doc.RootElement.TryGetProperty("error", out JsonElement errorEl)
                    && errorEl.GetString() is { Length: > 0 } parsed)
                {
                    message = parsed;
                }
            }
            catch (JsonException)
            {
                if (!string.IsNullOrWhiteSpace(error))
                {
                    message = error;
                }
            }

            throw new PortalApiException(response.StatusCode, message);
        }

        if (response.StatusCode == HttpStatusCode.NoContent
            || typeof(T) == typeof(object))
        {
            return default;
        }

        return await response.Content.ReadFromJsonAsync<T>(_json, cancellationToken).ConfigureAwait(false);
    }
}
