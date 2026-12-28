using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Persistence;

namespace UMBFY.Umbraco.ContentStudio.BusinessIntelligence;

public sealed class UmbracoBusinessKnowledgeContentValidator : IBusinessKnowledgeContentValidator
{
    private readonly IContentService _content;
    private readonly IIdKeyMap _idKeys;
    private readonly IContentStudioAccessService _access;

    public UmbracoBusinessKnowledgeContentValidator(
        IContentService content,
        IIdKeyMap idKeys,
        IContentStudioAccessService access)
    {
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _idKeys = idKeys ?? throw new ArgumentNullException(nameof(idKeys));
        _access = access ?? throw new ArgumentNullException(nameof(access));
    }

    public async Task EnsureContentScopedToSiteAsync(
        IUser user,
        Guid contentKey,
        Guid siteRootKey,
        string culture,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        cancellationToken.ThrowIfCancellationRequested();

        if (contentKey == Guid.Empty)
            throw new BusinessProfileValidationException("contentKey is required.");
        if (siteRootKey == Guid.Empty)
            throw new BusinessProfileValidationException("siteRootKey is required.");

        Attempt<int> contentId = _idKeys.GetIdForKey(contentKey, UmbracoObjectTypes.Document);
        if (!contentId.Success)
            throw new BusinessProfileValidationException("contentKey does not identify a content document.");

        IContent? node = _content.GetById(contentId.Result);
        if (node is null || node.Trashed)
            throw new BusinessProfileValidationException("contentKey does not identify a content document.");

        if (!await _access.CanBrowseAsync(user, contentKey, cancellationToken).ConfigureAwait(false))
            throw new BusinessProfileForbiddenException("Browse permission is required on the knowledge content node.");

        Attempt<int> rootId = _idKeys.GetIdForKey(siteRootKey, UmbracoObjectTypes.Document);
        if (!rootId.Success)
            throw new BusinessProfileValidationException("siteRootKey does not identify a content document.");

        IContent? root = _content.GetById(rootId.Result);
        if (root is null || root.Trashed)
            throw new BusinessProfileValidationException("siteRootKey does not identify a content document.");

        // Belonging: same node as the root, or a descendant whose Path is under the root path.
        if (node.Id != root.Id)
        {
            string rootPath = root.Path ?? string.Empty;
            string nodePath = node.Path ?? string.Empty;
            if (string.IsNullOrEmpty(rootPath)
                || string.IsNullOrEmpty(nodePath)
                || !(nodePath == rootPath
                     || nodePath.StartsWith(rootPath + ",", StringComparison.Ordinal)))
            {
                throw new BusinessProfileForbiddenException(
                    "Knowledge content must belong to the declared website root.");
            }
        }

        if (!string.IsNullOrEmpty(culture)
            && !string.Equals(culture, ContentStudioPersistenceConstants.AllCulturesSentinel, StringComparison.Ordinal))
        {
            ICollection<string> available = node.AvailableCultures?.ToArray() ?? [];
            // Culture-variant content must expose the culture; invariant content (empty AvailableCultures)
            // accepts any normalized culture at the knowledge-registration layer.
            if (available.Count > 0
                && !available.Contains(culture, StringComparer.OrdinalIgnoreCase))
            {
                throw new BusinessProfileValidationException(
                    $"Culture '{culture}' is not available on the knowledge content node.");
            }
        }
    }
}
