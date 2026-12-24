using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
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

    /// <summary>
    /// The approved plan with everything a section-writing job must freeze. Repeats the permission, schema, connection
    /// and business-knowledge checks of an approval, because time may have passed since then.
    /// </summary>
    Task<ApprovedPagePlan> GetApprovedPlanAsync(
        Guid proposalId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default);
}

public sealed record ApprovedPagePlan(
    PagePlanDocument Plan,
    PagePlanJobContext Context,
    AiConnectionDto Connection);
