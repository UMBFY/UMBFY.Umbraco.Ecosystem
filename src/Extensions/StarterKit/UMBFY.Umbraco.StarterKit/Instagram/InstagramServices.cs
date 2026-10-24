using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Core;
using Umbraco.Cms.Core.Sync;

namespace UMBFY.Umbraco.StarterKit.Instagram;

public interface IInstagramCacheService
{
    InstagramFeedSnapshot? Get(Guid connectionId);
    void Set(InstagramFeedSnapshot snapshot);
    void Remove(Guid connectionId);
}

public sealed class InstagramCacheService : IInstagramCacheService
{
    private readonly IMemoryCache _cache;
    private readonly IOptionsMonitor<StarterKitOptions> _options;

    public InstagramCacheService(IMemoryCache cache, IOptionsMonitor<StarterKitOptions> options)
    {
        _cache = cache;
        _options = options;
    }

    public InstagramFeedSnapshot? Get(Guid connectionId) =>
        _cache.TryGetValue(Key(connectionId), out InstagramFeedSnapshot? snapshot) ? snapshot : null;

    public void Set(InstagramFeedSnapshot snapshot)
    {
        TimeSpan ttl = TimeSpan.FromHours(Math.Clamp(_options.CurrentValue.Instagram.CacheRetentionHours, 1, 168));
        _cache.Set(Key(snapshot.ConnectionId), snapshot, ttl);
    }

    public void Remove(Guid connectionId) => _cache.Remove(Key(connectionId));

    private static string Key(Guid connectionId) => "umbfy:instagram:feed:" + connectionId.ToString("N");
}

public interface IInstagramFeedService
{
    Task<InstagramFeedSnapshot?> GetFeedAsync(Guid connectionId, Guid websiteId, int take, CancellationToken cancellationToken = default);
    Task<InstagramFeedSnapshot?> RefreshAsync(Guid connectionId, CancellationToken cancellationToken = default);
}

public sealed class InstagramFeedService : IInstagramFeedService
{
    private readonly IInstagramConnectionStore _store;
    private readonly IInstagramTokenService _tokens;
    private readonly IInstagramApiClient _api;
    private readonly IInstagramCacheService _cache;
    private readonly IInstagramTokenRefresh _refresh;
    private readonly IOptionsMonitor<StarterKitOptions> _options;
    private readonly ILogger<InstagramFeedService> _logger;
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _syncLocks = new();

    public InstagramFeedService(
        IInstagramConnectionStore store,
        IInstagramTokenService tokens,
        IInstagramApiClient api,
        IInstagramCacheService cache,
        IInstagramTokenRefresh refresh,
        IOptionsMonitor<StarterKitOptions> options,
        ILogger<InstagramFeedService> logger)
    {
        _store = store;
        _tokens = tokens;
        _api = api;
        _cache = cache;
        _refresh = refresh;
        _options = options;
        _logger = logger;
    }

    public async Task<InstagramFeedSnapshot?> GetFeedAsync(
        Guid connectionId,
        Guid websiteId,
        int take,
        CancellationToken cancellationToken = default)
    {
        InstagramConnection? connection = await _store.GetAsync(connectionId, cancellationToken).ConfigureAwait(false);
        if (connection is null || connection.WebsiteId != websiteId)
        {
            return null;
        }

        InstagramFeedSnapshot? cached = _cache.Get(connectionId)
            ?? await _store.GetSnapshotAsync(connectionId, cancellationToken).ConfigureAwait(false);
        if (cached is not null)
        {
            if (cached.WebsiteId != websiteId)
            {
                return null;
            }

            _cache.Set(cached);
            return Trim(cached, take);
        }

        return Trim(await RefreshAsync(connectionId, cancellationToken).ConfigureAwait(false), take);
    }

