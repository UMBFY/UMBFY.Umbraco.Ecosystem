using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Core;

namespace UMBFY.Umbraco.StarterKit.Instagram;

public interface IInstagramApiClient
{
    Task<InstagramTokenExchangeResult> ExchangeAuthorizationCodeAsync(string code, CancellationToken cancellationToken = default);
    Task<InstagramTokenExchangeResult> ExchangeForLongLivedAsync(string shortLivedToken, CancellationToken cancellationToken = default);
    Task<InstagramTokenExchangeResult> RefreshLongLivedAsync(string longLivedToken, CancellationToken cancellationToken = default);
    Task<InstagramAccountInfo> GetAccountAsync(string accessToken, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InstagramMediaItem>> GetRecentMediaAsync(string accessToken, int limit, CancellationToken cancellationToken = default);
}

/// <summary>Instagram API with Instagram Login (graph.instagram.com). Never uses Basic Display.</summary>
public sealed class InstagramApiClient : IInstagramApiClient
{
    public const string MediaFields =
        "id,caption,media_type,media_url,thumbnail_url,permalink,timestamp,children{id,media_type,media_url,thumbnail_url,permalink}";

    private readonly HttpClient _http;
    private readonly IOptionsMonitor<StarterKitOptions> _options;
    private readonly ILogger<InstagramApiClient> _logger;
    private readonly IInstagramMediaMapper _mapper;

    public InstagramApiClient(
        HttpClient http,
        IOptionsMonitor<StarterKitOptions> options,
        IInstagramMediaMapper mapper,
        ILogger<InstagramApiClient> logger)
    {
        _http = http;
        _options = options;
        _mapper = mapper;
        _logger = logger;
        _http.Timeout = TimeSpan.FromSeconds(30);
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("UMBFY.Umbraco.StarterKit/Instagram");
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public async Task<InstagramTokenExchangeResult> ExchangeAuthorizationCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        StarterKitInstagramOptions ig = RequireOAuth();
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = ig.AppId,
            ["client_secret"] = ig.AppSecret,
            ["grant_type"] = "authorization_code",
            ["redirect_uri"] = ig.RedirectUri,
            ["code"] = code,
        });

