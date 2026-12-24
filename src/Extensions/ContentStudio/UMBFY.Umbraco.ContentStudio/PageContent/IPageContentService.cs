using UMBFY.Umbraco.ContentStudio.Jobs;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.PageContent;

/// <summary>Writes the text of an approved page plan and creates the reviewed result as an unpublished page.</summary>
public interface IPageContentService
{
    Task<GenerationJobEstimate> EstimateAsync(PageContentRequest request, IUser user, CancellationToken cancellationToken = default);

    Task<GenerationJobView> StartAsync(PageContentStartRequest request, IUser user, CancellationToken cancellationToken = default);

    Task<PageContentView?> GetAsync(Guid proposalId, IUser user, CancellationToken cancellationToken = default);

    Task<PageContentView> CreateDraftAsync(
        Guid proposalId,
        PageContentCreateDraftRequest request,
        IUser user,
        CancellationToken cancellationToken = default);
}
