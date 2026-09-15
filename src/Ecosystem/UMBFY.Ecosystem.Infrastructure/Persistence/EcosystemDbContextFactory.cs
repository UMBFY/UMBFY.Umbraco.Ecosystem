using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using UMBFY.Ecosystem.Infrastructure.Options;

namespace UMBFY.Ecosystem.Infrastructure.Persistence;

/// <summary>
/// Design-time factory. Defaults to SQLite; set <c>ECOSYSTEM_DB_PROVIDER=SqlServer</c>
/// (or pass <c>-- --provider SqlServer</c>) when generating SQL Server migrations.
/// </summary>
public sealed class EcosystemDbContextFactory : IDesignTimeDbContextFactory<EcosystemDbContext>
{
    public EcosystemDbContext CreateDbContext(string[] args)
    {
        EcosystemDatabaseProvider provider = ResolveProvider(args);
        var optionsBuilder = new DbContextOptionsBuilder<EcosystemDbContext>();
        var databaseOptions = new EcosystemDatabaseOptions { Provider = provider };

        string connectionString = provider == EcosystemDatabaseProvider.SqlServer
            ? Environment.GetEnvironmentVariable("ECOSYSTEM_SQLSERVER_CONNECTION")
              ?? "Server=localhost,1433;Database=umbfy_ecosystem_design;User Id=sa;Password=Your_password123;TrustServerCertificate=True;Encrypt=False"
            : "Data Source=umbfy-ecosystem.db";

        EcosystemDbContextConfiguration.Configure(optionsBuilder, databaseOptions, connectionString);
        return new EcosystemDbContext(optionsBuilder.Options);
    }

    private static EcosystemDatabaseProvider ResolveProvider(string[] args)
    {
        string? env = Environment.GetEnvironmentVariable("ECOSYSTEM_DB_PROVIDER");
        if (string.Equals(env, "SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            return EcosystemDatabaseProvider.SqlServer;
        }

        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], "--provider", StringComparison.OrdinalIgnoreCase)
                && string.Equals(args[i + 1], "SqlServer", StringComparison.OrdinalIgnoreCase))
            {
                return EcosystemDatabaseProvider.SqlServer;
            }
        }

        return EcosystemDatabaseProvider.Sqlite;
    }
}