        using HttpResponseMessage response = await _http
            .PostAsync("https://api.instagram.com/oauth/access_token", content, cancellationToken)
            .ConfigureAwait(false);
        JsonDocument doc = await ReadJsonAsync(response, cancellationToken).ConfigureAwait(false);
        string token = Required(doc.RootElement, "access_token");
        string? userId = doc.RootElement.TryGetProperty("user_id", out JsonElement uid)
            ? uid.ToString()
            : null;
        return new InstagramTokenExchangeResult(token, null, userId, null);
    }

    public async Task<InstagramTokenExchangeResult> ExchangeForLongLivedAsync(string shortLivedToken, CancellationToken cancellationToken = default)
    {
        StarterKitInstagramOptions ig = RequireOAuth();
        string url =
            "https://graph.instagram.com/access_token" +
            "?grant_type=ig_exchange_token" +
            "&client_secret=" + Uri.EscapeDataString(ig.AppSecret) +
            "&access_token=" + Uri.EscapeDataString(shortLivedToken);

        using HttpResponseMessage response = await _http.GetAsync(url, cancellationToken).ConfigureAwait(false);
        return ParseToken(await ReadJsonAsync(response, cancellationToken).ConfigureAwait(false));
    }

    public async Task<InstagramTokenExchangeResult> RefreshLongLivedAsync(string longLivedToken, CancellationToken cancellationToken = default)
    {
        string url =
            "https://graph.instagram.com/refresh_access_token" +
            "?grant_type=ig_refresh_token" +
            "&access_token=" + Uri.EscapeDataString(longLivedToken);

        using HttpResponseMessage response = await _http.GetAsync(url, cancellationToken).ConfigureAwait(false);
        return ParseToken(await ReadJsonAsync(response, cancellationToken).ConfigureAwait(false));
    }

    public async Task<InstagramAccountInfo> GetAccountAsync(string accessToken, CancellationToken cancellationToken = default)
    {
        string url =
            "https://graph.instagram.com/me" +
            "?fields=user_id,username,name,profile_picture_url" +
            "&access_token=" + Uri.EscapeDataString(accessToken);

        using HttpResponseMessage response = await _http.GetAsync(url, cancellationToken).ConfigureAwait(false);
        JsonDocument doc = await ReadJsonAsync(response, cancellationToken).ConfigureAwait(false);
        JsonElement root = doc.RootElement;
        string id = root.TryGetProperty("user_id", out JsonElement userId)
            ? userId.ToString()
            : Required(root, "id");
        return new InstagramAccountInfo(
            id,
            Required(root, "username"),
            root.TryGetProperty("name", out JsonElement name) ? name.GetString() : null,
            root.TryGetProperty("profile_picture_url", out JsonElement pic) ? pic.GetString() : null);
    }

    public async Task<IReadOnlyList<InstagramMediaItem>> GetRecentMediaAsync(
        string accessToken,
        int limit,
        CancellationToken cancellationToken = default)
    {
        int take = Math.Clamp(limit, 1, 50);
        string url =
            "https://graph.instagram.com/me/media" +
            "?fields=" + Uri.EscapeDataString(MediaFields) +
            "&limit=" + take +
            "&access_token=" + Uri.EscapeDataString(accessToken);

        using HttpResponseMessage response = await _http.GetAsync(url, cancellationToken).ConfigureAwait(false);
        JsonDocument doc = await ReadJsonAsync(response, cancellationToken).ConfigureAwait(false);
        if (!doc.RootElement.TryGetProperty("data", out JsonElement data) || data.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        List<InstagramMediaItem> items = [];
        foreach (JsonElement node in data.EnumerateArray())
        {
            InstagramMediaItem? mapped = _mapper.Map(node);
            if (mapped is not null)
            {
                items.Add(mapped);
            }
        }

        return items;
    }

    private StarterKitInstagramOptions RequireOAuth()
    {
        StarterKitInstagramOptions ig = _options.CurrentValue.Instagram;
        if (!ig.OAuthConfigured)
        {
            throw new InvalidOperationException(
                "Instagram OAuth is not configured. Set UMBFY:StarterKit:Instagram AppId, AppSecret and RedirectUri.");
        }

        return ig;
    }

    private static InstagramTokenExchangeResult ParseToken(JsonDocument doc)
    {
        string token = Required(doc.RootElement, "access_token");
        DateTimeOffset? expires = null;
        if (doc.RootElement.TryGetProperty("expires_in", out JsonElement expiresIn) &&
            expiresIn.TryGetInt64(out long seconds) &&
            seconds > 0)
        {
            expires = DateTimeOffset.UtcNow.AddSeconds(seconds);
        }

        return new InstagramTokenExchangeResult(token, expires, null, null);
    }

    private async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            string safe = Redact(body);
            _logger.LogWarning("Instagram API {Status}: {Body}", (int)response.StatusCode, safe);
            (string message, int? code) = SummarizeError(body);
            throw new InstagramApiException((int)response.StatusCode, message, code);
        }

        return JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
    }

    private static string Required(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? throw new InstagramApiException(502, "Instagram response missing " + name)
            : throw new InstagramApiException(502, "Instagram response missing " + name);

    internal static (string Message, int? GraphCode) SummarizeError(string body)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out JsonElement error))
            {
                string message = error.TryGetProperty("message", out JsonElement msg) ? msg.GetString() ?? "error" : "error";
                string type = error.TryGetProperty("type", out JsonElement t) ? t.GetString() ?? "" : "";
                int? code = error.TryGetProperty("code", out JsonElement c) && c.TryGetInt32(out int parsed) ? parsed : null;
                return (string.IsNullOrEmpty(type) ? message : type + ": " + message, code);
            }
        }
        catch (JsonException)
        {
            // Not JSON: fall through to the generic message.
        }

        return ("Instagram API request failed.", null);
    }

    private static string Redact(string value)
    {
        if (string.IsNullOrEmpty(value) || value.Length < 24)
        {
            return "[redacted]";
        }

        // Strip token-looking query values from logged JSON.
        return System.Text.RegularExpressions.Regex.Replace(
            value,
            "(access_token|client_secret|code)=([^&\"\\s]+)",
            "$1=[redacted]",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }
}

public sealed class InstagramApiException : Exception
{
    /// <summary>Graph error code for an invalid, expired or revoked access token.</summary>
    public const int InvalidTokenCode = 190;

    public InstagramApiException(int statusCode, string message, int? graphCode = null) : base(message)
    {
        StatusCode = statusCode;
        GraphCode = graphCode;
    }

    /// <summary>HTTP status of the Graph response.</summary>
    public int StatusCode { get; }

    /// <summary>Graph <c>error.code</c>; Graph reports token failures as HTTP 400 with code 190.</summary>
    public int? GraphCode { get; }

    /// <summary>The token no longer works and the editor must reconnect; retrying will not help.</summary>
    public bool IsTokenInvalid => GraphCode == InvalidTokenCode || StatusCode is 401 or 403;
}

