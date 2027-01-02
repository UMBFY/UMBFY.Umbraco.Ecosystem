using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Routing;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Published;

/// <summary>Render-ready image reference.</summary>
public sealed record UmbfyImage(string Url, string Alt, int? Width = null, int? Height = null, Guid? Key = null);

/// <summary>
/// Resolves media picker values to URLs. Abstracted so mappers stay unit-testable without a
/// running Umbraco media cache.
/// </summary>
public interface IUmbfyMediaResolver
{
    /// <summary>Resolves the first image from a media picker value.</summary>
    UmbfyImage? Image(IPublishedElement? element, string alias, string? altOverride = null);

    /// <summary>Resolves every image from a (multiple) media picker value.</summary>
    IReadOnlyList<UmbfyImage> Images(IPublishedElement? element, string alias);

    /// <summary>Resolves a media item by key (used by the Background editor, which stores keys).</summary>
    string? UrlForKey(Guid mediaKey);

    /// <summary>The pixel size of an image by key, or null when it is not known (an SVG, a file on another site).</summary>
    (int Width, int Height)? SizeForKey(Guid mediaKey) => null;
}

public sealed class UmbfyMediaResolver : IUmbfyMediaResolver
{
    private static readonly string[] AltAliases = ["altText", "alt", "alternativeText"];

    private readonly IPublishedUrlProvider _urls;
    private readonly IPublishedMediaCache _mediaCache;

    public UmbfyMediaResolver(IPublishedUrlProvider urls, IPublishedMediaCache mediaCache)
    {
        _urls = urls;
        _mediaCache = mediaCache;
    }

    public UmbfyImage? Image(IPublishedElement? element, string alias, string? altOverride = null) =>
        ToImages(PublishedValues.Raw(element, alias), altOverride).FirstOrDefault();

    public IReadOnlyList<UmbfyImage> Images(IPublishedElement? element, string alias) =>
        ToImages(PublishedValues.Raw(element, alias), null);

    public string? UrlForKey(Guid mediaKey)
    {
        if (mediaKey == Guid.Empty)
        {
            return null;
        }

        try
        {
            IPublishedContent? media = _mediaCache.GetByIdAsync(mediaKey).GetAwaiter().GetResult();
            return media is null ? null : Url(media);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    public (int Width, int Height)? SizeForKey(Guid mediaKey)
    {
        if (mediaKey == Guid.Empty)
        {
            return null;
        }

        try
        {
            return _mediaCache.GetByIdAsync(mediaKey).GetAwaiter().GetResult() is { } media
                && PublishedValues.Int(media, "umbracoWidth") is > 0 and { } width
                && PublishedValues.Int(media, "umbracoHeight") is > 0 and { } height
                    ? (width, height)
                    : null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    private IReadOnlyList<UmbfyImage> ToImages(object? raw, string? altOverride)
    {
        IEnumerable<IPublishedContent> items = raw switch
        {
            MediaWithCrops single => [single],
            IPublishedContent content => [content],
            IEnumerable<MediaWithCrops> many => many,
            IEnumerable<IPublishedContent> many => many,
            _ => [],
        };

        List<UmbfyImage> result = [];
        foreach (IPublishedContent media in items)
        {
            string? url = Url(media);
            if (string.IsNullOrWhiteSpace(url))
            {
                continue;
            }

            IPublishedContent source = media is MediaWithCrops crops ? crops.Content : media;
            string alt = !string.IsNullOrWhiteSpace(altOverride)
                ? altOverride.Trim()
                : PublishedValues.FirstText(source, AltAliases) ?? string.Empty;
            result.Add(new UmbfyImage(
                url,
                alt,
                PublishedValues.Int(source, "umbracoWidth"),
                PublishedValues.Int(source, "umbracoHeight"),
                source.Key));
        }

        return result;
    }

    private string? Url(IPublishedContent media)
    {
        try
        {
            IPublishedContent source = media is MediaWithCrops crops ? crops.Content : media;
            string url = _urls.GetMediaUrl(source, UrlMode.Default, null, global::Umbraco.Cms.Core.Constants.Conventions.Media.File, null);
            return string.IsNullOrWhiteSpace(url) || url == "#" ? null : url;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }
}
