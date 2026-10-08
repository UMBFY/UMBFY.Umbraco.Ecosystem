using UMBFY.Umbraco.EnvironmentManager.Domain.Bootstrap;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IEnvironmentBootstrapService
{
    Task<BootstrapPreview> PreviewAsync(
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        string actor,
        CancellationToken cancellationToken = default);

    Task<PromotionPlan> GenerateBootstrapPlanAsync(
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        string actor,
        CancellationToken cancellationToken = default);
}
