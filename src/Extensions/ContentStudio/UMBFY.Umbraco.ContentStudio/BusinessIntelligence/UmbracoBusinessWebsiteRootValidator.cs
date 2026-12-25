using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentStudio.BusinessIntelligence;

public sealed class UmbracoBusinessWebsiteRootValidator : IBusinessWebsiteRootValidator
{
    private readonly IContentService _content;
    private readonly IIdKeyMap _idKeys;

    public UmbracoBusinessWebsiteRootValidator(IContentService content, IIdKeyMap idKeys)
    {
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _idKeys = idKeys ?? throw new ArgumentNullException(nameof(idKeys));
    }

    public Task EnsureWebsiteRootAsync(Guid siteRootKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (siteRootKey == Guid.Empty)
            throw new BusinessProfileValidationException("siteRootKey is required.");

        Attempt<int> id = _idKeys.GetIdForKey(siteRootKey, UmbracoObjectTypes.Document);
        if (!id.Success)
            throw new BusinessProfileValidationException("siteRootKey does not identify a content document.");

        IContent? content = _content.GetById(id.Result);
        if (content is null)
            throw new BusinessProfileValidationException("siteRootKey does not identify a content document.");

        // Website roots sit directly under the content tree root (-1). Nested pages are rejected.
        if (content.ParentId != Constants.System.Root)
            throw new BusinessProfileValidationException("siteRootKey must identify a website root document.");

        return Task.CompletedTask;
    }
}
