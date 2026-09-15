using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Internal;
using UMBFY.Ecosystem.Infrastructure.Options;

namespace UMBFY.Ecosystem.Infrastructure.Persistence;

/// <summary>
/// Central EF Core provider wiring for Ecosystem. Do not call UseSqlite/UseSqlServer elsewhere at runtime.
/// </summary>
public static class EcosystemDbContextConfiguration
{
    public const string SqliteMigrationsNamespace =
        "UMBFY.Ecosystem.Infrastructure.Persistence.Migrations.Sqlite";

    public const string SqlServerMigrationsNamespace =
        "UMBFY.Ecosystem.Infrastructure.Persistence.Migrations.SqlServer";

    public static void Configure(
        DbContextOptionsBuilder options,
        EcosystemDatabaseOptions databaseOptions,
        string connectionString)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(databaseOptions);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        switch (databaseOptions.Provider)
        {
            case EcosystemDatabaseProvider.Sqlite:
                options.UseSqlite(connectionString);
                options.ReplaceService<IMigrationsAssembly, SqliteMigrationsAssembly>();
                break;

            case EcosystemDatabaseProvider.SqlServer:
                options.UseSqlServer(connectionString, sql =>
                {
                    int retries = Math.Clamp(databaseOptions.SqlServerMaxRetryCount, 0, 10);
                    int delaySeconds = Math.Clamp(databaseOptions.SqlServerMaxRetryDelaySeconds, 1, 120);
                    if (retries > 0)
                    {
                        sql.EnableRetryOnFailure(
                            maxRetryCount: retries,
                            maxRetryDelay: TimeSpan.FromSeconds(delaySeconds),
                            errorNumbersToAdd: null);
                    }
                });
                options.ReplaceService<IMigrationsAssembly, SqlServerMigrationsAssembly>();
                break;

            default:
                throw new InvalidOperationException(
                    $"Unsupported Ecosystem database provider '{databaseOptions.Provider}'.");
        }
    }

    internal static IReadOnlyDictionary<string, TypeInfo> FilterMigrations(
        IReadOnlyDictionary<string, TypeInfo> source,
        string namespacePrefix) =>
        source
            .Where(pair =>
                pair.Value.Namespace is string ns
                && ns.StartsWith(namespacePrefix, StringComparison.Ordinal))
            .ToDictionary(pair => pair.Key, pair => pair.Value);

    internal static ModelSnapshot? CreateModelSnapshot(Assembly assembly, string namespacePrefix)
    {
        TypeInfo? snapshotType = assembly.DefinedTypes
            .Where(t => typeof(ModelSnapshot).IsAssignableFrom(t)
                && t.Namespace is string ns
                && ns.StartsWith(namespacePrefix, StringComparison.Ordinal))
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .LastOrDefault();

        return snapshotType is null
            ? null
            : (ModelSnapshot)Activator.CreateInstance(snapshotType.AsType())!;
    }
}

/// <summary>Discovers only SQLite migration types and snapshot.</summary>
#pragma warning disable EF1001
public sealed class SqliteMigrationsAssembly : MigrationsAssembly
{
    private ModelSnapshot? _modelSnapshot;

    public SqliteMigrationsAssembly(
        ICurrentDbContext currentContext,
        IDbContextOptions options,
        IMigrationsIdGenerator idGenerator,
        IDiagnosticsLogger<DbLoggerCategory.Migrations> logger)
        : base(currentContext, options, idGenerator, logger)
    {
    }

    public override IReadOnlyDictionary<string, TypeInfo> Migrations =>
        EcosystemDbContextConfiguration.FilterMigrations(
            base.Migrations,
            EcosystemDbContextConfiguration.SqliteMigrationsNamespace);

    public override ModelSnapshot? ModelSnapshot =>
        _modelSnapshot ??= EcosystemDbContextConfiguration.CreateModelSnapshot(
            typeof(EcosystemDbContext).Assembly,
            EcosystemDbContextConfiguration.SqliteMigrationsNamespace);
}
#pragma warning restore EF1001

/// <summary>Discovers only SQL Server migration types and snapshot.</summary>
#pragma warning disable EF1001
public sealed class SqlServerMigrationsAssembly : MigrationsAssembly
{
    private ModelSnapshot? _modelSnapshot;

    public SqlServerMigrationsAssembly(
        ICurrentDbContext currentContext,
        IDbContextOptions options,
        IMigrationsIdGenerator idGenerator,
        IDiagnosticsLogger<DbLoggerCategory.Migrations> logger)
        : base(currentContext, options, idGenerator, logger)
    {
    }

    public override IReadOnlyDictionary<string, TypeInfo> Migrations =>
        EcosystemDbContextConfiguration.FilterMigrations(
            base.Migrations,
            EcosystemDbContextConfiguration.SqlServerMigrationsNamespace);

    public override ModelSnapshot? ModelSnapshot =>
        _modelSnapshot ??= EcosystemDbContextConfiguration.CreateModelSnapshot(
            typeof(EcosystemDbContext).Assembly,
            EcosystemDbContextConfiguration.SqlServerMigrationsNamespace);
}
#pragma warning restore EF1001
