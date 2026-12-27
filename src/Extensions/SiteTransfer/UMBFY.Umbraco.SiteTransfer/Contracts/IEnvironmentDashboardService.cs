using UMBFY.Umbraco.SiteTransfer.Domain.Dashboard;

namespace UMBFY.Umbraco.SiteTransfer.Contracts;

public interface IEnvironmentDashboardService
{
    Task<DashboardSummary> GetSummaryAsync(CancellationToken cancellationToken = default);
}