public interface IInstagramMediaMapper
{
    InstagramMediaItem? Map(JsonElement node);
}

public sealed class InstagramMediaMapper : IInstagramMediaMapper
{
    public InstagramMediaItem? Map(JsonElement node)
    {
        if (!node.TryGetProperty("id", out JsonElement idEl))
        {
            return null;
        }

        string permalink = node.TryGetProperty("permalink", out JsonElement permalinkEl)
            ? permalinkEl.GetString() ?? string.Empty
            : string.Empty;
        if (!InstagramUrlGuard.IsAllowedPermalink(permalink) && !string.IsNullOrWhiteSpace(permalink))
        {
            return null;
        }

        string? mediaUrl = node.TryGetProperty("media_url", out JsonElement mediaEl) ? mediaEl.GetString() : null;
        string? thumb = node.TryGetProperty("thumbnail_url", out JsonElement thumbEl) ? thumbEl.GetString() : null;
        if (!InstagramUrlGuard.IsAllowedMediaUrl(mediaUrl) || !InstagramUrlGuard.IsAllowedMediaUrl(thumb))
        {
            mediaUrl = InstagramUrlGuard.IsAllowedMediaUrl(mediaUrl) ? mediaUrl : null;
            thumb = InstagramUrlGuard.IsAllowedMediaUrl(thumb) ? thumb : null;
        }

        InstagramMediaType type = ParseType(node.TryGetProperty("media_type", out JsonElement typeEl) ? typeEl.GetString() : null);
        List<InstagramMediaItem>? children = null;
        if (node.TryGetProperty("children", out JsonElement childrenWrap) &&
            childrenWrap.TryGetProperty("data", out JsonElement childrenData) &&
            childrenData.ValueKind == JsonValueKind.Array)
        {
            children = [];
            foreach (JsonElement child in childrenData.EnumerateArray())
            {
                InstagramMediaItem? mapped = Map(child);
                if (mapped is not null)
                {
                    children.Add(mapped);
                }
            }
        }

        DateTimeOffset? timestamp = null;
        if (node.TryGetProperty("timestamp", out JsonElement ts) &&
            ts.ValueKind == JsonValueKind.String &&
            DateTimeOffset.TryParse(ts.GetString(), out DateTimeOffset parsed))
        {
            timestamp = parsed;
        }

        return new InstagramMediaItem
        {
            Id = idEl.ToString(),
            MediaType = type,
            MediaUrl = mediaUrl,
            ThumbnailUrl = thumb ?? mediaUrl,
            Permalink = permalink,
            Caption = node.TryGetProperty("caption", out JsonElement caption) ? caption.GetString() : null,
            Timestamp = timestamp,
            Children = children,
        };
    }

    private static InstagramMediaType ParseType(string? raw) => raw?.ToUpperInvariant() switch
    {
        "IMAGE" => InstagramMediaType.Image,
        "VIDEO" => InstagramMediaType.Video,
        "CAROUSEL_ALBUM" => InstagramMediaType.CarouselAlbum,
        "REELS" or "REEL" => InstagramMediaType.Reel,
        _ => InstagramMediaType.Unknown,
    };
}

public static class InstagramUrlGuard
{
    private static readonly HashSet<string> PermalinkHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "instagram.com", "www.instagram.com", "instagr.am", "www.instagr.am",
    };

    public static bool IsAllowedPermalink(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return true;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(uri.UserInfo))
        {
            return false;
        }

        return PermalinkHosts.Contains(uri.Host) || uri.Host.EndsWith(".instagram.com", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsAllowedMediaUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return true;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(uri.UserInfo))
        {
            return false;
        }

        // Meta serves media from these CDNs; match whole host labels so instagram.evil.example is refused.
        return MediaHostSuffixes.Any(suffix =>
            uri.Host.Equals(suffix, StringComparison.OrdinalIgnoreCase) ||
            uri.Host.EndsWith("." + suffix, StringComparison.OrdinalIgnoreCase));
    }

    private static readonly string[] MediaHostSuffixes = ["cdninstagram.com", "fbcdn.net", "instagram.com"];

    public static bool IsCuratedPostUrl(string? url)
    {
        if (!IsAllowedPermalink(url) || string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        Uri uri = new(url);
        string path = uri.AbsolutePath.TrimEnd('/');
        return path.Contains("/p/", StringComparison.OrdinalIgnoreCase) ||
               path.Contains("/reel/", StringComparison.OrdinalIgnoreCase) ||
               path.Contains("/tv/", StringComparison.OrdinalIgnoreCase);
    }
}
