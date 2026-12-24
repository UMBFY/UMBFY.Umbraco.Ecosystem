using UMBFY.Umbraco.ContentStudio.Jobs;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.PageContent;

/// <summary>Writes the text of an approved page plan and creates the reviewed result as an unpublished page.</summary>
public interface IPageContentService
{
    Task<GenerationJobEstimate> EstimateAsync(PageContentRequest request, IUser user, CancellationToken cancellationToken = default);

    Task<GenerationJobView> StartAsync(PageContentStartRequest request, IUser user, CancellationToken cancellationToken = default);

    Task<PageContentView?> GetAsync(Guid proposalId, IUser user, CancellationToken cancellationToken = default);

    /// <summary>
    /// Queues a rewrite of one section. The result is a new proposal that replaces this one; if the job fails, this one
    /// stays as it is.
    /// </summary>
    Task<GenerationJobView> RewriteSectionAsync(
        Guid proposalId,
        string sectionId,
        PageContentRewriteRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Every place for a picture, with an idea for it and matching pictures the user may see. Null when the content does
    /// not exist for this user.
    /// </summary>
    Task<IReadOnlyList<PagePictureSlot>?> GetPicturesAsync(Guid proposalId, IUser user, CancellationToken cancellationToken = default);

    /// <summary>
    /// Every place for a link, with words for it and pages of this website that may fit. Null when the content does not
    /// exist for this user.
    /// </summary>
    Task<IReadOnlyList<PageLinkSlot>?> GetLinksAsync(Guid proposalId, IUser user, CancellationToken cancellationToken = default);

    Task<PageContentView> CreateDraftAsync(
        Guid proposalId,
        PageContentCreateDraftRequest request,
        IUser user,
        CancellationToken cancellationToken = default);
}
