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
        CancellationToken cancellationToken = default);
}
