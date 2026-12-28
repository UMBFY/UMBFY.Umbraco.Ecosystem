namespace UMBFY.Umbraco.StarterKit.Instagram;

/// <summary>Where Instagram connections, tokens and feed snapshots are kept.</summary>
public enum InstagramStorageMode
{
    /// <summary>
    /// The site database, through Umbraco's key/value table. Default: it is backed up and restored with the site,
    /// survives a container rebuild, and is shared by every node of a multi-server install.
    /// </summary>
    Database = 0,

    /// <summary>
    /// Files under <c>umbraco/Data/UMBFY.StarterKit/instagram</c>. Single-server only — each node keeps its own
    /// copy, so on multi-server hosting a connection made on one node is invisible to the others.
    /// </summary>
    FileSystem = 1,
}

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

    /// <summary>
    /// Where connections, encrypted tokens and feed snapshots live. <see cref="InstagramStorageMode.Database"/> by
    /// default. On multi-server hosting it must stay Database, and every node must share its DataProtection key
    /// ring, or a token written by one node cannot be decrypted by another.
    /// </summary>
    public InstagramStorageMode Storage { get; set; } = InstagramStorageMode.Database;

    /// <summary>When true, OAuth Connect is offered (requires AppId, AppSecret, RedirectUri).</summary>
    public bool OAuthConfigured =>
        !string.IsNullOrWhiteSpace(AppId) &&
        !string.IsNullOrWhiteSpace(AppSecret) &&
        !string.IsNullOrWhiteSpace(RedirectUri);
}
