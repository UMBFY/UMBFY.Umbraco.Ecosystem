using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Proposals;

public interface IProposalService
{
    Task<ProposalView?> GetAuthorizedAsync(Guid id, IUser user, CancellationToken cancellationToken = default);

    Task<ProposalListView> ListAuthorizedAsync(
        IUser user,
        Guid? siteRootKey,
        Guid? contentKey,
        string? state,
        int skip,
        int take,
        CancellationToken cancellationToken = default,
        string? culture = null,
        bool? cultureScoped = null);

    Task<ProposalView> AcceptItemAsync(
        Guid proposalId,
        Guid itemId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<ProposalView> RejectItemAsync(
        Guid proposalId,
        Guid itemId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<ProposalView> ClearItemDecisionAsync(
        Guid proposalId,
        Guid itemId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<ProposalView> AcceptAllEligibleAsync(
        Guid proposalId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<ProposalView> RejectProposalAsync(
        Guid proposalId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Re-checks content version / schema fingerprint / mapping revision and marks the proposal Stale when mismatched.
    /// Returns the (possibly updated) authorised view.
    /// </summary>
    Task<ProposalView?> RefreshStaleStateAsync(
        Guid proposalId,
        IUser user,
        CancellationToken cancellationToken = default);
}
