using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Resources;

namespace UMBFY.Umbraco.Collaboration.Infrastructure;

/// <summary>
/// Redis-backed ephemeral presence store for load-balanced Umbraco nodes.
/// Domain/Presence remain Redis-free; this type lives at the infrastructure edge.
/// </summary>
public sealed class RedisPresenceStore : IPresenceStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private static readonly LuaScript UpsertScript = LuaScript.Prepare("""
local sessionKey = @sessionKey
local sessionsKey = @sessionsKey
local userPrefix = @userPrefix
local resourcePrefix = @resourcePrefix
local payload = @payload
local ttl = tonumber(@ttl)
local connectionId = @connectionId
local userKey = @userKey
local resourceKey = @resourceKey

local existing = redis.call('GET', sessionKey)
local oldUserKey = ''
local oldResourceKey = ''
if existing then
  local ok, decoded = pcall(cjson.decode, existing)
  if not ok then
    return -1
  end
  oldUserKey = decoded['userKey'] or ''
  if oldUserKey ~= '' and oldUserKey ~= userKey then
    return 0
  end
  oldResourceKey = decoded['resourceKey'] or ''
end

redis.call('SET', sessionKey, payload, 'EX', ttl)
redis.call('SADD', sessionsKey, connectionId)
redis.call('SADD', userPrefix .. userKey, connectionId)

if oldUserKey ~= '' and oldUserKey ~= userKey then
  redis.call('SREM', userPrefix .. oldUserKey, connectionId)
end

if oldResourceKey ~= '' and oldResourceKey ~= resourceKey then
  redis.call('SREM', resourcePrefix .. oldResourceKey, connectionId)
end

if resourceKey ~= '' then
  redis.call('SADD', resourcePrefix .. resourceKey, connectionId)
end

return 1
""");

    private static readonly LuaScript RemoveScript = LuaScript.Prepare("""
local sessionKey = @sessionKey
local sessionsKey = @sessionsKey
local userPrefix = @userPrefix
local resourcePrefix = @resourcePrefix
local connectionId = @connectionId

local existing = redis.call('GET', sessionKey)
if not existing then
  redis.call('SREM', sessionsKey, connectionId)
  return nil
end

local ok, decoded = pcall(cjson.decode, existing)
local userKey = ''
local resourceKey = ''
if ok then
  userKey = decoded['userKey'] or ''
  resourceKey = decoded['resourceKey'] or ''
end

redis.call('DEL', sessionKey)
redis.call('SREM', sessionsKey, connectionId)
if userKey ~= '' then
  redis.call('SREM', userPrefix .. userKey, connectionId)
end
if resourceKey ~= '' then
  redis.call('SREM', resourcePrefix .. resourceKey, connectionId)
end

return existing
""");

    private readonly ICollaborationRedisConnection _redis;
    private readonly PresenceOptions _presenceOptions;
    private readonly ILogger<RedisPresenceStore> _logger;
    private readonly string _prefix;

    public RedisPresenceStore(
        ICollaborationRedisConnection redis,
        IOptions<PresenceOptions> presenceOptions,
        ILogger<RedisPresenceStore> logger)
    {
        _redis = redis ?? throw new ArgumentNullException(nameof(redis));
        ArgumentNullException.ThrowIfNull(presenceOptions);
        _presenceOptions = presenceOptions.Value;
        _presenceOptions.Validate();
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _prefix = _redis.KeyPrefix;
    }

    public Task<PresenceStatus?> GetAsync(PresenceContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        if (context.Status.Resource is null)
        {
            return Task.FromResult<PresenceStatus?>(null);
        }

        IReadOnlyList<PresenceSession> sessions = GetSessionsForResourceAsync(
                context.Status.Resource.Key,
                cancellationToken)
            .GetAwaiter()
            .GetResult();

        return Task.FromResult<PresenceStatus?>(sessions.Count == 0 ? null : context.Status);
    }

    public Task UpsertSessionAsync(PresenceSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        cancellationToken.ThrowIfCancellationRequested();

        IDatabase? db = _redis.TryGetDatabase();
        if (db is null)
        {
            return Task.CompletedTask;
        }

        try
        {
            SessionRecord record = SessionRecord.FromSession(session, _redis.NodeId);
            string payload = JsonSerializer.Serialize(record, JsonOptions);
            int ttlSeconds = ComputeTtlSeconds();

            RedisResult result = UpsertScript.Evaluate(
                db,
                new
                {
                    sessionKey = SessionKey(session.ConnectionId),
                    sessionsKey = SessionsIndexKey(),
                    userPrefix = UserIndexPrefix(),
                    resourcePrefix = ResourceIndexPrefix(),
                    payload,
                    ttl = ttlSeconds,
                    connectionId = session.ConnectionId,
                    userKey = session.UserKey,
                    resourceKey = session.CurrentResource?.ResourceKey ?? string.Empty,
                });

            long code = (long)result;
            if (code == 0)
            {
                _logger.LogWarning(
                    "Rejected Collaboration session upsert for connection {ConnectionId}: ownership mismatch.",
                    session.ConnectionId);
            }
        }
        catch (Exception ex) when (CollaborationRedisConnection.IsRedisFailure(ex))
        {
            _logger.LogWarning(ex, "UMBFY Collaboration Redis upsert failed; presence degraded.");
        }

        return Task.CompletedTask;
    }

    public Task<PresenceSession?> FindByConnectionIdAsync(string connectionId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return Task.FromResult<PresenceSession?>(null);
        }

        IDatabase? db = _redis.TryGetDatabase();
        if (db is null)
        {
            return Task.FromResult<PresenceSession?>(null);
        }

        try
        {
            RedisValue value = db.StringGet(SessionKey(connectionId));
            if (value.IsNullOrEmpty)
            {
                CleanupStaleIndexes(db, connectionId, userKey: null, resourceKey: null);
                return Task.FromResult<PresenceSession?>(null);
            }

            return Task.FromResult(DeserializeSession(value!));
        }
        catch (Exception ex) when (CollaborationRedisConnection.IsRedisFailure(ex))
        {
            _logger.LogWarning(ex, "UMBFY Collaboration Redis find failed; presence degraded.");
            return Task.FromResult<PresenceSession?>(null);
        }
    }

    public Task<IReadOnlyList<PresenceSession>> GetSessionsForUserAsync(
        string userKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(userKey))
        {
            return Task.FromResult<IReadOnlyList<PresenceSession>>(Array.Empty<PresenceSession>());
        }

        IDatabase? db = _redis.TryGetDatabase();
        if (db is null)
        {
            return Task.FromResult<IReadOnlyList<PresenceSession>>(Array.Empty<PresenceSession>());
        }

        try
        {
            return Task.FromResult<IReadOnlyList<PresenceSession>>(
                LoadFromIndex(db, UserIndexKey(userKey), expectedResourceKey: null));
        }
        catch (Exception ex) when (CollaborationRedisConnection.IsRedisFailure(ex))
        {
            _logger.LogWarning(ex, "UMBFY Collaboration Redis user lookup failed; presence degraded.");
            return Task.FromResult<IReadOnlyList<PresenceSession>>(Array.Empty<PresenceSession>());
        }
    }

    public Task<IReadOnlyList<PresenceSession>> GetSessionsForResourceAsync(
        string resourceKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(resourceKey))
        {
            return Task.FromResult<IReadOnlyList<PresenceSession>>(Array.Empty<PresenceSession>());
        }

        IDatabase? db = _redis.TryGetDatabase();
        if (db is null)
        {
            return Task.FromResult<IReadOnlyList<PresenceSession>>(Array.Empty<PresenceSession>());
        }

        try
        {
            return Task.FromResult<IReadOnlyList<PresenceSession>>(
                LoadFromIndex(db, ResourceIndexKey(resourceKey), expectedResourceKey: resourceKey));
        }
        catch (Exception ex) when (CollaborationRedisConnection.IsRedisFailure(ex))
        {
            _logger.LogWarning(ex, "UMBFY Collaboration Redis resource lookup failed; presence degraded.");
            return Task.FromResult<IReadOnlyList<PresenceSession>>(Array.Empty<PresenceSession>());
        }
    }

    public Task<IReadOnlyList<PresenceSession>> GetAllSessionsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IDatabase? db = _redis.TryGetDatabase();
        if (db is null)
        {
            return Task.FromResult<IReadOnlyList<PresenceSession>>(Array.Empty<PresenceSession>());
        }

        try
        {
            return Task.FromResult<IReadOnlyList<PresenceSession>>(
                LoadFromIndex(db, SessionsIndexKey(), expectedResourceKey: null));
        }
        catch (Exception ex) when (CollaborationRedisConnection.IsRedisFailure(ex))
        {
            _logger.LogWarning(ex, "UMBFY Collaboration Redis snapshot failed; presence degraded.");
            return Task.FromResult<IReadOnlyList<PresenceSession>>(Array.Empty<PresenceSession>());
        }
    }

    public Task<PresenceSession?> RemoveByConnectionIdAsync(
        string connectionId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return Task.FromResult<PresenceSession?>(null);
        }

        IDatabase? db = _redis.TryGetDatabase();
        if (db is null)
        {
            return Task.FromResult<PresenceSession?>(null);
        }

        try
        {
            RedisResult result = RemoveScript.Evaluate(
                db,
                new
                {
                    sessionKey = SessionKey(connectionId),
                    sessionsKey = SessionsIndexKey(),
                    userPrefix = UserIndexPrefix(),
                    resourcePrefix = ResourceIndexPrefix(),
                    connectionId,
                });

            if (result.IsNull)
            {
                return Task.FromResult<PresenceSession?>(null);
            }

            return Task.FromResult(DeserializeSession((string)result!));
        }
        catch (Exception ex) when (CollaborationRedisConnection.IsRedisFailure(ex))
        {
            _logger.LogWarning(ex, "UMBFY Collaboration Redis remove failed; presence degraded.");
            return Task.FromResult<PresenceSession?>(null);
        }
    }

    public Task<IReadOnlyList<PresenceSession>> RemoveExpiredAsync(
        DateTimeOffset utcNow,
        TimeSpan sessionExpiresAfter,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (sessionExpiresAfter <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(sessionExpiresAfter));
        }

        IDatabase? db = _redis.TryGetDatabase();
        if (db is null)
        {
            return Task.FromResult<IReadOnlyList<PresenceSession>>(Array.Empty<PresenceSession>());
        }

        try
        {
            DateTimeOffset threshold = utcNow - sessionExpiresAfter;
            RedisValue[] members = db.SetMembers(SessionsIndexKey());
            List<PresenceSession> removed = new();

            foreach (RedisValue member in members)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string connectionId = member!;
                RedisValue value = db.StringGet(SessionKey(connectionId));
                if (value.IsNullOrEmpty)
                {
                    CleanupStaleIndexes(db, connectionId, userKey: null, resourceKey: null);
                    continue;
                }

                PresenceSession? session = DeserializeSession(value!);
                if (session is null)
                {
                    db.KeyDelete(SessionKey(connectionId));
                    CleanupStaleIndexes(db, connectionId, userKey: null, resourceKey: null);
                    continue;
                }

                if (session.LastSeenAt >= threshold)
                {
                    continue;
                }

                PresenceSession? deleted = RemoveByConnectionIdAsync(connectionId, cancellationToken)
                    .GetAwaiter()
                    .GetResult();
                if (deleted is not null)
                {
                    removed.Add(deleted);
                }
            }

            return Task.FromResult<IReadOnlyList<PresenceSession>>(removed);
        }
        catch (Exception ex) when (CollaborationRedisConnection.IsRedisFailure(ex))
        {
            _logger.LogWarning(ex, "UMBFY Collaboration Redis expiry sweep failed; presence degraded.");
            return Task.FromResult<IReadOnlyList<PresenceSession>>(Array.Empty<PresenceSession>());
        }
    }

    private List<PresenceSession> LoadFromIndex(IDatabase db, RedisKey indexKey, string? expectedResourceKey)
    {
        RedisValue[] members = db.SetMembers(indexKey);
        List<PresenceSession> sessions = new(members.Length);

        foreach (RedisValue member in members)
        {
            string connectionId = member!;
            RedisValue value = db.StringGet(SessionKey(connectionId));
            if (value.IsNullOrEmpty)
            {
                db.SetRemove(indexKey, connectionId);
                continue;
            }

            PresenceSession? session = DeserializeSession(value!);
            if (session is null)
            {
                db.SetRemove(indexKey, connectionId);
                continue;
            }

            if (expectedResourceKey is not null
                && (session.CurrentResource is null
                    || !string.Equals(
                        session.CurrentResource.ResourceKey,
                        expectedResourceKey,
                        StringComparison.OrdinalIgnoreCase)))
            {
                db.SetRemove(indexKey, connectionId);
                continue;
            }

            sessions.Add(session);
        }

        return sessions;
    }

    private void CleanupStaleIndexes(IDatabase db, string connectionId, string? userKey, string? resourceKey)
    {
        db.SetRemove(SessionsIndexKey(), connectionId);
        if (!string.IsNullOrWhiteSpace(userKey))
        {
            db.SetRemove(UserIndexKey(userKey), connectionId);
        }

        if (!string.IsNullOrWhiteSpace(resourceKey))
        {
            db.SetRemove(ResourceIndexKey(resourceKey), connectionId);
        }
    }

    private int ComputeTtlSeconds()
    {
        // Logical expiry is LastSeenAt-driven so cleanup can emit Offline events.
        // Redis TTL is a grace safety net so crashed nodes cannot leave permanent ghosts.
        TimeSpan ttl = _presenceOptions.SessionExpiresAfter + _presenceOptions.CleanupInterval + _presenceOptions.CleanupInterval;
        int seconds = (int)Math.Ceiling(ttl.TotalSeconds);
        return Math.Max(seconds, 30);
    }

    private RedisKey SessionKey(string connectionId) => _prefix + "session:" + connectionId;

    private RedisKey SessionsIndexKey() => _prefix + "sessions";

    private string UserIndexPrefix() => _prefix + "user:";

    private string ResourceIndexPrefix() => _prefix + "resource:";

    private RedisKey UserIndexKey(string userKey) => UserIndexPrefix() + userKey;

    private RedisKey ResourceIndexKey(string resourceKey) => ResourceIndexPrefix() + resourceKey;

    private static PresenceSession? DeserializeSession(string json)
    {
        SessionRecord? record = JsonSerializer.Deserialize<SessionRecord>(json, JsonOptions);
        return record?.ToSession();
    }

    private sealed class SessionRecord
    {
        public string SessionId { get; set; } = string.Empty;
        public string ConnectionId { get; set; } = string.Empty;
        public string UserKey { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string ConnectedAt { get; set; } = string.Empty;
        public string LastSeenAt { get; set; } = string.Empty;
        public string LastActiveAt { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public string? ResourceKey { get; set; }
        public string? ResourceDisplayName { get; set; }
        public string ResourceActivity { get; set; } = nameof(Presence.ResourceActivity.Viewing);
        public string? BaselineRevision { get; set; }
        public string? LastKnownLatestRevision { get; set; }
        public bool ConflictDetectionAvailable { get; set; }
        public string ConflictState { get; set; } = nameof(Presence.ConflictState.None);
        public string? OwningNodeId { get; set; }

        public static SessionRecord FromSession(PresenceSession session, string owningNodeId) =>
            new()
            {
                SessionId = session.SessionId,
                ConnectionId = session.ConnectionId,
                UserKey = session.UserKey,
                DisplayName = session.User.DisplayName,
                ConnectedAt = session.ConnectedAt.ToString("O", CultureInfo.InvariantCulture),
                LastSeenAt = session.LastSeenAt.ToString("O", CultureInfo.InvariantCulture),
                LastActiveAt = session.LastActiveAt.ToString("O", CultureInfo.InvariantCulture),
                IsActive = session.IsActive,
                ResourceKey = session.CurrentResource?.ResourceKey,
                ResourceDisplayName = session.CurrentResource?.DisplayName,
                ResourceActivity = session.ResourceActivity.ToString(),
                BaselineRevision = session.BaselineRevision?.Value,
                LastKnownLatestRevision = session.LastKnownLatestRevision?.Value,
                ConflictDetectionAvailable = session.ConflictDetectionAvailable,
                ConflictState = session.ConflictState.ToString(),
                OwningNodeId = owningNodeId,
            };

        public PresenceSession? ToSession()
        {
            if (string.IsNullOrWhiteSpace(SessionId)
                || string.IsNullOrWhiteSpace(ConnectionId)
                || string.IsNullOrWhiteSpace(UserKey)
                || string.IsNullOrWhiteSpace(DisplayName)
                || !DateTimeOffset.TryParse(ConnectedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset connectedAt)
                || !DateTimeOffset.TryParse(LastSeenAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset lastSeenAt)
                || !DateTimeOffset.TryParse(LastActiveAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset lastActiveAt))
            {
                return null;
            }

            PresenceSession session = new(
                SessionId,
                new CollaborationUser(UserKey, DisplayName),
                ConnectionId,
                connectedAt,
                lastSeenAt,
                lastActiveAt,
                IsActive);

            if (!string.IsNullOrWhiteSpace(ResourceKey))
            {
                try
                {
                    CollaborationResource resource = CollaborationResource.Parse(ResourceKey);
                    session.SetCurrentResource(new ResolvedResourcePresence(resource, ResourceDisplayName));
                }
                catch (FormatException)
                {
                    return session;
                }

                ResourceActivity activity = Enum.TryParse(ResourceActivity, ignoreCase: true, out ResourceActivity parsedActivity)
                    ? parsedActivity
                    : Presence.ResourceActivity.Viewing;
                ConflictState conflict = Enum.TryParse(ConflictState, ignoreCase: true, out ConflictState parsedConflict)
                    ? parsedConflict
                    : Presence.ConflictState.None;

                session.RestoreDistributedState(
                    activity,
                    Domain.ResourceRevision.TryCreate(BaselineRevision),
                    Domain.ResourceRevision.TryCreate(LastKnownLatestRevision),
                    ConflictDetectionAvailable,
                    conflict);
            }

            return session;
        }
    }
}
