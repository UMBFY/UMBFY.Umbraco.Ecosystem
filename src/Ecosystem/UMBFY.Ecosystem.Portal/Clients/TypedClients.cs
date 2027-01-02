using UMBFY.Ecosystem.Portal.Models;

namespace UMBFY.Ecosystem.Portal.Clients;

public interface IAccountClient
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
}

public sealed class AccountClient(IPortalApiClient api) : IAccountClient
{
    public Task<RegisterResponseDto?> RegisterAsync(
        string email,
        string displayName,
        string password,
        string organizationName,
        CancellationToken cancellationToken = default) =>
        api.RegisterAsync(email, displayName, password, organizationName, cancellationToken);

    public Task<AuthResponseDto?> LoginAsync(string email, string password, CancellationToken cancellationToken = default) =>
        api.LoginAsync(email, password, cancellationToken);

    public Task VerifyEmailAsync(string email, string token, CancellationToken cancellationToken = default) =>
        api.VerifyEmailAsync(email, token, cancellationToken);

    public Task ResendVerificationAsync(string email, CancellationToken cancellationToken = default) =>
        api.ResendVerificationAsync(email, cancellationToken);

    public Task ForgotPasswordAsync(string email, CancellationToken cancellationToken = default) =>
        api.ForgotPasswordAsync(email, cancellationToken);

    public Task ResetPasswordAsync(
        string email,
        string token,
        string newPassword,
        CancellationToken cancellationToken = default) =>
        api.ResetPasswordAsync(email, token, newPassword, cancellationToken);

    public Task<AuthResponseDto?> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default) =>
        api.RefreshAsync(refreshToken, cancellationToken);

    public Task ChangePasswordAsync(
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default) =>
        api.ChangePasswordAsync(currentPassword, newPassword, cancellationToken);

    public Task<IReadOnlyList<PortalAuthSessionDto>> ListSessionsAsync(CancellationToken cancellationToken = default) =>
        api.ListSessionsAsync(cancellationToken);

    public Task RevokeSessionAsync(Guid sessionId, CancellationToken cancellationToken = default) =>
        api.RevokeSessionAsync(sessionId, cancellationToken);

    public Task RevokeOtherSessionsAsync(Guid currentSessionId, CancellationToken cancellationToken = default) =>
        api.RevokeOtherSessionsAsync(currentSessionId, cancellationToken);

    public Task LogoutAsync(Guid? currentSessionId, CancellationToken cancellationToken = default) =>
        api.LogoutAsync(currentSessionId, cancellationToken);

    public Task<PortalUserDto?> MeAsync(CancellationToken cancellationToken = default) =>
        api.MeAsync(cancellationToken);
}

public interface IOrganizationClient
{
    Task<IReadOnlyList<PortalOrganizationDto>> ListAsync(CancellationToken cancellationToken = default);

    Task<PortalOrganizationDto?> GetAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalMemberDto>> ListMembersAsync(Guid organizationId, CancellationToken cancellationToken = default);
}

public sealed class OrganizationClient(IPortalApiClient api) : IOrganizationClient
{
    public Task<IReadOnlyList<PortalOrganizationDto>> ListAsync(CancellationToken cancellationToken = default) =>
        api.ListOrganizationsAsync(cancellationToken);

    public Task<PortalOrganizationDto?> GetAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        api.GetOrganizationAsync(organizationId, cancellationToken);

    public Task<IReadOnlyList<PortalMemberDto>> ListMembersAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        api.ListMembersAsync(organizationId, cancellationToken);
}

public interface IDashboardClient
{
    Task<PortalDashboardDto?> GetAsync(Guid organizationId, CancellationToken cancellationToken = default);
}

public sealed class DashboardClient(IPortalApiClient api) : IDashboardClient
{
    public Task<PortalDashboardDto?> GetAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        api.GetDashboardAsync(organizationId, cancellationToken);
}

public interface IInstallationClient
{
    Task<IReadOnlyList<PortalInstallationDto>> ListAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<PortalInstallationDto?> GetAsync(Guid organizationId, Guid installationId, CancellationToken cancellationToken = default);

    Task<PortalInstallationUpdatesDto?> GetUpdatesAsync(
        Guid organizationId,
        Guid installationId,
        CancellationToken cancellationToken = default);

    Task<PortalActivationPendingDto?> GetActivationAsync(string code, CancellationToken cancellationToken = default);

    Task<PortalActivationConfirmResultDto?> ConfirmActivationAsync(
        string code,
        Guid organizationId,
        string? displayName = null,
        string? domain = null,
        CancellationToken cancellationToken = default);
}

public sealed class InstallationClient(IPortalApiClient api) : IInstallationClient
{
    public Task<IReadOnlyList<PortalInstallationDto>> ListAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        api.ListInstallationsAsync(organizationId, cancellationToken);

    public Task<PortalInstallationDto?> GetAsync(
        Guid organizationId,
        Guid installationId,
        CancellationToken cancellationToken = default) =>
        api.GetInstallationAsync(organizationId, installationId, cancellationToken);

