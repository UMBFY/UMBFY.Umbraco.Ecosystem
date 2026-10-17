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

        return new MediaSourceValue(MediaSourceKind.None);
    }

    /// <summary>
    /// Resolves media-library keys to URLs and fills YouTube/Vimeo poster from the provider cover
    /// when no poster was picked.
    /// </summary>
    public MediaSourceValue ResolveUrls(IUmbfyMediaResolver media)
    {
        ArgumentNullException.ThrowIfNull(media);

        string? url = Url;
        string? poster = PosterUrl;
        string? alt = Alt;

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

        if (string.IsNullOrWhiteSpace(poster) && !string.IsNullOrWhiteSpace(ThumbnailUrl))
        {
            poster = ThumbnailUrl;
        }

        return this with { Url = url, PosterUrl = poster, Alt = alt };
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
            bool ok = LooksLikeVideoFile(url);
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

    private static bool LooksLikeVideoFile(string url) =>
        url.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) ||
        url.EndsWith(".webm", StringComparison.OrdinalIgnoreCase);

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
