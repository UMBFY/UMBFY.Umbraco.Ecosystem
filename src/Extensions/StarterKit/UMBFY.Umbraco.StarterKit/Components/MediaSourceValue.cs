using System.Text.Json;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>Kind of media a Hero (or similar) block shows.</summary>
public enum MediaSourceKind
{
    None = 0,
    Image = 1,
    Video = 2,
    YouTube = 3,
    Vimeo = 4,
}

/// <summary>
/// Stored value of the Media Source editor: one of image / local video / YouTube / Vimeo,
/// with media-library keys and/or URLs for the fields that kind needs.
/// </summary>
public sealed record MediaSourceValue(
    MediaSourceKind Kind,
    string? Url = null,
    string? Alt = null,
    string? PosterUrl = null,
    string? EmbedUrl = null,
    Guid? MediaKey = null,
    Guid? PosterKey = null,
    string? ThumbnailUrl = null)
{
    public static readonly IReadOnlyList<string> KindLabels = ["None", "Image", "Video", "YouTube", "Vimeo"];

    public bool HasMedia => Kind is not MediaSourceKind.None &&
        (Kind is MediaSourceKind.Image
            ? MediaKey is not null || !string.IsNullOrWhiteSpace(Url)
            : Kind is MediaSourceKind.Video
                ? MediaKey is not null || !string.IsNullOrWhiteSpace(Url)
                : !string.IsNullOrWhiteSpace(EmbedUrl) || !string.IsNullOrWhiteSpace(Url));

    public static MediaSourceKind ParseKind(string? raw) =>
        (raw ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "image" => MediaSourceKind.Image,
            "video" or "file" or "local" => MediaSourceKind.Video,
            "youtube" or "yt" => MediaSourceKind.YouTube,
            "vimeo" => MediaSourceKind.Vimeo,
            _ => MediaSourceKind.None,
        };

    public static string KindId(MediaSourceKind kind) => kind switch
    {
        MediaSourceKind.Image => "image",
        MediaSourceKind.Video => "video",
        MediaSourceKind.YouTube => "youtube",
        MediaSourceKind.Vimeo => "vimeo",
        _ => "none",
    };

    public static MediaSourceValue Read(IPublishedElement content, string alias)
    {
        if (PublishedValues.Json<MediaSourceDto>(content, alias) is { } dto)
        {
            return FromDto(dto);
        }

        string? raw = PublishedValues.JsonText(content, alias);
        if (raw is { Length: > 0 } && raw.TrimStart().StartsWith('{'))
        {
            try
            {
                MediaSourceDto? parsed = JsonSerializer.Deserialize<MediaSourceDto>(raw, PropertyEditorJson.Options);
                if (parsed is not null)
                {
                    return FromDto(parsed);
                }
            }
            catch (JsonException)
            {
                // ignore
            }
        }

        // 0.92: a field that held a plain link before it moved to this editor (Video Embed's "sourceUrl") keeps its
        // stored text. Read it from the source when the JSON converter did not hand it over.
        return FromUrl(raw is { Length: > 0 } && !raw.TrimStart().StartsWith('{') ? raw : SourceText(content, alias));
    }

    /// <summary>
    /// A plain link as a media source: YouTube / Vimeo, or a video file (.mp4 / .webm) on https or this site.
    /// Anything else is no media.
    /// </summary>
    public static MediaSourceValue FromUrl(string? url)
    {
        string? text = url?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return new MediaSourceValue(MediaSourceKind.None);
        }

        var embed = VideoEmbedValidator.TryResolve(text);
        if (embed.Ok)
        {
            return new MediaSourceValue(
                embed.Provider == ApprovedVideoProvider.Vimeo ? MediaSourceKind.Vimeo : MediaSourceKind.YouTube,
                Url: text,
                EmbedUrl: embed.EmbedUrl,
                ThumbnailUrl: embed.ThumbnailUrl);
        }

        bool local = text.StartsWith('/') && !text.StartsWith("//", StringComparison.Ordinal);
        bool secure = text.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        return (local || secure) && IsVideoFile(text)
            ? new MediaSourceValue(MediaSourceKind.Video, Url: text)
            : new MediaSourceValue(MediaSourceKind.None);
    }

    /// <summary>True for an .mp4 or .webm address (query string and fragment ignored).</summary>
    public static bool IsVideoFile(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        string path = url.Split('?', '#')[0];
        return path.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) ||
               path.EndsWith(".webm", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The MIME type of a video file for its &lt;source type&gt;.</summary>
    public static string VideoMimeType(string url) =>
        url.Split('?', '#')[0].EndsWith(".webm", StringComparison.OrdinalIgnoreCase) ? "video/webm" : "video/mp4";

    private static string? SourceText(IPublishedElement content, string alias)
    {
        try
        {
            return content.GetProperty(alias)?.GetSourceValue() as string;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>
    /// Resolves media-library keys to URLs and fills YouTube/Vimeo poster from the provider cover
    /// when no poster was picked. <paramref name="providerCover"/> is false on a website that asks for cookie consent:
    /// the cover comes from the provider's server, which would receive the visitor's IP address before any choice.
    /// </summary>
    public MediaSourceValue ResolveUrls(IUmbfyMediaResolver media, bool providerCover = true)
    {
        ArgumentNullException.ThrowIfNull(media);

        string? url = Url;
        string? poster = PosterUrl;
        string? alt = Alt;
        string? cover = providerCover ? ThumbnailUrl : null;

        if (MediaKey is { } mediaKey)
        {
            string? resolved = media.UrlForKey(mediaKey);
            if (!string.IsNullOrWhiteSpace(resolved))
            {
                url = resolved;
            }
        }

        if (PosterKey is { } posterKey)
        {
            string? resolved = media.UrlForKey(posterKey);
            if (!string.IsNullOrWhiteSpace(resolved))
            {
                poster = resolved;
            }
        }

        if (string.IsNullOrWhiteSpace(poster) && !string.IsNullOrWhiteSpace(cover))
        {
            poster = cover;
        }

        return this with { Url = url, PosterUrl = poster, Alt = alt, ThumbnailUrl = cover };
    }

    /// <summary>Builds a media source from legacy Hero fields when the new property is empty.</summary>
    public static MediaSourceValue FromLegacy(string? mediaUrl, string? mediaAlt, string? videoUrl)
    {
        if (!string.IsNullOrWhiteSpace(videoUrl))
        {
            var embed = VideoEmbedValidator.TryResolve(videoUrl);
            if (embed.Ok)
            {
                return new MediaSourceValue(
                    embed.Provider == ApprovedVideoProvider.Vimeo ? MediaSourceKind.Vimeo : MediaSourceKind.YouTube,
                    Url: videoUrl.Trim(),
                    Alt: mediaAlt,
                    PosterUrl: mediaUrl,
                    EmbedUrl: embed.EmbedUrl,
                    ThumbnailUrl: embed.ThumbnailUrl);
            }

            return new MediaSourceValue(MediaSourceKind.Video, Url: videoUrl.Trim(), Alt: mediaAlt, PosterUrl: mediaUrl);
        }

        if (!string.IsNullOrWhiteSpace(mediaUrl))
        {
            string url = mediaUrl.Trim();
            if (url.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) ||
                url.EndsWith(".webm", StringComparison.OrdinalIgnoreCase))
            {
                return new MediaSourceValue(MediaSourceKind.Video, Url: url, Alt: mediaAlt);
            }

            return new MediaSourceValue(MediaSourceKind.Image, Url: url, Alt: mediaAlt);
        }

        return new MediaSourceValue(MediaSourceKind.None);
    }

    private static MediaSourceValue FromDto(MediaSourceDto dto)
    {
        MediaSourceKind kind = ParseKind(dto.Kind);
        string? url = string.IsNullOrWhiteSpace(dto.Url) ? null : dto.Url.Trim();
        string? alt = string.IsNullOrWhiteSpace(dto.Alt) ? null : dto.Alt.Trim();
        string? poster = string.IsNullOrWhiteSpace(dto.PosterUrl) ? null : dto.PosterUrl.Trim();
        string? embed = string.IsNullOrWhiteSpace(dto.EmbedUrl) ? null : dto.EmbedUrl.Trim();
        Guid? mediaKey = ParseGuid(dto.MediaKey);
        Guid? posterKey = ParseGuid(dto.PosterKey);
        string? thumbnail = null;

        if (kind is MediaSourceKind.YouTube or MediaSourceKind.Vimeo)
        {
            var resolved = VideoEmbedValidator.TryResolve(url);
            if (resolved.Ok)
            {
                kind = resolved.Provider == ApprovedVideoProvider.Vimeo ? MediaSourceKind.Vimeo : MediaSourceKind.YouTube;
                embed = resolved.EmbedUrl;
                thumbnail = resolved.ThumbnailUrl;
            }
            else if (string.IsNullOrWhiteSpace(embed) && mediaKey is null)
            {
                kind = MediaSourceKind.None;
            }
        }

        if (kind is MediaSourceKind.Video && mediaKey is null && url is not null)
        {
            bool ok = IsVideoFile(url);
            if (!ok)
            {
                kind = MediaSourceKind.None;
                url = null;
            }
        }

        if (kind is MediaSourceKind.Image && mediaKey is null && string.IsNullOrWhiteSpace(url))
        {
            kind = MediaSourceKind.None;
        }

        if (kind is MediaSourceKind.Video && mediaKey is null && string.IsNullOrWhiteSpace(url))
        {
            kind = MediaSourceKind.None;
        }

        return new MediaSourceValue(kind, url, alt, poster, embed, mediaKey, posterKey, thumbnail);
    }

    private static Guid? ParseGuid(string? raw) =>
        Guid.TryParse(raw, out Guid key) && key != Guid.Empty ? key : null;

    private sealed record MediaSourceDto(
        string? Kind = null,
        string? Url = null,
        string? Alt = null,
        string? PosterUrl = null,
        string? EmbedUrl = null,
        string? MediaKey = null,
        string? PosterKey = null,
        string? SchemaVersion = null);
}