    public Task<PortalInstallationUpdatesDto?> GetUpdatesAsync(
        Guid organizationId,
        Guid installationId,
        CancellationToken cancellationToken = default) =>
        api.GetInstallationUpdatesAsync(organizationId, installationId, cancellationToken);

    public Task<PortalActivationPendingDto?> GetActivationAsync(string code, CancellationToken cancellationToken = default) =>
        api.GetActivationAsync(code, cancellationToken);

    public Task<PortalActivationConfirmResultDto?> ConfirmActivationAsync(
        string code,
        Guid organizationId,
        string? displayName = null,
        string? domain = null,
        CancellationToken cancellationToken = default) =>
        api.ConfirmActivationAsync(code, organizationId, displayName, domain, cancellationToken);
}

public interface IPackageClient
{
    Task<IReadOnlyList<PortalPackageDto>> ListAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<PortalPackageDto?> GetAsync(Guid organizationId, string packageId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalPackageReleaseDto>> ListReleasesAsync(
        Guid organizationId,
        string packageId,
        CancellationToken cancellationToken = default);
}

public sealed class PackageClient(IPortalApiClient api) : IPackageClient
{
    public Task<IReadOnlyList<PortalPackageDto>> ListAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        api.ListPackagesAsync(organizationId, cancellationToken);

    public Task<PortalPackageDto?> GetAsync(
        Guid organizationId,
        string packageId,
        CancellationToken cancellationToken = default) =>
        api.GetPackageAsync(organizationId, packageId, cancellationToken);

    public Task<IReadOnlyList<PortalPackageReleaseDto>> ListReleasesAsync(
        Guid organizationId,
        string packageId,
        CancellationToken cancellationToken = default) =>
        api.ListPackageReleasesAsync(organizationId, packageId, cancellationToken);
}

public interface ILicenseClient
{
    Task<IReadOnlyList<PortalLicenseDto>> ListAsync(Guid organizationId, string? status = null, CancellationToken cancellationToken = default);
}

public sealed class LicenseClient(IPortalApiClient api) : ILicenseClient
{
    public Task<IReadOnlyList<PortalLicenseDto>> ListAsync(
        Guid organizationId,
        string? status = null,
        CancellationToken cancellationToken = default) =>
        api.ListLicensesAsync(organizationId, status, cancellationToken);
}

public interface ISupportClient
{
    Task<IReadOnlyList<PortalSupportDto>> ListAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<PortalSupportDto?> GetAsync(Guid organizationId, Guid submissionId, CancellationToken cancellationToken = default);

    Task<PortalSupportDto?> CreateAsync(Guid organizationId, CreateSupportRequest request, CancellationToken cancellationToken = default);
}

public sealed class SupportClient(IPortalApiClient api) : ISupportClient
{
    public Task<IReadOnlyList<PortalSupportDto>> ListAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default) =>
        api.ListSupportAsync(organizationId, cancellationToken);

    public Task<PortalSupportDto?> GetAsync(
        Guid organizationId,
        Guid submissionId,
        CancellationToken cancellationToken = default) =>
        api.GetSupportAsync(organizationId, submissionId, cancellationToken);

    public Task<PortalSupportDto?> CreateAsync(
        Guid organizationId,
        CreateSupportRequest request,
        CancellationToken cancellationToken = default) =>
        api.CreateSupportAsync(organizationId, request, cancellationToken);
}

public interface ICatalogClient
{
    Task<IReadOnlyList<PortalProductDto>> ListProductsAsync(CancellationToken cancellationToken = default);

    Task<PortalProductDto?> GetProductAsync(Guid productId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalPlanDto>> ListPlansAsync(Guid productId, CancellationToken cancellationToken = default);

    /// <summary>Every active product with its active plans, as the public pricing page shows them (no sign-in).</summary>
    Task<IReadOnlyList<PublicPricingProductDto>> GetPublicPricingAsync(CancellationToken cancellationToken = default);
}

public sealed class CatalogClient(IPortalApiClient api) : ICatalogClient
{
    public Task<IReadOnlyList<PortalProductDto>> ListProductsAsync(CancellationToken cancellationToken = default) =>
        api.ListProductsAsync(cancellationToken);

    public Task<PortalProductDto?> GetProductAsync(Guid productId, CancellationToken cancellationToken = default) =>
        api.GetProductAsync(productId, cancellationToken);

    public Task<IReadOnlyList<PortalPlanDto>> ListPlansAsync(Guid productId, CancellationToken cancellationToken = default) =>
        api.ListPlansAsync(productId, cancellationToken);

