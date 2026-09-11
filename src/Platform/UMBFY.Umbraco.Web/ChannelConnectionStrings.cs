namespace UMBFY.Umbraco.Web;

/// <summary>
/// Channel-aware connection string helpers. SQLite defaults apply only when no DSN is configured.
/// </summary>
internal static class ChannelConnectionStrings
{
    public const string SqliteProviderName = "Microsoft.Data.Sqlite";
    public const string DsnConfigurationKey = "ConnectionStrings:umbracoDbDSN";
    public const string ProviderConfigurationKey = "ConnectionStrings:umbracoDbDSN_ProviderName";

    public static string DefaultSqliteDatabaseFileName(string channel) =>
        channel == "17" ? "Umbraco_v17_001.sqlite.db" : "Umbraco_v18_001.sqlite.db";

    public static string DefaultSqliteConnectionString(string channel) =>
        $"Data Source=|DataDirectory|/{DefaultSqliteDatabaseFileName(channel)};Cache=Shared;Foreign Keys=True;Pooling=True";

    public static bool IsSqlite(string? connectionString, string? providerName)
    {
        if (!string.IsNullOrWhiteSpace(providerName))
        {
            return providerName.Contains("Sqlite", StringComparison.OrdinalIgnoreCase);
        }

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return false;
        }

        return connectionString.Contains("Data Source=", StringComparison.OrdinalIgnoreCase)
            && !connectionString.Contains("Server=", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Applies built-in SQLite defaults only when configuration did not already supply a DSN
    /// (appsettings, user secrets, environment variables, or *.local.json).
    /// </summary>
    public static void EnsureDefaults(IConfiguration configuration, IConfigurationBuilder configurationBuilder, string channel)
    {
        if (channel is not ("17" or "18"))
        {
            throw new ArgumentOutOfRangeException(nameof(channel), channel, "Channel must be 17 or 18.");
        }

        if (!string.IsNullOrWhiteSpace(configuration.GetConnectionString("umbracoDbDSN")))
        {
            return;
        }

        configurationBuilder.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [DsnConfigurationKey] = DefaultSqliteConnectionString(channel),
            [ProviderConfigurationKey] = SqliteProviderName,
        });
    }

    public static void EnsureDefaults(ConfigurationManager configuration, string channel) =>
        EnsureDefaults(configuration, configuration, channel);

    public static string DescribeConnection(string? connectionString, string? providerName, string channel)
    {
        if (IsSqlite(connectionString, providerName))
        {
            return DefaultSqliteDatabaseFileName(channel);
        }

        string provider = string.IsNullOrWhiteSpace(providerName) ? "configured provider" : providerName;
        return $"configured database ({provider})";
    }
}
