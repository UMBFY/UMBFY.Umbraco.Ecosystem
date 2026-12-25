using UMBFY.Umbraco.ContentStudio.Jobs;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public interface IBusinessDiscoveryService
{
    IReadOnlyList<string> ListScopes();

    Task<BusinessDiscoveryPreflightResult> PreflightAsync(
        Guid profileId,
        BusinessDiscoveryPreflightRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<GenerationJobView> StartAsync(
        Guid profileId,
        BusinessDiscoveryStartRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<GenerationJobView?> GetJobAsync(
        Guid profileId,
        Guid jobId,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<GenerationJobView> CancelJobAsync(
        Guid profileId,
        Guid jobId,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<BusinessDiscoveryProposalListView> ListProposalsAsync(
        Guid profileId,
        string? state,
        int skip,
        int take,
        IUser user,
        CancellationToken cancellationToken = default,
        Guid? siteRootKey = null,
        string? culture = null,
        bool? cultureScoped = null);

    Task<BusinessDiscoveryProposalView?> GetProposalAsync(
        Guid profileId,
        Guid proposalId,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<BusinessDiscoveryProposalView> ApplyDecisionsAsync(
        Guid profileId,
        Guid proposalId,
        BusinessDiscoveryDecisionRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<BusinessDiscoveryProposalView> ApplyAcceptedAsync(
        Guid profileId,
        Guid proposalId,
        BusinessDiscoveryApplyRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<BusinessDiscoveryProposalView> ReconcileApplyAsync(
        Guid profileId,
        Guid proposalId,
        int expectedProposalRevision,
        IUser user,
        CancellationToken cancellationToken = default);
}