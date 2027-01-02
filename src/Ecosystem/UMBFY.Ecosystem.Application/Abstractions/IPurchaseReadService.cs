using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IPurchaseReadService
{
    Task<PurchasePageDto?> ListByOrganizationAsync(Guid userId, Guid organizationId,
        int skip, int take, CancellationToken cancellationToken = default);

    Task<PurchaseDetailDto?> GetByOrganizationAsync(Guid userId, Guid organizationId,
        Guid purchaseId, CancellationToken cancellationToken = default);

    Task<PurchasePageDto> ListForFinanceAsync(int skip, int take, CancellationToken cancellationToken = default);

    Task<AdminPurchaseDetailDto?> GetForFinanceAsync(Guid purchaseId, CancellationToken cancellationToken = default);
}
