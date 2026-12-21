using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core.Services;
using UMBFY.Umbraco.StarterKit.Instagram;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// 0.104 Instagram shared storage: connections, tokens and snapshots in the site database, so every node of a
/// multi-server install sees the same state, plus the one-time import of a file-backed install.
/// </summary>
public sealed class Sk104InstagramSharedStorageTests : IDisposable
{
    private readonly string _root;
    private readonly HostEnvironmentStub _env;

    public Sk104InstagramSharedStorageTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "umbfy-ig-db-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _env = new HostEnvironmentStub(_root);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void StorageDefaultsToTheDatabase_SoAMultiServerInstallSharesIt()
    {
        Assert.Equal(InstagramStorageMode.Database, new StarterKitInstagramOptions().Storage);
    }

    [Fact]
    public async Task TokensAreEncryptedInTheDatabase_AndNeverStoredAsPlaintext()
    {
        FakeKeyValueService keyValues = new();
        IDataProtectionProvider protection = DataProtectionProvider.Create("UMBFY.Tests.Instagram.Db");
        DatabaseInstagramTokenService tokens = new(protection, keyValues, NullLogger<DatabaseInstagramTokenService>.Instance);
        Guid id = Guid.NewGuid();
        const string secret = "IGQVJ.db-token-value-never-log";

        await tokens.SaveAsync(id, secret);

        Assert.DoesNotContain(secret, string.Join('\n', keyValues.Values.Values), StringComparison.Ordinal);
        Assert.Equal(secret, await tokens.GetAsync(id));

        await tokens.DeleteAsync(id);
        Assert.Null(await tokens.GetAsync(id));
    }

    [Fact]
    public async Task ATokenWrittenByOneNodeIsReadableByAnotherSharingTheKeyRing_AndNotByAnother()
    {
        FakeKeyValueService shared = new();
        IDataProtectionProvider keyRing = DataProtectionProvider.Create("UMBFY.Tests.Instagram.Db");
        Guid id = Guid.NewGuid();
        const string secret = "IGQVJ.shared-ring";

        await new DatabaseInstagramTokenService(keyRing, shared, NullLogger<DatabaseInstagramTokenService>.Instance)
            .SaveAsync(id, secret);

        // A second node against the same database and the same Data Protection keys.
        DatabaseInstagramTokenService second = new(keyRing, shared, NullLogger<DatabaseInstagramTokenService>.Instance);
        Assert.Equal(secret, await second.GetAsync(id));

        // A node whose key ring is not shared reads nothing rather than throwing.
        DatabaseInstagramTokenService unshared = new(
            DataProtectionProvider.Create("UMBFY.Tests.Instagram.Other"),
            shared,
            NullLogger<DatabaseInstagramTokenService>.Instance);
        Assert.Null(await unshared.GetAsync(id));
    }

    [Fact]
    public async Task ConnectionsAndSnapshotsSurviveInTheDatabase_AndRoundTrip()
    {
        FakeKeyValueService keyValues = new();
        DatabaseInstagramConnectionStore store = new(keyValues, TimeProvider.System);
        Guid website = Guid.NewGuid();
        InstagramConnection connection = Connection(website, "umbfy");

        await store.SaveAsync(connection);

        Assert.Equal(connection.ConnectionId, (await store.GetAsync(connection.ConnectionId))!.ConnectionId);
        Assert.Single(await store.ListAsync(website));
        Assert.Empty(await store.ListAsync(Guid.NewGuid()));
        Assert.Single(await store.ListAllInternalAsync());

        await store.SaveSnapshotAsync(Snapshot(connection));
        Assert.Single((await store.GetSnapshotAsync(connection.ConnectionId))!.Items);

        await store.DeleteSnapshotAsync(connection.ConnectionId);
        Assert.Null(await store.GetSnapshotAsync(connection.ConnectionId));

        await store.DeleteAsync(connection.ConnectionId);
        Assert.Empty(await store.ListAllInternalAsync());
    }

    [Fact]
    public async Task AnotherNodesWriteBecomesVisible_BecauseTheRenderCacheIsRefreshed()
    {
        FakeKeyValueService shared = new();
        DatabaseInstagramConnectionStore nodeA = new(shared, TimeProvider.System);
        DatabaseInstagramConnectionStore nodeB = new(shared, TimeProvider.System);
        Guid website = Guid.NewGuid();

        // Node B renders first, so its cache says there is nothing.
        Assert.Empty(nodeB.ListCached(website));

        InstagramConnection connection = Connection(website, "second-node");
        await nodeA.SaveAsync(connection);

        // The render cache is only refreshed on an interval, so prove the shared value is there to be read.
        Assert.Single(await nodeB.ListAsync(website));
        Assert.Equal("second-node", nodeB.FindCached(connection.ConnectionId)!.Username);
    }

    [Fact]
    public void AnUnreadableStoredValueNeverThrowsOnARenderPath()
    {
        FakeKeyValueService keyValues = new();
        keyValues.SetValue(InstagramStateKeysForTests.Connections, "{not json");
        keyValues.SetValue(InstagramStateKeysForTests.Snapshot(Guid.Empty), "{not json");
        DatabaseInstagramConnectionStore store = new(keyValues, TimeProvider.System);

        Assert.Empty(store.ListCached(Guid.NewGuid()));
        Assert.Null(store.FindCached(Guid.NewGuid()));
        Assert.Null(store.ReadSnapshot(Guid.Empty));
    }

