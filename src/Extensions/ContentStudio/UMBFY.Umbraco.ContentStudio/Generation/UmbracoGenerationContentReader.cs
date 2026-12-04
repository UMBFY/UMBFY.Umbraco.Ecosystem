using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentStudio.Generation;

/// <summary>
/// Reads draft content through Umbraco's content service. Never writes. Document types listed in
/// <see cref="IGenerationExclusionPolicy"/> return an excluded snapshot with no property values.
/// </summary>
public sealed class UmbracoGenerationContentReader : IGenerationContentReader
{
    private readonly IContentService _contentService;
    private readonly IGenerationExclusionPolicy _exclusions;

    public UmbracoGenerationContentReader(IContentService contentService, IGenerationExclusionPolicy exclusions)
    {
        _contentService = contentService ?? throw new ArgumentNullException(nameof(contentService));
        _exclusions = exclusions ?? throw new ArgumentNullException(nameof(exclusions));
    }

    public Task<GenerationContentSnapshot?> GetAsync(
        Guid contentKey,
        string? culture,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IContent? content = _contentService.GetById(contentKey);
        if (content is null)
            return Task.FromResult<GenerationContentSnapshot?>(null);

        string alias = content.ContentType.Alias;
        Guid typeKey = content.ContentType.Key;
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
