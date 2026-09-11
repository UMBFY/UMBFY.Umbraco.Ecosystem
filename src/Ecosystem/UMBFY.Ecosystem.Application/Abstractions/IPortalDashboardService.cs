using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IPortalDashboardService
{
    Task<PortalDashboardDto?> GetDashboardAsync(Guid userId, Guid organizationId, CancellationToken cancellationToken = default);
}