    public Task<IReadOnlyList<PublicPricingProductDto>> GetPublicPricingAsync(CancellationToken cancellationToken = default) =>
        api.GetPublicPricingAsync(cancellationToken);
}

public interface ICommerceClient
{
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
}

public sealed class CommerceClient(IPortalApiClient api) : ICommerceClient
{
    public Task<PortalCheckoutResultDto?> CreateCheckoutAsync(
        Guid organizationId,
        Guid planId,
        Guid priceId,
        bool startTrial,
        string successUrl,
        string cancelUrl,
        CancellationToken cancellationToken = default) =>
        api.CreateCheckoutAsync(organizationId, planId, priceId, startTrial, successUrl, cancelUrl, cancellationToken);

    public Task CompleteTestCheckoutAsync(
        Guid organizationId,
        Guid checkoutSessionId,
        CancellationToken cancellationToken = default) =>
        api.CompleteTestCheckoutAsync(organizationId, checkoutSessionId, cancellationToken);

    public Task<PortalPurchasePageDto?> ListPurchasesAsync(Guid organizationId, int skip, int take,
        CancellationToken cancellationToken = default) =>
        api.ListPurchasesAsync(organizationId, skip, take, cancellationToken);

    public Task<PortalPurchaseDetailDto?> GetPurchaseAsync(Guid organizationId, Guid purchaseId,
        CancellationToken cancellationToken = default) =>
        api.GetPurchaseAsync(organizationId, purchaseId, cancellationToken);

    public Task<IReadOnlyList<PortalSubscriptionDto>> ListSubscriptionsAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default) =>
        api.ListSubscriptionsAsync(organizationId, cancellationToken);

    public Task<PortalSubscriptionDto?> GetSubscriptionAsync(
        Guid organizationId,
        Guid subscriptionId,
        CancellationToken cancellationToken = default) =>
        api.GetSubscriptionAsync(organizationId, subscriptionId, cancellationToken);

    public Task<PortalSubscriptionDto?> CancelSubscriptionAsync(
        Guid organizationId,
        Guid subscriptionId,
        bool cancelAtPeriodEnd,
        CancellationToken cancellationToken = default) =>
        api.CancelSubscriptionAsync(organizationId, subscriptionId, cancelAtPeriodEnd, cancellationToken);

    public Task<IReadOnlyList<PortalEntitlementDto>> ListEntitlementsAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default) =>
        api.ListEntitlementsAsync(organizationId, cancellationToken);

    public Task<PortalEntitlementDto?> GetEntitlementAsync(
        Guid organizationId,
        Guid entitlementId,
        CancellationToken cancellationToken = default) =>
        api.GetEntitlementAsync(organizationId, entitlementId, cancellationToken);

    public Task<PortalEntitlementAssignmentDto?> AssignEntitlementAsync(
        Guid organizationId,
        Guid entitlementId,
        Guid installationId,
        CancellationToken cancellationToken = default) =>
        api.AssignEntitlementAsync(organizationId, entitlementId, installationId, cancellationToken);

    public Task UnassignEntitlementAsync(
        Guid organizationId,
        Guid entitlementId,
        Guid assignmentId,
        CancellationToken cancellationToken = default) =>
        api.UnassignEntitlementAsync(organizationId, entitlementId, assignmentId, cancellationToken);
}

public interface IBillingClient
{
    Task<PortalBillingOverviewDto?> GetOverviewAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalInvoiceSummaryDto>> ListInvoicesAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<PortalInvoiceDetailDto?> GetInvoiceAsync(Guid organizationId, Guid invoiceId, CancellationToken cancellationToken = default);

    Task<PortalBillingAccountDto?> GetAccountAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<PortalBillingAccountDto?> UpdateAccountAsync(Guid organizationId, object request, CancellationToken cancellationToken = default);

    Task<PortalPaymentMethodSessionDto?> CreatePaymentMethodSessionAsync(
        Guid organizationId,
        string returnUrl,
        CancellationToken cancellationToken = default);
}

public sealed class BillingClient(IPortalApiClient api) : IBillingClient
{
    public Task<PortalBillingOverviewDto?> GetOverviewAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        api.GetBillingOverviewAsync(organizationId, cancellationToken);

    public Task<IReadOnlyList<PortalInvoiceSummaryDto>> ListInvoicesAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        api.ListBillingInvoicesAsync(organizationId, cancellationToken);

    public Task<PortalInvoiceDetailDto?> GetInvoiceAsync(Guid organizationId, Guid invoiceId, CancellationToken cancellationToken = default) =>
        api.GetBillingInvoiceAsync(organizationId, invoiceId, cancellationToken);

    public Task<PortalBillingAccountDto?> GetAccountAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        api.GetBillingAccountAsync(organizationId, cancellationToken);

    public Task<PortalBillingAccountDto?> UpdateAccountAsync(Guid organizationId, object request, CancellationToken cancellationToken = default) =>
        api.UpdateBillingAccountAsync(organizationId, request, cancellationToken);

    public Task<PortalPaymentMethodSessionDto?> CreatePaymentMethodSessionAsync(
        Guid organizationId,
        string returnUrl,
        CancellationToken cancellationToken = default) =>
        api.CreatePaymentMethodSessionAsync(organizationId, returnUrl, cancellationToken);
}