    public async Task<InstagramFeedSnapshot?> RefreshAsync(Guid connectionId, CancellationToken cancellationToken = default)
    {
        SemaphoreSlim gate = _syncLocks.GetOrAdd(connectionId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            InstagramConnection? connection = await _store.GetAsync(connectionId, cancellationToken).ConfigureAwait(false);
            if (connection is null)
            {
                return null;
            }

            string? token = await _tokens.GetAsync(connectionId, cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(token))
            {
                connection.Status = InstagramConnectionStatus.Error;
                connection.LastError = "No access token is stored for this connection.";
                connection.UpdatedAt = DateTimeOffset.UtcNow;
                await _store.SaveAsync(connection, cancellationToken).ConfigureAwait(false);
                return await StaleOrNullAsync(connectionId, cancellationToken).ConfigureAwait(false);
            }

            token = await _refresh.EnsureFreshAsync(connection, token, cancellationToken).ConfigureAwait(false) ?? token;

            try
            {
                int limit = Math.Clamp(_options.CurrentValue.Instagram.MaxMediaPerConnection, 1, 50);
                IReadOnlyList<InstagramMediaItem> media = await _api.GetRecentMediaAsync(token, limit, cancellationToken)
                    .ConfigureAwait(false);
                foreach (InstagramMediaItem item in media)
                {
                    item.ConnectionId = connectionId;
                }

                var snapshot = new InstagramFeedSnapshot
                {
                    ConnectionId = connectionId,
                    WebsiteId = connection.WebsiteId,
                    SyncedAt = DateTimeOffset.UtcNow,
                    Items = media,
                    Username = connection.Username,
                    ProfilePictureUrl = connection.ProfilePictureUrl,
                };
                await _store.SaveSnapshotAsync(snapshot, cancellationToken).ConfigureAwait(false);
                _cache.Set(snapshot);

                connection.LastSuccessfulSync = snapshot.SyncedAt;
                connection.Status = InstagramConnectionStatus.Connected;
                connection.LastError = null;
                connection.UpdatedAt = DateTimeOffset.UtcNow;
                await _store.SaveAsync(connection, cancellationToken).ConfigureAwait(false);
                return snapshot;
            }
            catch (InstagramApiException ex) when (ex.StatusCode is 190 or 401 or 403)
            {
                connection.Status = ex.Message.Contains("revok", StringComparison.OrdinalIgnoreCase)
                    ? InstagramConnectionStatus.Revoked
                    : InstagramConnectionStatus.Expired;
                connection.LastError = ex.Message;
                connection.UpdatedAt = DateTimeOffset.UtcNow;
                await _store.SaveAsync(connection, cancellationToken).ConfigureAwait(false);
                _logger.LogWarning("Instagram connection {ConnectionId} auth failed: {Message}", connectionId, ex.Message);
                return await StaleOrNullAsync(connectionId, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is InstagramApiException or HttpRequestException or TaskCanceledException)
            {
                connection.LastError = "Sync failed; serving the last successful feed if available.";
                connection.UpdatedAt = DateTimeOffset.UtcNow;
                await _store.SaveAsync(connection, cancellationToken).ConfigureAwait(false);
                _logger.LogWarning(ex, "Instagram sync failed for {ConnectionId}", connectionId);
                return await StaleOrNullAsync(connectionId, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<InstagramFeedSnapshot?> StaleOrNullAsync(Guid connectionId, CancellationToken cancellationToken)
    {
        InstagramFeedSnapshot? stale = _cache.Get(connectionId)
            ?? await _store.GetSnapshotAsync(connectionId, cancellationToken).ConfigureAwait(false);
        if (stale is null)
        {
            return null;
        }

        TimeSpan retention = TimeSpan.FromHours(Math.Clamp(_options.CurrentValue.Instagram.CacheRetentionHours, 1, 168));
        if (DateTimeOffset.UtcNow - stale.SyncedAt > retention)
        {
            return null;
        }

        _cache.Set(stale);
        return stale;
    }

    private static InstagramFeedSnapshot? Trim(InstagramFeedSnapshot? snapshot, int take)
    {
        if (snapshot is null)
        {
            return null;
        }

        int n = Math.Clamp(take, 1, 50);
        if (snapshot.Items.Count <= n)
        {
            return snapshot;
        }

        return new InstagramFeedSnapshot
        {
            ConnectionId = snapshot.ConnectionId,
            WebsiteId = snapshot.WebsiteId,
            SyncedAt = snapshot.SyncedAt,
            Username = snapshot.Username,
            ProfilePictureUrl = snapshot.ProfilePictureUrl,
            Items = snapshot.Items.Take(n).ToArray(),
        };
    }
}

public interface IInstagramTokenRefresh
{
    Task<string?> EnsureFreshAsync(InstagramConnection connection, string token, CancellationToken cancellationToken = default);
}

public sealed class InstagramTokenRefresh : IInstagramTokenRefresh
{
    private readonly IInstagramApiClient _api;
    private readonly IInstagramTokenService _tokens;
    private readonly IInstagramConnectionStore _store;
    private readonly ILogger<InstagramTokenRefresh> _logger;

    public InstagramTokenRefresh(
        IInstagramApiClient api,
        IInstagramTokenService tokens,
        IInstagramConnectionStore store,
        ILogger<InstagramTokenRefresh> logger)
    {
        _api = api;
        _tokens = tokens;
        _store = store;
        _logger = logger;
    }

    public async Task<string?> EnsureFreshAsync(
        InstagramConnection connection,
        string token,
        CancellationToken cancellationToken = default)
    {
        if (connection.TokenExpiresAt is null)
        {
            return token;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        // Refresh when within 7 days of expiry and the token is at least 24h old (Meta rule).
        if (connection.TokenExpiresAt > now.AddDays(7))
        {
            return token;
        }

        if (connection.CreatedAt > now.AddHours(-24) && connection.UpdatedAt > now.AddHours(-24))
        {
            // Still too young to refresh; Meta rejects refreshes under 24h.
            return token;
        }

        try
        {
            InstagramTokenExchangeResult refreshed = await _api.RefreshLongLivedAsync(token, cancellationToken)
                .ConfigureAwait(false);
            await _tokens.SaveAsync(connection.ConnectionId, refreshed.AccessToken, cancellationToken).ConfigureAwait(false);
            connection.TokenExpiresAt = refreshed.ExpiresAt;
            connection.UpdatedAt = now;
            connection.Status = InstagramConnectionStatus.Connected;
            connection.LastError = null;
            await _store.SaveAsync(connection, cancellationToken).ConfigureAwait(false);
            return refreshed.AccessToken;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Instagram token refresh failed for {ConnectionId}", connection.ConnectionId);
            return token;
        }
    }
}

public interface IInstagramConnectionService
{
    Task<IReadOnlyList<InstagramConnectionSummary>> ListAsync(Guid websiteId, CancellationToken cancellationToken = default);
    Task<InstagramConnectionSummary?> GetAsync(Guid connectionId, Guid websiteId, CancellationToken cancellationToken = default);
    Task<InstagramConnectionSummary> ConnectWithManualTokenAsync(Guid websiteId, string accessToken, CancellationToken cancellationToken = default);
    string CreateOAuthAuthorizeUrl(Guid websiteId, out string state);
    Task<InstagramConnectionSummary> CompleteOAuthAsync(string state, string code, CancellationToken cancellationToken = default);
    Task DisconnectAsync(Guid connectionId, Guid websiteId, CancellationToken cancellationToken = default);
    Task<InstagramConnectionSummary?> RefreshFeedAsync(Guid connectionId, Guid websiteId, CancellationToken cancellationToken = default);
    bool IsOAuthConfigured { get; }
}

public sealed class InstagramConnectionService : IInstagramConnectionService
{
    private readonly IInstagramConnectionStore _store;
    private readonly IInstagramTokenService _tokens;
    private readonly IInstagramApiClient _api;
    private readonly IInstagramFeedService _feed;
    private readonly IInstagramCacheService _cache;
    private readonly IInstagramOAuthStateStore _oauthState;
    private readonly IOptionsMonitor<StarterKitOptions> _options;
    private readonly TimeProvider _time;

    public InstagramConnectionService(
        IInstagramConnectionStore store,
        IInstagramTokenService tokens,
        IInstagramApiClient api,
        IInstagramFeedService feed,
        IInstagramCacheService cache,
        IInstagramOAuthStateStore oauthState,
        IOptionsMonitor<StarterKitOptions> options,
        TimeProvider? time = null)
    {
        _store = store;
        _tokens = tokens;
        _api = api;
        _feed = feed;
        _cache = cache;
        _oauthState = oauthState;
        _options = options;
        _time = time ?? TimeProvider.System;
    }

    public bool IsOAuthConfigured => _options.CurrentValue.Instagram.OAuthConfigured;

    public async Task<IReadOnlyList<InstagramConnectionSummary>> ListAsync(Guid websiteId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<InstagramConnection> connections = await _store.ListAsync(websiteId, cancellationToken).ConfigureAwait(false);
        List<InstagramConnectionSummary> list = [];
        foreach (InstagramConnection c in connections)
        {
            list.Add(await ToSummaryAsync(c, cancellationToken).ConfigureAwait(false));
        }

        return list;
    }

    public async Task<InstagramConnectionSummary?> GetAsync(Guid connectionId, Guid websiteId, CancellationToken cancellationToken = default)
    {
        InstagramConnection? connection = await _store.GetAsync(connectionId, cancellationToken).ConfigureAwait(false);
        if (connection is null || connection.WebsiteId != websiteId)
        {
            return null;
        }

        return await ToSummaryAsync(connection, cancellationToken).ConfigureAwait(false);
    }

    public async Task<InstagramConnectionSummary> ConnectWithManualTokenAsync(
        Guid websiteId,
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accessToken);
        accessToken = accessToken.Trim();

        InstagramAccountInfo account = await _api.GetAccountAsync(accessToken, cancellationToken).ConfigureAwait(false);
        InstagramTokenExchangeResult? longLived = null;
        try
        {
            if (_options.CurrentValue.Instagram.OAuthConfigured)
            {
                longLived = await _api.ExchangeForLongLivedAsync(accessToken, cancellationToken).ConfigureAwait(false);
                accessToken = longLived.AccessToken;
            }
        }
        catch (InstagramApiException)
        {
            // Manual tokens may already be long-lived; keep the provided token.
        }

        DateTimeOffset now = _time.GetUtcNow();
        var connection = new InstagramConnection
        {
            ConnectionId = Guid.NewGuid(),
            WebsiteId = websiteId,
            InstagramAccountId = account.AccountId,
            Username = account.Username,
            DisplayName = account.Name,
            ProfilePictureUrl = account.ProfilePictureUrl,
            TokenSecretReference = "dp:" + Guid.NewGuid().ToString("N"),
            TokenExpiresAt = longLived?.ExpiresAt,
            Status = InstagramConnectionStatus.Connected,
            Mode = "manual",
            CreatedAt = now,
            UpdatedAt = now,
        };

        await _tokens.SaveAsync(connection.ConnectionId, accessToken, cancellationToken).ConfigureAwait(false);
        await _store.SaveAsync(connection, cancellationToken).ConfigureAwait(false);
        await _feed.RefreshAsync(connection.ConnectionId, cancellationToken).ConfigureAwait(false);
        connection = await _store.GetAsync(connection.ConnectionId, cancellationToken).ConfigureAwait(false) ?? connection;
        return await ToSummaryAsync(connection, cancellationToken).ConfigureAwait(false);
    }

    public string CreateOAuthAuthorizeUrl(Guid websiteId, out string state)
    {
        StarterKitInstagramOptions ig = _options.CurrentValue.Instagram;
        if (!ig.OAuthConfigured)
        {
            throw new InvalidOperationException("Instagram OAuth is not configured.");
        }

        state = _oauthState.Create(websiteId);
        return "https://www.instagram.com/oauth/authorize" +
               "?client_id=" + Uri.EscapeDataString(ig.AppId) +
               "&redirect_uri=" + Uri.EscapeDataString(ig.RedirectUri) +
               "&scope=" + Uri.EscapeDataString("instagram_business_basic") +
               "&response_type=code" +
               "&state=" + Uri.EscapeDataString(state);
    }

    public async Task<InstagramConnectionSummary> CompleteOAuthAsync(
        string state,
        string code,
        CancellationToken cancellationToken = default)
    {
        if (!_oauthState.TryConsume(state, out Guid websiteId))
        {
            throw new InstagramApiException(400, "Invalid or expired OAuth state.");
        }

        InstagramTokenExchangeResult shortLived = await _api.ExchangeAuthorizationCodeAsync(code, cancellationToken)
            .ConfigureAwait(false);
        InstagramTokenExchangeResult longLived = await _api.ExchangeForLongLivedAsync(shortLived.AccessToken, cancellationToken)
            .ConfigureAwait(false);
        InstagramAccountInfo account = await _api.GetAccountAsync(longLived.AccessToken, cancellationToken)
            .ConfigureAwait(false);

        DateTimeOffset now = _time.GetUtcNow();
        var connection = new InstagramConnection
        {
            ConnectionId = Guid.NewGuid(),
            WebsiteId = websiteId,
            InstagramAccountId = account.AccountId,
            Username = account.Username,
            DisplayName = account.Name,
            ProfilePictureUrl = account.ProfilePictureUrl,
            TokenSecretReference = "dp:" + Guid.NewGuid().ToString("N"),
            TokenExpiresAt = longLived.ExpiresAt,
            Status = InstagramConnectionStatus.Connected,
            Mode = "oauth",
            CreatedAt = now,
            UpdatedAt = now,
        };

        await _tokens.SaveAsync(connection.ConnectionId, longLived.AccessToken, cancellationToken).ConfigureAwait(false);
        await _store.SaveAsync(connection, cancellationToken).ConfigureAwait(false);
        await _feed.RefreshAsync(connection.ConnectionId, cancellationToken).ConfigureAwait(false);
        connection = await _store.GetAsync(connection.ConnectionId, cancellationToken).ConfigureAwait(false) ?? connection;
        return await ToSummaryAsync(connection, cancellationToken).ConfigureAwait(false);
    }

    public async Task DisconnectAsync(Guid connectionId, Guid websiteId, CancellationToken cancellationToken = default)
    {
        InstagramConnection? connection = await _store.GetAsync(connectionId, cancellationToken).ConfigureAwait(false);
        if (connection is null || connection.WebsiteId != websiteId)
        {
            throw new UnauthorizedAccessException("Instagram connection was not found for this website.");
        }

        await _tokens.DeleteAsync(connectionId, cancellationToken).ConfigureAwait(false);
        await _store.DeleteAsync(connectionId, cancellationToken).ConfigureAwait(false);
        _cache.Remove(connectionId);
    }

    public async Task<InstagramConnectionSummary?> RefreshFeedAsync(
        Guid connectionId,
        Guid websiteId,
        CancellationToken cancellationToken = default)
    {
        InstagramConnection? connection = await _store.GetAsync(connectionId, cancellationToken).ConfigureAwait(false);
        if (connection is null || connection.WebsiteId != websiteId)
        {
            return null;
        }

        await _feed.RefreshAsync(connectionId, cancellationToken).ConfigureAwait(false);
        connection = await _store.GetAsync(connectionId, cancellationToken).ConfigureAwait(false);
        return connection is null ? null : await ToSummaryAsync(connection, cancellationToken).ConfigureAwait(false);
    }

    private async Task<InstagramConnectionSummary> ToSummaryAsync(InstagramConnection connection, CancellationToken cancellationToken)
    {
        string? token = await _tokens.GetAsync(connection.ConnectionId, cancellationToken).ConfigureAwait(false);
        return new InstagramConnectionSummary(
            connection.ConnectionId,
            connection.WebsiteId,
            connection.Username,
            connection.DisplayName,
            connection.ProfilePictureUrl,
            connection.Status,
            connection.TokenExpiresAt,
            connection.LastSuccessfulSync,
            connection.LastError,
            connection.Mode,
            !string.IsNullOrEmpty(token));
    }
}

public interface IInstagramOAuthStateStore
{
    string Create(Guid websiteId);
    bool TryConsume(string state, out Guid websiteId);
}

public sealed class InstagramOAuthStateStore : IInstagramOAuthStateStore
{
    private readonly ConcurrentDictionary<string, (Guid WebsiteId, DateTimeOffset Expires)> _states = new();

    public string Create(Guid websiteId)
    {
        string state = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        _states[state] = (websiteId, DateTimeOffset.UtcNow.AddMinutes(15));
        return state;
    }

    public bool TryConsume(string state, out Guid websiteId)
    {
        websiteId = Guid.Empty;
        if (string.IsNullOrWhiteSpace(state) || !_states.TryRemove(state, out (Guid WebsiteId, DateTimeOffset Expires) entry))
        {
            return false;
        }

        if (entry.Expires < DateTimeOffset.UtcNow)
        {
            return false;
        }

        websiteId = entry.WebsiteId;
        return true;
    }
}

/// <summary>Background sync on the scheduling / single server only — avoids duplicate refreshes in a load-balanced farm.</summary>
public sealed class InstagramFeedSyncHostedService : BackgroundService
{
    private readonly IServiceProvider _services;
    private readonly IServerRoleAccessor _roles;
    private readonly IOptionsMonitor<StarterKitOptions> _options;
    private readonly ILogger<InstagramFeedSyncHostedService> _logger;

    public InstagramFeedSyncHostedService(
        IServiceProvider services,
        IServerRoleAccessor roles,
        IOptionsMonitor<StarterKitOptions> options,
        ILogger<InstagramFeedSyncHostedService> logger)
    {
        _services = services;
        _roles = roles;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(45), stoppingToken).ConfigureAwait(false);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (_roles.CurrentServerRole is ServerRole.SchedulingPublisher or ServerRole.Single)
                {
                    await SyncAllAsync(stoppingToken).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Instagram feed sync cycle failed.");
            }

            int minutes = Math.Clamp(_options.CurrentValue.Instagram.SyncIntervalMinutes, 15, 24 * 60);
            await Task.Delay(TimeSpan.FromMinutes(minutes), stoppingToken).ConfigureAwait(false);
        }
    }

    private async Task SyncAllAsync(CancellationToken cancellationToken)
    {
        using IServiceScope scope = _services.CreateScope();
        InstagramConnectionStore store = scope.ServiceProvider.GetRequiredService<InstagramConnectionStore>();
        IInstagramFeedService feed = scope.ServiceProvider.GetRequiredService<IInstagramFeedService>();

        IReadOnlyList<InstagramConnection> all = await store.ListAllInternalAsync(cancellationToken).ConfigureAwait(false);
        foreach (InstagramConnection connection in all.Where(c => c.Status is InstagramConnectionStatus.Connected or InstagramConnectionStatus.Error))
        {
            try
            {
                await feed.RefreshAsync(connection.ConnectionId, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Instagram sync skipped for {ConnectionId}", connection.ConnectionId);
            }
        }
    }
}
