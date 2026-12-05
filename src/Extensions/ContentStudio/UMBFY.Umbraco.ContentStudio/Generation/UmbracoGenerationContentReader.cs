using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using UMBFY.Umbraco.ContentStudio.Inventory;

namespace UMBFY.Umbraco.ContentStudio.Generation;

/// <summary>
/// Reads content through Umbraco's content service (draft values when present). Never writes. Document types listed in
/// <see cref="IGenerationExclusionPolicy"/> return an excluded snapshot with no property values.
/// <see cref="GenerationContentSnapshot.IsPublished"/> reflects native publication state for callers that must
/// distinguish published versus explicitly authorized draft selection.
/// </summary>
public sealed class UmbracoGenerationContentReader : IGenerationContentReader
{
    private readonly IContentService _contentService;
    private readonly IIdKeyMap _idKeys;
    private readonly IGenerationExclusionPolicy _exclusions;
    private readonly ContentPublicationState _publication;

    public UmbracoGenerationContentReader(
        IContentService contentService,
        IIdKeyMap idKeys,
        IGenerationExclusionPolicy exclusions,
        ContentPublicationState publication)
    {
        _contentService = contentService ?? throw new ArgumentNullException(nameof(contentService));
        _idKeys = idKeys ?? throw new ArgumentNullException(nameof(idKeys));
        _exclusions = exclusions ?? throw new ArgumentNullException(nameof(exclusions));
        _publication = publication ?? throw new ArgumentNullException(nameof(publication));
    }

    public Task<GenerationContentSnapshot?> GetAsync(
        Guid contentKey,
        string? culture,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // IContentService.GetById(Guid) moved off the concrete interface in Umbraco 18 — map key → id
        // (same pattern as inventory/health and Starter Kit) so 17 and 18 both work.
        Attempt<int> id = _idKeys.GetIdForKey(contentKey, UmbracoObjectTypes.Document);
        IContent? content = id.Success ? _contentService.GetById(id.Result) : null;
        if (content is null)
            return Task.FromResult<GenerationContentSnapshot?>(null);

        string alias = content.ContentType.Alias;
        Guid typeKey = content.ContentType.Key;
        bool published = _publication.IsPublished(content);
        if (_exclusions.IsExcluded(typeKey, alias))
        {
            return Task.FromResult<GenerationContentSnapshot?>(new GenerationContentSnapshot
            {
                ContentKey = content.Key,
                ContentTypeKey = typeKey,
                ContentTypeAlias = alias,
                ContentVersionId = content.VersionId.ToString(),
                UpdateUtc = content.UpdateDate,
                IsExcluded = true,
                ExclusionReason = "Document type is excluded from AI generation context.",
                IsPublished = published,
                PropertyValues = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase),
            });
        }

        string? cultureOrNull = string.IsNullOrWhiteSpace(culture) ? null : culture.Trim();
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (IProperty property in content.Properties)
        {
            object? raw = cultureOrNull is null
                ? property.GetValue()
                : property.GetValue(cultureOrNull);
            values[property.Alias] = raw?.ToString();
        }

        return Task.FromResult<GenerationContentSnapshot?>(new GenerationContentSnapshot
        {
            ContentKey = content.Key,
            ContentTypeKey = typeKey,
            ContentTypeAlias = alias,
            ContentVersionId = content.VersionId.ToString(),
            UpdateUtc = content.UpdateDate,
            IsExcluded = false,
            IsPublished = published,
            PropertyValues = values,
        });
    }
}

/// <summary>Optional document-type exclusion list for generation context assembly.</summary>
public interface IGenerationExclusionPolicy
{
    bool IsExcluded(Guid contentTypeKey, string contentTypeAlias);
}

/// <summary>Default: nothing excluded. Deployments may replace this registration.</summary>
public sealed class NullGenerationExclusionPolicy : IGenerationExclusionPolicy
{
    public bool IsExcluded(Guid contentTypeKey, string contentTypeAlias) => false;
}
