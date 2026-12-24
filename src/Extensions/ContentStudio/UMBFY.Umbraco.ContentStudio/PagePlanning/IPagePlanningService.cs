using UMBFY.Umbraco.ContentStudio.Jobs;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.PagePlanning;

public interface IPagePlanningService
{
    PagePlanCapabilitiesView GetCapabilities();

    Task<GenerationJobEstimate> EstimateAsync(
        PagePlanEstimateRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<GenerationJobView> StartAsync(
        PagePlanSubmitRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<GenerationJobView?> GetJobAsync(
        Guid jobId,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<GenerationJobView> CancelJobAsync(
        Guid jobId,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<PagePlanView?> GetPlanAsync(
        Guid proposalId,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<PagePlanView> ValidateEditAsync(
        PagePlanEditRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<PagePlanView> ApproveAsync(
        Guid proposalId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default);
}
