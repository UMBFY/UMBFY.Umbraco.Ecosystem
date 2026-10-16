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
/// with the fields that kind needs.
/// </summary>
public sealed record MediaSourceValue(
    MediaSourceKind Kind,
    string? Url = null,
    string? Alt = null,
    string? PosterUrl = null,
    string? EmbedUrl = null)
{
    public static readonly IReadOnlyList<string> KindLabels = ["None", "Image", "Video", "YouTube", "Vimeo"];

    public bool HasMedia => Kind is not MediaSourceKind.None &&
        (Kind is MediaSourceKind.Image
            ? !string.IsNullOrWhiteSpace(Url)
            : Kind is MediaSourceKind.Video
                ? !string.IsNullOrWhiteSpace(Url)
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
                    EmbedUrl: embed.EmbedUrl);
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

        if (kind is MediaSourceKind.YouTube or MediaSourceKind.Vimeo)
        {
            var resolved = VideoEmbedValidator.TryResolve(url);
            if (resolved.Ok)
            {
                kind = resolved.Provider == ApprovedVideoProvider.Vimeo ? MediaSourceKind.Vimeo : MediaSourceKind.YouTube;
                embed = resolved.EmbedUrl;
            }
            else if (string.IsNullOrWhiteSpace(embed))
            {
                kind = MediaSourceKind.None;
            }
        }

        if (kind is MediaSourceKind.Video && url is not null)
        {
            bool ok = url.StartsWith('/') &&
                      (url.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) ||
                       url.EndsWith(".webm", StringComparison.OrdinalIgnoreCase));
            if (!ok)
            {
                kind = MediaSourceKind.None;
                url = null;
            }
        }

        return new MediaSourceValue(kind, url, alt, poster, embed);
    }

    private sealed record MediaSourceDto(
        string? Kind = null,
        string? Url = null,
        string? Alt = null,
        string? PosterUrl = null,
        string? EmbedUrl = null,
        string? SchemaVersion = null);
}
