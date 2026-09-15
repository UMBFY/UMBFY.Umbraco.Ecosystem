using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.MsSql;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Operations;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using Xunit;

namespace UMBFY.Ecosystem.Infrastructure.Tests;

/// <summary>
/// Production-provider suite against a real SQL Server instance (Testcontainers or
/// ECOSYSTEM_SQLSERVER_TEST_CONNECTION). Do not substitute SQLite here.
/// </summary>
[Collection(nameof(SqlServerPersistenceCollection))]
public sealed class SqlServerPersistenceTests
{
    private readonly SqlServerFixture _fixture;

    public SqlServerPersistenceTests(SqlServerFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Fresh_SqlServer_Database_Applies_All_Migrations()
    {
        await using EcosystemDbContext db = await _fixture.CreateMigratedContextAsync();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.Contains(
            await db.Database.GetAppliedMigrationsAsync(),
            id => id.Contains("InitialSqlServer", StringComparison.Ordinal));

        Assert.True(await db.Database.CanConnectAsync());
        Assert.Equal(0, await db.Organizations.CountAsync());
        Assert.Equal(0, await db.CommercialOutboxMessages.CountAsync());
        Assert.Equal(0, await db.Products.CountAsync());
    }

    [Fact]
    public async Task Upgrade_Path_Preserves_Data_After_Remigrate()
    {
        string databaseName = $"umbfy_upgrade_{Guid.NewGuid():N}";
        await using EcosystemDbContext db = await _fixture.CreateMigratedContextAsync(databaseName);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        var organization = new Organization
        {
            Id = Guid.NewGuid(),
            Name = "Upgrade Org",
            Status = OrganizationStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        db.Organizations.Add(organization);

        var product = new Product
        {
            Id = Guid.NewGuid(),
            Sku = "SKU-UPG-1",
            Code = "hub",
            Name = "Hub",
            Status = ProductCatalogStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        db.Products.Add(product);

        var outbox = new CommercialOutboxMessage
        {
            Id = Guid.NewGuid(),
            Type = "UpgradeProbe",
            AggregateId = organization.Id,
            PayloadJson = "{}",
            Status = CommercialOutboxStatus.Pending,
            CreatedUtc = now,
            AvailableUtc = now.AddMinutes(-1),
        };
        db.CommercialOutboxMessages.Add(outbox);
        await db.SaveChangesAsync();

        await db.Database.MigrateAsync();

        Organization? reloaded = await db.Organizations.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == organization.Id);
        Assert.NotNull(reloaded);
        Assert.Equal("Upgrade Org", reloaded.Name);

        Product? reloadedProduct = await db.Products.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == product.Id);
        Assert.NotNull(reloadedProduct);
        Assert.Equal("hub", reloadedProduct.Code);

        Assert.Equal(1, await db.CommercialOutboxMessages.CountAsync(x => x.Id == outbox.Id));
    }

    [Fact]
    public async Task Money_Stored_As_Exact_Minor_Units()
    {
        await using EcosystemDbContext db = await _fixture.CreateMigratedContextAsync();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        var product = new Product
        {
            Id = Guid.NewGuid(),
            Sku = "SKU-MONEY",
            Code = "money-product",
            Name = "Money",
            Status = ProductCatalogStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        var plan = new ProductPlan
        {
            Id = Guid.NewGuid(),
            ProductId = product.Id,
            Code = "standard",
            Name = "Standard",
            BillingType = BillingType.Subscription,
            BillingInterval = BillingInterval.Monthly,
            EntitlementType = "seat",
            Status = ProductPlanStatus.Active,
            IsActive = true,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        var price = new ProductPrice
        {
            Id = Guid.NewGuid(),
            PlanId = plan.Id,
            Currency = "EUR",
            AmountMinor = 1999,
            BillingInterval = BillingInterval.Monthly,
            Status = ProductPriceStatus.Active,
            EffectiveFromUtc = now,
            CreatedUtc = now,
            UpdatedUtc = now,
        };

        db.Products.Add(product);
        db.ProductPlans.Add(plan);
        db.ProductPrices.Add(price);
        await db.SaveChangesAsync();

        ProductPrice reloaded = await db.ProductPrices.AsNoTracking()
            .SingleAsync(x => x.Id == price.Id);
        Assert.Equal(1999L, reloaded.AmountMinor);
    }

    [Fact]
    public async Task Unique_Product_Code_Enforced()
    {
        await using EcosystemDbContext db = await _fixture.CreateMigratedContextAsync();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        db.Products.Add(new Product
        {
            Id = Guid.NewGuid(),
            Sku = "SKU-A",
            Code = "dup-code",
            Name = "A",
            Status = ProductCatalogStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        await db.SaveChangesAsync();

        db.Products.Add(new Product
        {
            Id = Guid.NewGuid(),
            Sku = "SKU-B",
            Code = "dup-code",
            Name = "B",
            Status = ProductCatalogStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        });

        await Assert.ThrowsAnyAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task DateTimeOffset_Outbox_Query_Is_Server_Side_On_SqlServer()
    {
        await using EcosystemDbContext db = await _fixture.CreateMigratedContextAsync();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        db.CommercialOutboxMessages.AddRange(
            new CommercialOutboxMessage
            {
                Id = Guid.NewGuid(),
                Type = "Ready",
                AggregateId = Guid.NewGuid(),
                PayloadJson = "{}",
                Status = CommercialOutboxStatus.Pending,
                CreatedUtc = now,
                AvailableUtc = now.AddMinutes(-5),
            },
            new CommercialOutboxMessage
            {
                Id = Guid.NewGuid(),
                Type = "Future",
                AggregateId = Guid.NewGuid(),
                PayloadJson = "{}",
                Status = CommercialOutboxStatus.Pending,
                CreatedUtc = now,
                AvailableUtc = now.AddHours(2),
            });
        await db.SaveChangesAsync();

        Assert.True(db.Database.IsSqlServer());

        List<CommercialOutboxMessage> due = await db.CommercialOutboxMessages
            .Where(x => x.Status == CommercialOutboxStatus.Pending && x.AvailableUtc <= now)
            .OrderBy(x => x.CreatedUtc)
            .Take(20)
            .ToListAsync();

        Assert.Single(due);
        Assert.Equal("Ready", due[0].Type);
    }

    [Fact]
    public async Task Managed_Sql_Backup_Reports_Managed_Mode_Without_File_Copy()
    {
        await using EcosystemDbContext db = await _fixture.CreateMigratedContextAsync();
        var options = Microsoft.Extensions.Options.Options.Create(new EcosystemDatabaseOptions
        {
            Provider = EcosystemDatabaseProvider.SqlServer,
            ManagedBackupNotes = "Azure SQL PITR enabled (test).",
        });
        var service = new ManagedSqlDatabaseBackupService(
            options,
            db,
            NullLogger<ManagedSqlDatabaseBackupService>.Instance);

        DatabaseBackupCapabilityDto capability = await service.GetCapabilityAsync();
        Assert.Equal("Managed", capability.BackupMode);
        Assert.False(capability.SupportsAppInitiatedBackup);
        Assert.True(capability.SupportsManagedPointInTimeRestore);

        DatabaseBackupResultDto create = await service.CreateBackupAsync();
        Assert.False(create.Succeeded);
        Assert.Contains("managed", create.ErrorMessage, StringComparison.OrdinalIgnoreCase);

        DatabaseBackupVerificationDto verify = await service.VerifyConfigurationAsync();
        Assert.True(verify.Succeeded);
    }

    [Fact]
    public async Task SqlServer_Backup_Restore_Rehearsal_Preserves_Rows()
    {
        // Application-tested restore rehearsal against SQL Server (not Azure PITR).
        string sourceDb = $"umbfy_bak_src_{Guid.NewGuid():N}";
        string restoreDb = $"umbfy_bak_dst_{Guid.NewGuid():N}";
        string backupPath = $"/var/opt/mssql/data/{sourceDb}.bak";

        await using EcosystemDbContext db = await _fixture.CreateMigratedContextAsync(sourceDb);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        Guid orgId = Guid.NewGuid();
        db.Organizations.Add(new Organization
        {
            Id = orgId,
            Name = "Backup Org",
            Status = OrganizationStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        await db.SaveChangesAsync();

        try
        {
            await using (var master = new SqlConnection(_fixture.MasterConnectionString))
            {
                await master.OpenAsync();
                await using (var bak = master.CreateCommand())
                {
                    bak.CommandText = $"BACKUP DATABASE [{sourceDb}] TO DISK = @path WITH INIT";
                    bak.Parameters.AddWithValue("@path", backupPath);
                    await bak.ExecuteNonQueryAsync();
                }

                await using (var restore = master.CreateCommand())
                {
                    restore.CommandText = $"""
                        RESTORE DATABASE [{restoreDb}] FROM DISK = @path
                        WITH MOVE N'{sourceDb}' TO N'/var/opt/mssql/data/{restoreDb}.mdf',
                             MOVE N'{sourceDb}_log' TO N'/var/opt/mssql/data/{restoreDb}_log.ldf',
                             REPLACE
                        """;
                    restore.Parameters.AddWithValue("@path", backupPath);
                    await restore.ExecuteNonQueryAsync();
                }
            }

            await using EcosystemDbContext restored = _fixture.CreateContext(restoreDb);
            Organization? org = await restored.Organizations.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == orgId);
            Assert.NotNull(org);
            Assert.Equal("Backup Org", org.Name);
        }
        finally
        {
            await _fixture.DropDatabaseAsync(restoreDb);
            await _fixture.DropDatabaseAsync(sourceDb);
        }
    }
}

[CollectionDefinition(nameof(SqlServerPersistenceCollection), DisableParallelization = true)]
public sealed class SqlServerPersistenceCollection : ICollectionFixture<SqlServerFixture>;

public sealed class SqlServerFixture : IAsyncLifetime
{
    private MsSqlContainer? _container;
    private string? _masterConnectionString;

    public string MasterConnectionString =>
        _masterConnectionString
        ?? throw new InvalidOperationException("SQL Server fixture was not initialized.");

    public async Task InitializeAsync()
    {
        string? external = Environment.GetEnvironmentVariable("ECOSYSTEM_SQLSERVER_TEST_CONNECTION");
        if (!string.IsNullOrWhiteSpace(external))
        {
            _masterConnectionString = EnsureMasterDatabase(external);
            await EnsureCanConnectAsync(_masterConnectionString);
            return;
        }

        _container = new MsSqlBuilder()
            .WithImage("mcr.microsoft.com/mssql/server:2022-latest")
            .WithPassword("Your_password123")
            .Build();

        await _container.StartAsync();
        _masterConnectionString = EnsureMasterDatabase(_container.GetConnectionString());
        await EnsureCanConnectAsync(_masterConnectionString);
    }

    public async Task DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    public async Task<EcosystemDbContext> CreateMigratedContextAsync(string? databaseName = null)
    {
        databaseName ??= $"umbfy_fresh_{Guid.NewGuid():N}";
        await CreateDatabaseAsync(databaseName);
        EcosystemDbContext db = CreateContext(databaseName);
        await db.Database.MigrateAsync();
        return db;
    }

    public EcosystemDbContext CreateContext(string databaseName)
    {
        var builder = new SqlConnectionStringBuilder(MasterConnectionString)
        {
            InitialCatalog = databaseName,
        };
        var optionsBuilder = new DbContextOptionsBuilder<EcosystemDbContext>();
        EcosystemDbContextConfiguration.Configure(
            optionsBuilder,
            new EcosystemDatabaseOptions
            {
                Provider = EcosystemDatabaseProvider.SqlServer,
                SqlServerMaxRetryCount = 3,
                SqlServerMaxRetryDelaySeconds = 5,
            },
            builder.ConnectionString);
        return new EcosystemDbContext(optionsBuilder.Options);
    }

    public async Task DropDatabaseAsync(string databaseName)
    {
        try
        {
            await using var connection = new SqlConnection(MasterConnectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = $"""
                IF DB_ID(N'{databaseName}') IS NOT NULL
                BEGIN
                    ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{databaseName}];
                END
                """;
            await command.ExecuteNonQueryAsync();
        }
        catch
        {
            // best effort cleanup
        }
    }

    private async Task CreateDatabaseAsync(string databaseName)
    {
        await using var connection = new SqlConnection(MasterConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"IF DB_ID(N'{databaseName}') IS NULL CREATE DATABASE [{databaseName}];";
        await command.ExecuteNonQueryAsync();
    }

    private static string EnsureMasterDatabase(string connectionString)
    {
        var builder = new SqlConnectionStringBuilder(connectionString)
        {
            InitialCatalog = "master",
            TrustServerCertificate = true,
        };
        return builder.ConnectionString;
    }

    private static async Task EnsureCanConnectAsync(string connectionString)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
    }
}
