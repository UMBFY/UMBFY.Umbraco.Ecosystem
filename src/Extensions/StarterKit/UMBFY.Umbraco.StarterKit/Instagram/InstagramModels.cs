namespace UMBFY.Umbraco.StarterKit.Instagram;

public enum InstagramConnectionStatus
{
    Disconnected = 0,
    Connected = 1,
    Expired = 2,
    Revoked = 3,
    Error = 4,
}

public enum InstagramMediaType
{
    Image = 0,
    Video = 1,
    CarouselAlbum = 2,
    Reel = 3,
    Unknown = 9,
}

/// <summary>Website-scoped Instagram connection metadata (token stored separately, encrypted).</summary>
public sealed class InstagramConnection
{
    public Guid ConnectionId { get; set; }
    public Guid WebsiteId { get; set; }
    public string InstagramAccountId { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public string? ProfilePictureUrl { get; set; }
    public string TokenSecretReference { get; set; } = string.Empty;
    public DateTimeOffset? TokenExpiresAt { get; set; }

    /// <summary>When the stored token was obtained or last refreshed (Meta refuses refreshes under 24 hours old).</summary>
    public DateTimeOffset? TokenIssuedAt { get; set; }

    /// <summary>Last refresh attempt; tokens with an unknown expiry are retried at most once a day.</summary>
    public DateTimeOffset? LastTokenRefreshAttemptAt { get; set; }
    public DateTimeOffset? LastSuccessfulSync { get; set; }
    public InstagramConnectionStatus Status { get; set; } = InstagramConnectionStatus.Disconnected;
    public string? LastError { get; set; }
    public string Mode { get; set; } = "manual"; // manual | oauth
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class InstagramMediaItem
{
    public string Id { get; set; } = string.Empty;
    public Guid ConnectionId { get; set; }
    public InstagramMediaType MediaType { get; set; }
    public string? MediaUrl { get; set; }
    public string? ThumbnailUrl { get; set; }
    public string Permalink { get; set; } = string.Empty;
    public string? Caption { get; set; }
    public DateTimeOffset? Timestamp { get; set; }
    public IReadOnlyList<InstagramMediaItem>? Children { get; set; }
}

public sealed class InstagramFeedSnapshot
{
    public Guid ConnectionId { get; set; }
    public Guid WebsiteId { get; set; }
    public DateTimeOffset SyncedAt { get; set; }
    public IReadOnlyList<InstagramMediaItem> Items { get; set; } = [];
    public string? Username { get; set; }
    public string? ProfilePictureUrl { get; set; }
}

public sealed record InstagramConnectionSummary(
    Guid ConnectionId,
    Guid WebsiteId,
    string Username,
    string? DisplayName,
    string? ProfilePictureUrl,
    InstagramConnectionStatus Status,
    DateTimeOffset? TokenExpiresAt,
    DateTimeOffset? LastSuccessfulSync,
    string? LastError,
    string Mode,
    bool HasToken);

public sealed record InstagramTokenExchangeResult(
    string AccessToken,
    DateTimeOffset? ExpiresAt,
    string? UserId,
    string? Username);

public sealed record InstagramAccountInfo(
    string AccountId,
    string Username,
    string? Name,
    string? ProfilePictureUrl);

/// <summary>What the signed OAuth <c>state</c> carries through the Instagram round trip.</summary>
public sealed record InstagramOAuthState(Guid WebsiteId, Guid? SiteSettingsId);

public sealed record InstagramOAuthCompletion(InstagramConnectionSummary Connection, Guid? SiteSettingsId);
