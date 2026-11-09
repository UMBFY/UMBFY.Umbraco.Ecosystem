namespace UMBFY.Umbraco.StarterKit.Instagram;

/// <summary>Meta / Instagram Login settings (<c>UMBFY:StarterKit:Instagram</c>).</summary>
public sealed class StarterKitInstagramOptions
{
    /// <summary>Instagram / Meta app id (public).</summary>
    public string AppId { get; set; } = string.Empty;

    /// <summary>Instagram app secret — server only; never expose to JavaScript.</summary>
    public string AppSecret { get; set; } = string.Empty;

    /// <summary>Must match the redirect URI registered on the Meta app.</summary>
    public string RedirectUri { get; set; } = string.Empty;

    /// <summary>How often the background sync pulls media (minutes). Default 60.</summary>
    public int SyncIntervalMinutes { get; set; } = 60;

    /// <summary>Serve the last successful snapshot for this long during API outages.</summary>
    public int CacheRetentionHours { get; set; } = 72;

    /// <summary>Cap media retained / returned per connection.</summary>
    public int MaxMediaPerConnection { get; set; } = 24;

    /// <summary>When true, OAuth Connect is offered (requires AppId, AppSecret, RedirectUri).</summary>
    public bool OAuthConfigured =>
        !string.IsNullOrWhiteSpace(AppId) &&
        !string.IsNullOrWhiteSpace(AppSecret) &&
        !string.IsNullOrWhiteSpace(RedirectUri);
}
