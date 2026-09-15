using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Hosting;

namespace UMBFY.Ecosystem.Infrastructure.Options;

/// <summary>
/// Validates database provider + connection string policy (never logs the connection string).
/// </summary>
public static class EcosystemDatabaseValidator
{
    public static void ValidateOrThrow(
        EcosystemDatabaseOptions options,
        string? connectionString,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(environment);

        if (!Enum.IsDefined(options.Provider))
        {
            throw new InvalidOperationException(
                $"Ecosystem:Database:Provider is missing or invalid. Supported values: {nameof(EcosystemDatabaseProvider.Sqlite)}, {nameof(EcosystemDatabaseProvider.SqlServer)}.");
        }

        if (environment.IsProduction())
        {
            if (options.Provider != EcosystemDatabaseProvider.SqlServer)
            {
                throw new InvalidOperationException(
                    "Production requires Ecosystem:Database:Provider=SqlServer. SQLite is not allowed in Production.");
            }

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    "Production requires ConnectionStrings:Default for SQL Server / Azure SQL (do not use the SQLite file fallback).");
            }

            ValidateSqlServerConnectionString(connectionString, requireProductionHardening: true);
            return;
        }

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            if (options.Provider == EcosystemDatabaseProvider.SqlServer)
            {
                throw new InvalidOperationException(
                    "ConnectionStrings:Default is required when Ecosystem:Database:Provider=SqlServer.");
            }

            return;
        }

        if (options.Provider == EcosystemDatabaseProvider.SqlServer)
        {
            ValidateSqlServerConnectionString(connectionString, requireProductionHardening: false);
        }
        else if (options.Provider == EcosystemDatabaseProvider.Sqlite && LooksLikeSqlServer(connectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:Default looks like SQL Server but Ecosystem:Database:Provider=Sqlite. Set Provider=SqlServer or use a SQLite Data Source.");
        }
    }

    public static string ResolveConnectionString(
        EcosystemDatabaseOptions options,
        string? configuredConnectionString,
        IHostEnvironment environment)
    {
        ValidateOrThrow(options, configuredConnectionString, environment);

        if (!string.IsNullOrWhiteSpace(configuredConnectionString))
        {
            return configuredConnectionString;
        }

        if (options.Provider == EcosystemDatabaseProvider.Sqlite && !environment.IsProduction())
        {
            return "Data Source=umbfy-ecosystem.db";
        }

        throw new InvalidOperationException("ConnectionStrings:Default is required.");
    }

    private static void ValidateSqlServerConnectionString(string connectionString, bool requireProductionHardening)
    {
        SqlConnectionStringBuilder builder;
        try
        {
            builder = new SqlConnectionStringBuilder(connectionString);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("ConnectionStrings:Default is not a valid SQL Server connection string.", ex);
        }

        if (string.IsNullOrWhiteSpace(builder.DataSource))
        {
            throw new InvalidOperationException("SQL Server connection string must include Server/Data Source.");
        }

        if (string.IsNullOrWhiteSpace(builder.InitialCatalog))
        {
            throw new InvalidOperationException("SQL Server connection string must include Initial Catalog/Database.");
        }

        if (!requireProductionHardening)
        {
            return;
        }

        string dataSource = builder.DataSource;
        if (dataSource.Contains("localdb", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Production must not use LocalDB.");
        }

        if (LooksLikeSqliteFile(connectionString))
        {
            throw new InvalidOperationException("Production must not use a SQLite file connection string.");
        }

        if (builder.Encrypt == SqlConnectionEncryptOption.Optional
            || string.Equals(builder["Encrypt"]?.ToString(), "false", StringComparison.OrdinalIgnoreCase)
            || string.Equals(builder["Encrypt"]?.ToString(), "no", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Production SQL Server connections must use Encrypt=True (or Mandatory/Strict). TrustServerCertificate may only be used deliberately behind a private TLS terminator.");
        }
    }

    private static bool LooksLikeSqlServer(string connectionString) =>
        connectionString.Contains("Initial Catalog=", StringComparison.OrdinalIgnoreCase)
        || connectionString.Contains("Server=", StringComparison.OrdinalIgnoreCase)
        || (connectionString.Contains("Data Source=", StringComparison.OrdinalIgnoreCase)
            && connectionString.Contains("Database=", StringComparison.OrdinalIgnoreCase)
            && !LooksLikeSqliteFile(connectionString));

    private static bool LooksLikeSqliteFile(string connectionString) =>
        connectionString.Contains(".db", StringComparison.OrdinalIgnoreCase)
        || connectionString.Contains("Mode=Memory", StringComparison.OrdinalIgnoreCase)
        || connectionString.Contains(":memory:", StringComparison.OrdinalIgnoreCase);
}
