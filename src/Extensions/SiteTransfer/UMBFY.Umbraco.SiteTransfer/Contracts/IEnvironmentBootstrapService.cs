using UMBFY.Umbraco.SiteTransfer.Domain.Bootstrap;
using UMBFY.Umbraco.SiteTransfer.Domain.Planning;

namespace UMBFY.Umbraco.SiteTransfer.Contracts;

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
