using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.PageContent;

/// <summary>The site's pages as targets for a link, limited to what one user may see.</summary>
public interface IPageLinkLibrary
{
    /// <summary>Published pages of this website whose name shares words with <paramref name="words"/>; best first.</summary>
    Task<IReadOnlyList<PageLinkSuggestion>> SuggestAsync(
        IUser user,
        PageContentLink link,
        Guid siteRootKey,
        string? culture,
        IReadOnlyList<string> words,
        CancellationToken cancellationToken = default);

    /// <summary>The choice as it can be stored, or null when the target is missing, not visible to the user or not accepted by the field.</summary>
    Task<PageLinkValue?> ResolveAsync(
        IUser user,
        PageContentLink link,
        PageContentLinkChoice choice,
        string? culture,
        CancellationToken cancellationToken = default);
}
