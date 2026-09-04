using System.Collections.Immutable;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentGuard.WhereUsed;

/// <summary>
/// Batch source metadata resolver using U17/U18-safe key lookups.
/// </summary>
public sealed class WhereUsedSourceResolver : IWhereUsedSourceResolver
{
    private readonly IContentService _contentService;
    private readonly IMediaService _mediaService;
    private readonly IContentTypeService _contentTypeService;
    private readonly IMediaTypeService _mediaTypeService;

    public WhereUsedSourceResolver(
        IContentService contentService,
        IMediaService mediaService,
        IContentTypeService contentTypeService,
        IMediaTypeService mediaTypeService)
    {
        _contentService = contentService;
        _mediaService = mediaService;
        _contentTypeService = contentTypeService;
        _mediaTypeService = mediaTypeService;
    }

    public Task<IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>> ResolveAsync(
        IReadOnlyCollection<Guid> sourceKeys,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (sourceKeys.Count == 0)
            return Task.FromResult<IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>>(
                new Dictionary<Guid, WhereUsedSourceMetadata>());

        var keys = sourceKeys.Distinct().ToArray();
        var contentItems = UmbracoEntityKeyLookup.GetContentByKeys(_contentService, keys)
            .ToDictionary(c => c.Key);
        var remaining = keys.Where(k => !contentItems.ContainsKey(k)).ToArray();
        var mediaItems = remaining.Length == 0
            ? new Dictionary<Guid, IMedia>()
            : UmbracoEntityKeyLookup.GetMediaByKeys(_mediaService, remaining)
                .ToDictionary(m => m.Key);

        var contentTypeCache = new Dictionary<int, IContentType>();
        var mediaTypeCache = new Dictionary<int, IMediaType>();

        var result = new Dictionary<Guid, WhereUsedSourceMetadata>(keys.Length);
        foreach (var key in keys)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (contentItems.TryGetValue(key, out var content))
            {
                var contentType = GetContentType(content.ContentTypeId, contentTypeCache);
                var variesByCulture = contentType?.Variations.HasFlag(ContentVariation.Culture) == true;
                result[key] = CreateMetadata(
                    key,
                    WhereUsedSourceKind.Content,
                    content.Name ?? string.Empty,
                    contentType?.Alias,
                    ClassifyContent(content),
                    BuildPropertyNames(contentType),
                    variesByCulture,
                    variesByCulture ? ToCultureSet(content.AvailableCultures) : null,
                    variesByCulture ? ToCultureSet(content.PublishedCultures) : null);
                continue;
            }

            if (mediaItems.TryGetValue(key, out var media))
            {
                var mediaType = GetMediaType(media.ContentTypeId, mediaTypeCache);
                result[key] = CreateMetadata(
                    key,
                    WhereUsedSourceKind.Media,
                    media.Name ?? string.Empty,
                    mediaType?.Alias,
                    ClassifyMedia(media),
                    BuildPropertyNames(mediaType));
                continue;
            }

            result[key] = CreateMetadata(
                key,
                WhereUsedSourceKind.Content,
                string.Empty,
                null,
                WhereUsedSourceState.Missing,
                new Dictionary<string, string>());
        }

        return Task.FromResult<IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>>(result);
    }

    public Task<(bool Exists, WhereUsedSourceKind? Kind)> TryResolveTargetKindAsync(
        Guid targetKey,
        WhereUsedSourceKind expectedKind,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (expectedKind == WhereUsedSourceKind.Content)
        {
            var content = UmbracoEntityKeyLookup.GetContentByKey(_contentService, targetKey);
            if (content is not null)
                return Task.FromResult<(bool, WhereUsedSourceKind?)>((true, WhereUsedSourceKind.Content));
            return Task.FromResult<(bool, WhereUsedSourceKind?)>((false, null));
        }

        var media = UmbracoEntityKeyLookup.GetMediaByKey(_mediaService, targetKey);
        if (media is not null)
            return Task.FromResult<(bool, WhereUsedSourceKind?)>((true, WhereUsedSourceKind.Media));
        return Task.FromResult<(bool, WhereUsedSourceKind?)>((false, null));
    }

    private IContentType? GetContentType(int id, Dictionary<int, IContentType> cache)
    {
        if (cache.TryGetValue(id, out var cached))
            return cached;
        var type = _contentTypeService.Get(id);
        if (type is not null)
            cache[id] = type;
        return type;
    }

    private IMediaType? GetMediaType(int id, Dictionary<int, IMediaType> cache)
    {
        if (cache.TryGetValue(id, out var cached))
            return cached;
        var type = _mediaTypeService.Get(id);
        if (type is not null)
            cache[id] = type;
        return type;
    }

    private static WhereUsedSourceMetadata CreateMetadata(
        Guid key,
        WhereUsedSourceKind kind,
        string name,
        string? typeAlias,
        WhereUsedSourceState state,
        IReadOnlyDictionary<string, string> propertyNames,
        bool variesByCulture = false,
        IReadOnlySet<string>? availableCultures = null,
        IReadOnlySet<string>? publishedCultures = null) =>
        new(key, kind, name, typeAlias, state, propertyNames, variesByCulture, availableCultures, publishedCultures);

    private static IReadOnlySet<string> ToCultureSet(IEnumerable<string>? cultures) =>
        cultures is null
            ? ImmutableHashSet<string>.Empty
            : cultures
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .ToImmutableHashSet(StringComparer.OrdinalIgnoreCase);

    private static WhereUsedSourceState ClassifyContent(IContent content)
    {
        if (content.Trashed)
            return WhereUsedSourceState.Trashed;
        if (content.Published)
            return WhereUsedSourceState.Published;
        return WhereUsedSourceState.Draft;
    }

    private static WhereUsedSourceState ClassifyMedia(IMedia media)
    {
        if (media.Trashed)
            return WhereUsedSourceState.Trashed;
        return WhereUsedSourceState.Published;
    }

    private static IReadOnlyDictionary<string, string> BuildPropertyNames(IContentTypeComposition? contentType)
    {
        if (contentType is null)
            return new Dictionary<string, string>();

        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in contentType.CompositionPropertyTypes)
        {
            if (!string.IsNullOrWhiteSpace(property.Alias))
                map[property.Alias] = string.IsNullOrWhiteSpace(property.Name) ? property.Alias : property.Name;
        }

        return map;
    }
}
