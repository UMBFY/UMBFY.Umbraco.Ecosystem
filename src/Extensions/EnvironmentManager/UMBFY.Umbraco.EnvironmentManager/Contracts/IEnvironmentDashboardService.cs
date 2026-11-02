using UMBFY.Umbraco.EnvironmentManager.Domain.Dashboard;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IEnvironmentDashboardService
{
    Task<DashboardSummary> GetSummaryAsync(CancellationToken cancellationToken = default);
}
