using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IAdminCatalogManagementService
{
    /// <summary>
    /// Packages the platform knows about, so a product's package id is chosen from what exists
    /// rather than typed. A typo here produces a product no installation will ever match.
    /// </summary>
    Task<IReadOnlyList<AdminCatalogPackageDto>> ListCatalogPackagesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminProductSummaryDto>> ListProductsAsync(CancellationToken cancellationToken = default);

    Task<AdminProductDetailDto?> GetProductAsync(Guid productId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates an active product, an active plan and, unless the plan is invoiced or internal, a
    /// draft price, in one unit of work.
    /// </summary>
    Task<AdminQuickSetupResultDto> QuickSetupProductAsync(
        Guid operatorId,
        string operatorEmail,
        AdminQuickSetupProductRequest request,
        CancellationToken cancellationToken = default);

    Task<AdminProductDetailDto> CreateProductAsync(
        Guid operatorId,
        string operatorEmail,
        CreateAdminProductRequest request,
        CancellationToken cancellationToken = default);

    Task<AdminProductDetailDto> UpdateProductAsync(
        Guid operatorId,
        string operatorEmail,
        Guid productId,
        UpdateAdminProductRequest request,
        CancellationToken cancellationToken = default);

    Task ActivateProductAsync(
        Guid operatorId,
        string operatorEmail,
        Guid productId,
        CancellationToken cancellationToken = default);

    Task RetireProductAsync(
        Guid operatorId,
        string operatorEmail,
        Guid productId,
        CancellationToken cancellationToken = default);

    Task<AdminPlanDetailDto?> GetPlanAsync(Guid planId, CancellationToken cancellationToken = default);

    Task<AdminPlanDetailDto> CreatePlanAsync(
        Guid operatorId,
        string operatorEmail,
        Guid productId,
        CreateAdminPlanRequest request,
        CancellationToken cancellationToken = default);

    Task<AdminPlanDetailDto> UpdatePlanAsync(
        Guid operatorId,
        string operatorEmail,
        Guid planId,
        UpdateAdminPlanRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Sets which package features the plan includes (or that it licenses the whole package).</summary>
    Task<AdminPlanDetailDto> UpdatePlanCapabilitiesAsync(
        Guid operatorId,
        string operatorEmail,
        Guid planId,
        UpdateAdminPlanCapabilitiesRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Sets the lifetime totals a website gets on this plan.</summary>
    Task<AdminPlanDetailDto> UpdatePlanAllowancesAsync(
        Guid operatorId,
        string operatorEmail,
        Guid planId,
        UpdateAdminPlanAllowancesRequest request,
        CancellationToken cancellationToken = default);

    Task ActivatePlanAsync(
        Guid operatorId,
        string operatorEmail,
        Guid planId,
        CancellationToken cancellationToken = default);

    Task RetirePlanAsync(
        Guid operatorId,
        string operatorEmail,
        Guid planId,
        CancellationToken cancellationToken = default);

    Task<AdminPriceSummaryDto> CreatePriceAsync(
        Guid operatorId,
        string operatorEmail,
        Guid planId,
        CreateAdminPriceRequest request,
        CancellationToken cancellationToken = default);

    Task<AdminPriceSummaryDto> PublishPriceAsync(
        Guid operatorId,
        string operatorEmail,
        Guid priceId,
        CancellationToken cancellationToken = default);

    Task RetirePriceAsync(
        Guid operatorId,
        string operatorEmail,
        Guid priceId,
        CancellationToken cancellationToken = default);

    Task<AdminPriceSummaryDto> SyncPriceAsync(
        Guid operatorId,
        string operatorEmail,
        Guid priceId,
        CancellationToken cancellationToken = default);

    Task<AdminPaymentProviderStatusDto> GetPaymentProviderStatusAsync(
        string provider,
        CancellationToken cancellationToken = default);

    Task<AdminPaymentProviderTestResultDto> TestPaymentProviderAsync(
        Guid operatorId,
        string operatorEmail,
        string provider,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminPaymentEventDto>> ListPaymentEventsAsync(
        int take = 50,
        CancellationToken cancellationToken = default);
}
