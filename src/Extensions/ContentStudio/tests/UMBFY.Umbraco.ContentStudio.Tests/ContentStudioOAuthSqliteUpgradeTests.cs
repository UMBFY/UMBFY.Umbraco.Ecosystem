using Microsoft.Data.Sqlite;
using UMBFY.Umbraco.ContentStudio.Persistence;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>
/// Proves the M3.9.2 SQLite-safe NOT NULL column expansions used when upgrading past apply-revert-v1
/// preserve populated AI connection / credential rows (the failure mode that blocked host upgrades).
/// </summary>
public sealed class ContentStudioOAuthSqliteUpgradeTests : IDisposable
{
    private readonly SqliteConnection _connection;

    public ContentStudioOAuthSqliteUpgradeTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
    }

    public void Dispose() => _connection.Dispose();

    [Fact]
    public void Sqlite_AddNotNullGuidColumn_PreservesExistingAiConnectionRows()
    {
        string table = ContentStudioPersistenceConstants.AiConnectionTableName;
        Execute($"""
            CREATE TABLE [{table}] (
              [id] TEXT NOT NULL PRIMARY KEY,
              [displayName] TEXT NOT NULL,
              [providerId] TEXT NOT NULL,
              [revision] INTEGER NOT NULL
            );
            """);

        Guid id = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        Execute($"INSERT INTO [{table}] ([id],[displayName],[providerId],[revision]) VALUES ('{id:D}','Pilot Conn','openai',3);");

        // The real upgrade runs in ContentStudioDatabaseHostTests; this pins the SQLite rule that it relies on.
        Execute($"ALTER TABLE [{table}] ADD COLUMN [ownerUserKey] TEXT NOT NULL DEFAULT '{Guid.Empty:D}'");
        Execute($"ALTER TABLE [{table}] ADD COLUMN [oauthTokenRevision] INTEGER NOT NULL DEFAULT 0");

        using var cmd = _connection.CreateCommand();
        cmd.CommandText = $"SELECT [displayName],[revision],[ownerUserKey],[oauthTokenRevision] FROM [{table}] WHERE [id] = '{id:D}'";
        using SqliteDataReader reader = cmd.ExecuteReader();
        Assert.True(reader.Read());
        Assert.Equal("Pilot Conn", reader.GetString(0));
        Assert.Equal(3, reader.GetInt32(1));
        Assert.Equal(Guid.Empty.ToString("D"), reader.GetString(2));
        Assert.Equal(0, reader.GetInt32(3));
        Assert.False(reader.Read());
    }

    [Fact]
    public void Sqlite_AddNotNullColumns_OnCredentialAndTransactionTables_SucceedsWithRows()
    {
        string credentials = ContentStudioPersistenceConstants.AiCredentialTableName;
        string transactions = ContentStudioPersistenceConstants.AiOAuthTransactionTableName;

        Execute($"""
            CREATE TABLE [{credentials}] (
              [id] TEXT NOT NULL PRIMARY KEY,
              [connectionId] TEXT NOT NULL,
              [revision] INTEGER NOT NULL
            );
            """);
        Execute($"""
            CREATE TABLE [{transactions}] (
              [id] TEXT NOT NULL PRIMARY KEY,
              [state] TEXT NOT NULL
            );
            """);

        Execute($"INSERT INTO [{credentials}] ([id],[connectionId],[revision]) VALUES ('{Guid.NewGuid():D}','{Guid.NewGuid():D}',2);");
        Execute($"INSERT INTO [{transactions}] ([id],[state]) VALUES ('{Guid.NewGuid():D}','abc');");

        Execute($"ALTER TABLE [{credentials}] ADD COLUMN [oauthTokenRevision] INTEGER NOT NULL DEFAULT 0");
        Execute($"ALTER TABLE [{credentials}] ADD COLUMN [refreshLeaseExpiresUtc] TEXT NOT NULL DEFAULT '0001-01-01 00:00:00'");
        Execute($"ALTER TABLE [{credentials}] ADD COLUMN [refreshLeaseOwner] TEXT NOT NULL DEFAULT '{Guid.Empty:D}'");
        Execute($"ALTER TABLE [{transactions}] ADD COLUMN [requireIdToken] INTEGER NOT NULL DEFAULT 1");
        Execute($"ALTER TABLE [{transactions}] ADD COLUMN [oidcMetadataAddress] TEXT NOT NULL DEFAULT ''");
        Execute($"ALTER TABLE [{transactions}] ADD COLUMN [expectedConnectionRevision] INTEGER NOT NULL DEFAULT 0");
        Execute($"ALTER TABLE [{transactions}] ADD COLUMN [expectedCredentialRevision] INTEGER NOT NULL DEFAULT 0");
        Execute($"ALTER TABLE [{transactions}] ADD COLUMN [expectedOAuthTokenRevision] INTEGER NOT NULL DEFAULT 0");

        Assert.Equal(1L, Scalar($"SELECT COUNT(*) FROM [{credentials}]"));
        Assert.Equal(1L, Scalar($"SELECT COUNT(*) FROM [{transactions}]"));
        Assert.Equal(0L, Scalar($"SELECT [oauthTokenRevision] FROM [{credentials}] LIMIT 1"));
        Assert.Equal(1L, Scalar($"SELECT [requireIdToken] FROM [{transactions}] LIMIT 1"));
    }

    [Fact]
    public void Sqlite_AddNotNullWithoutDefault_FailsOnPopulatedTable()
    {
        // Documents the SQLite limitation the migration helper avoids.
        Execute("CREATE TABLE [demo] ([id] TEXT NOT NULL PRIMARY KEY);");
        Execute($"INSERT INTO [demo] ([id]) VALUES ('{Guid.NewGuid():D}');");

        SqliteException ex = Assert.Throws<SqliteException>(() =>
            Execute("ALTER TABLE [demo] ADD COLUMN [ownerUserKey] TEXT NOT NULL"));
        Assert.Contains("NOT NULL", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    private void Execute(string sql)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private long Scalar(string sql)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToInt64(cmd.ExecuteScalar());
    }
}