    [Fact]
    public async Task AFileBackedInstallIsImportedOnce_AndItsFilesAreLeftInPlace()
    {
        FakeKeyValueService keyValues = new();
        IDataProtectionProvider protection = DataProtectionProvider.Create("UMBFY.Tests.Instagram.Import");
        Guid website = Guid.NewGuid();

        // Write the state exactly as the file-backed store would.
        InstagramConnectionStore files = new(_env);
        InstagramConnection connection = Connection(website, "from-disk");
        await files.SaveAsync(connection);
        await files.SaveSnapshotAsync(Snapshot(connection));
        await new InstagramTokenService(protection, _env, NullLogger<InstagramTokenService>.Instance)
            .SaveAsync(connection.ConnectionId, "IGQVJ.on-disk");

        int moved = await Importer(keyValues).ImportAsync();
        Assert.Equal(1, moved);

        // Everything the site needs is now in the database, and still on disk, so reverting the option works.
        DatabaseInstagramConnectionStore database = new(keyValues, TimeProvider.System);
        Assert.Single(await database.ListAsync(website));
        Assert.NotNull(await database.GetSnapshotAsync(connection.ConnectionId));
        Assert.Equal(
            "IGQVJ.on-disk",
            await new DatabaseInstagramTokenService(protection, keyValues, NullLogger<DatabaseInstagramTokenService>.Instance)
                .GetAsync(connection.ConnectionId));
        Assert.True(File.Exists(Path.Combine(_root, "umbraco", "Data", "UMBFY.StarterKit", "instagram", "connections.json")));

        // Running again moves nothing: the import is idempotent.
        Assert.Equal(0, await Importer(keyValues).ImportAsync());
    }

    [Fact]
    public async Task TheImportNeverOverwritesConnectionsAlreadyInTheDatabase()
    {
        FakeKeyValueService keyValues = new();
        Guid website = Guid.NewGuid();
        DatabaseInstagramConnectionStore database = new(keyValues, TimeProvider.System);
        await database.SaveAsync(Connection(website, "already-here"));

        // There is state on disk too, from before the site was moved to the database.
        await new InstagramConnectionStore(_env).SaveAsync(Connection(website, "from-disk"));

        Assert.Equal(0, await Importer(keyValues).ImportAsync());
        Assert.Equal("already-here", Assert.Single(await database.ListAsync(website)).Username);
    }

    [Fact]
    public async Task TheImportDoesNothingWhenTheSiteIsConfiguredForFiles()
    {
        FakeKeyValueService keyValues = new();
        await new InstagramConnectionStore(_env).SaveAsync(Connection(Guid.NewGuid(), "from-disk"));

        Assert.Equal(0, await Importer(keyValues, InstagramStorageMode.FileSystem).ImportAsync());
        Assert.Empty(keyValues.Values);
    }

    private InstagramStateImporter Importer(
        IKeyValueService keyValues,
        InstagramStorageMode mode = InstagramStorageMode.Database)
    {
        StarterKitInstagramOptions options = new() { Storage = mode };
        return new InstagramStateImporter(
            keyValues,
            new FileSystemInstagramStateReader(_env),
            new InstagramOptionsMonitorStub(options),
            NullLogger<InstagramStateImporter>.Instance);
    }

    private static InstagramConnection Connection(Guid websiteId, string username) => new()
    {
        ConnectionId = Guid.NewGuid(),
        WebsiteId = websiteId,
        InstagramAccountId = "17841400000000000",
        Username = username,
        Status = InstagramConnectionStatus.Connected,
        Mode = "manual",
        TokenExpiresAt = DateTimeOffset.UtcNow.AddDays(50),
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    private static InstagramFeedSnapshot Snapshot(InstagramConnection connection) => new()
    {
        ConnectionId = connection.ConnectionId,
        WebsiteId = connection.WebsiteId,
        SyncedAt = DateTimeOffset.UtcNow,
        Username = connection.Username,
        Items =
        [
            new InstagramMediaItem
            {
                Id = "1",
                ConnectionId = connection.ConnectionId,
                MediaType = InstagramMediaType.Image,
                MediaUrl = "https://example.test/1.jpg",
                Permalink = "https://www.instagram.com/p/1/",
                Timestamp = DateTimeOffset.UtcNow,
            },
        ],
    };

    /// <summary>Mirrors the internal key names, so a change to them breaks this test rather than a customer's site.</summary>
    private static class InstagramStateKeysForTests
    {
        public const string Connections = "Umbfy.StarterKit.Instagram.Connections";

        public static string Snapshot(Guid connectionId) =>
            "Umbfy.StarterKit.Instagram.Snapshot." + connectionId.ToString("N");
    }

    private sealed class InstagramOptionsMonitorStub(StarterKitInstagramOptions value)
        : IOptionsMonitor<StarterKitInstagramOptions>
    {
        public StarterKitInstagramOptions CurrentValue { get; } = value;

        public StarterKitInstagramOptions Get(string? name) => CurrentValue;

        public IDisposable? OnChange(Action<StarterKitInstagramOptions, string?> listener) => null;
    }

    private sealed class FakeKeyValueService : IKeyValueService
    {
        public Dictionary<string, string> Values { get; } = [];

        public string? GetValue(string key) => Values.TryGetValue(key, out string? value) ? value : null;

        public IReadOnlyDictionary<string, string?>? FindByKeyPrefix(string keyPrefix) =>
            Values.Where(p => p.Key.StartsWith(keyPrefix, StringComparison.Ordinal))
                .ToDictionary(p => p.Key, p => (string?)p.Value);

        public void SetValue(string key, string value) => Values[key] = value;

        public void SetValue(string key, string originalValue, string newValue)
        {
            if (GetValue(key) == originalValue)
            {
                Values[key] = newValue;
            }
        }

        public bool TrySetValue(string key, string originalValue, string newValue)
        {
            if (GetValue(key) != originalValue)
            {
                return false;
            }

            Values[key] = newValue;
            return true;
        }
    }

    private sealed class HostEnvironmentStub(string root) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "tests";
        public string ContentRootPath { get; set; } = root;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
