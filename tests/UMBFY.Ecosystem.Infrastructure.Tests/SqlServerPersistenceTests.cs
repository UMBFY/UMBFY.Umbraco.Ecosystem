using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.MsSql;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Security;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Operations;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Payments;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Services;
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

    [Fact]
    public async Task InstallationActivationRequest_Persists_And_RoundTrips()
    {
        await using EcosystemDbContext db = await _fixture.CreateMigratedContextAsync();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        var organization = new Organization
        {
            Id = Guid.NewGuid(),
            Name = "Activation Org",
            Status = OrganizationStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        var installation = new Installation
        {
            Id = Guid.NewGuid(),
            OrganizationId = organization.Id,
            InstallationKey = Guid.NewGuid(),
            DisplayName = "Prod Site",
            Domain = "example.com",
            Environment = InstallationEnvironment.Production,
            UmbracoVersion = "17.6.0",
            HubVersion = "1.0.0",
            Status = InstallationStatus.PendingClaim,
            CreatedUtc = now,
            CredentialHash = "hash",
            CredentialSalt = "salt",
        };
        var activation = new InstallationActivationRequest
        {
            Id = Guid.NewGuid(),
            CodeHash = Convert.ToHexString(Guid.NewGuid().ToByteArray()),
            InstallationId = installation.Id,
            CreatedUtc = now,
            ExpiresUtc = now.AddMinutes(15),
            Status = InstallationActivationStatus.Pending,
            DisplayName = installation.DisplayName,
            Domain = installation.Domain,
            Environment = installation.Environment,
            UmbracoVersion = installation.UmbracoVersion,
            HubVersion = installation.HubVersion,
            Nonce = Convert.ToHexString(Guid.NewGuid().ToByteArray()),
        };

        db.Organizations.Add(organization);
        db.Installations.Add(installation);
        db.InstallationActivationRequests.Add(activation);
        await db.SaveChangesAsync();

        InstallationActivationRequest reloaded = await db.InstallationActivationRequests.AsNoTracking()
            .SingleAsync(x => x.Id == activation.Id);
        Assert.Equal(InstallationActivationStatus.Pending, reloaded.Status);
        Assert.Equal(activation.CodeHash, reloaded.CodeHash);
        Assert.Equal(installation.Id, reloaded.InstallationId);
        Assert.True(reloaded.IsPending(now.AddMinutes(1)));
        Assert.False(reloaded.IsPending(now.AddMinutes(20)));
    }

    [Fact]
    public async Task Concurrent_Final_Slot_Assignment_Allows_Exactly_One_On_SqlServer()
    {
        string databaseName = $"umbfy_race_{Guid.NewGuid():N}";
        await using EcosystemDbContext seed = await _fixture.CreateMigratedContextAsync(databaseName);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        Guid orgId = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        Guid productId = Guid.NewGuid();
        Guid planId = Guid.NewGuid();
        Guid entitlementId = Guid.NewGuid();
        Guid installA = Guid.NewGuid();
        Guid installB = Guid.NewGuid();

        seed.Organizations.Add(new Organization
        {
            Id = orgId,
            Name = "Race Org",
            Status = OrganizationStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        seed.Products.Add(new Product
        {
            Id = productId,
            Sku = "SKU-RACE",
            Code = $"race-{Guid.NewGuid():N}"[..20],
            Name = "Race Product",
            Status = ProductCatalogStatus.Active,
            PackageId = "UMBFY.Umbraco.ContentGuard",
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        seed.ProductPlans.Add(new ProductPlan
        {
            Id = planId,
            ProductId = productId,
            Code = "solo",
            Name = "Solo",
            BillingType = BillingType.Subscription,
            BillingInterval = BillingInterval.Monthly,
            InstallationLimit = 1,
            EntitlementType = "site",
            Status = ProductPlanStatus.Active,
            IsActive = true,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        seed.Entitlements.Add(new Entitlement
        {
            Id = entitlementId,
            OrganizationId = orgId,
            ProductId = productId,
            PlanId = planId,
            SourceType = EntitlementSourceType.ManualGrant,
            SourceId = Guid.NewGuid(),
            Status = EntitlementStatus.Active,
            ValidFromUtc = now,
            ValidUntilUtc = now.AddMonths(1),
            InstallationLimit = 1,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        seed.Installations.AddRange(
            new Installation
            {
                Id = installA,
                OrganizationId = orgId,
                InstallationKey = Guid.NewGuid(),
                DisplayName = "Site A",
                Domain = "a.example.com",
                Environment = InstallationEnvironment.Production,
                Status = InstallationStatus.Active,
                CreatedUtc = now,
                CredentialHash = "a",
                CredentialSalt = "a",
            },
            new Installation
            {
                Id = installB,
                OrganizationId = orgId,
                InstallationKey = Guid.NewGuid(),
                DisplayName = "Site B",
                Domain = "b.example.com",
                Environment = InstallationEnvironment.Production,
                Status = InstallationStatus.Active,
                CreatedUtc = now,
                CredentialHash = "b",
                CredentialSalt = "b",
            });
        await seed.SaveChangesAsync();
        await seed.DisposeAsync();

        var authz = new AlwaysAllowPortalAuthorization();
        var licenseStub = new StubLicenseIssuance();

        await using EcosystemDbContext dbA = _fixture.CreateContext(databaseName);
        await using EcosystemDbContext dbB = _fixture.CreateContext(databaseName);
        var serviceA = new EntitlementService(dbA, authz, licenseStub);
        var serviceB = new EntitlementService(dbB, authz, licenseStub);

        Task<Exception?> raceA = RunAssignAsync(serviceA, userId, orgId, entitlementId, installA);
        Task<Exception?> raceB = RunAssignAsync(serviceB, userId, orgId, entitlementId, installB);
        Exception?[] outcomes = await Task.WhenAll(raceA, raceB);

        int succeeded = outcomes.Count(x => x is null);
        int rejected = outcomes.Count(x => x is InvalidOperationException);
        Assert.Equal(1, succeeded);
        Assert.Equal(1, rejected);
        Assert.Contains(
            outcomes.OfType<InvalidOperationException>(),
            ex => ex.Message.Contains("limit", StringComparison.OrdinalIgnoreCase));

        await using EcosystemDbContext verify = _fixture.CreateContext(databaseName);
        int assignments = await verify.EntitlementAssignments.CountAsync(x => x.EntitlementId == entitlementId);
        Assert.Equal(1, assignments);
        Assert.Equal(1, licenseStub.IssuedCount);
    }

    [Fact]
    public async Task Assignment_Then_License_Issuance_Persists_On_SqlServer()
    {
        await using EcosystemDbContext db = await _fixture.CreateMigratedContextAsync();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        Guid orgId = Guid.NewGuid();
        Guid productId = Guid.NewGuid();
        Guid planId = Guid.NewGuid();
        Guid entitlementId = Guid.NewGuid();
        Guid installationId = Guid.NewGuid();
        Guid assignmentId = Guid.NewGuid();

        db.Organizations.Add(new Organization
        {
            Id = orgId,
            Name = "License Org",
            Status = OrganizationStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        db.Products.Add(new Product
        {
            Id = productId,
            Sku = "SKU-LIC",
            Code = $"lic-{Guid.NewGuid():N}"[..20],
            Name = "Licensed Product",
            Status = ProductCatalogStatus.Active,
            PackageId = "UMBFY.Umbraco.ContentGuard",
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        db.ProductPlans.Add(new ProductPlan
        {
            Id = planId,
            ProductId = productId,
            Code = "pro",
            Name = "Pro",
            BillingType = BillingType.Subscription,
            BillingInterval = BillingInterval.Monthly,
            InstallationLimit = 3,
            EntitlementType = "site",
            Status = ProductPlanStatus.Active,
            IsActive = true,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        db.Entitlements.Add(new Entitlement
        {
            Id = entitlementId,
            OrganizationId = orgId,
            ProductId = productId,
            PlanId = planId,
            SourceType = EntitlementSourceType.ManualGrant,
            SourceId = Guid.NewGuid(),
            Status = EntitlementStatus.Active,
            ValidFromUtc = now,
            ValidUntilUtc = now.AddMonths(1),
            InstallationLimit = 3,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        db.Installations.Add(new Installation
        {
            Id = installationId,
            OrganizationId = orgId,
            InstallationKey = Guid.NewGuid(),
            DisplayName = "Licensed Site",
            Domain = "licensed.example.com",
            Environment = InstallationEnvironment.Production,
            Status = InstallationStatus.Active,
            CreatedUtc = now,
            CredentialHash = "h",
            CredentialSalt = "s",
        });
        db.EntitlementAssignments.Add(new EntitlementAssignment
        {
            Id = assignmentId,
            EntitlementId = entitlementId,
            OrganizationId = orgId,
            InstallationId = installationId,
            AssignedUtc = now,
            CreatedUtc = now,
        });
        db.CommercialOutboxMessages.Add(new CommercialOutboxMessage
        {
            Id = Guid.NewGuid(),
            Type = "AssignmentCreated",
            AggregateId = assignmentId,
            PayloadJson = "{}",
            Status = CommercialOutboxStatus.Pending,
            CreatedUtc = now,
            AvailableUtc = now.AddMinutes(-1),
        });
        await db.SaveChangesAsync();

        var issuance = new LicenseIssuanceService(db, new NoOpNotificationPublisher());
        PortalCommerceLicenseDto license = await issuance.EnsureLicenseForAssignmentAsync(assignmentId);

        Assert.Equal(orgId, license.OrganizationId);
        Assert.Equal(productId, license.ProductId);
        Assert.Equal(installationId, license.InstallationId);
        Assert.Equal(entitlementId, license.EntitlementId);
        Assert.Equal(1, await db.Licenses.CountAsync(x => x.EntitlementId == entitlementId));
        Assert.Equal(1, await db.CommercialOutboxMessages.CountAsync(
            x => x.AggregateId == assignmentId && x.Type == "AssignmentCreated"));
    }

    [Fact]
    public async Task Concurrent_Activation_Confirm_Allows_Exactly_One_Winner_On_SqlServer()
    {
        string databaseName = $"umbfy_act_race_{Guid.NewGuid():N}";
        await using EcosystemDbContext seed = await _fixture.CreateMigratedContextAsync(databaseName);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        Guid orphanOrgId = Guid.NewGuid();
        Guid orgA = Guid.NewGuid();
        Guid orgB = Guid.NewGuid();
        Guid userA = Guid.NewGuid();
        Guid userB = Guid.NewGuid();
        Guid installationId = Guid.NewGuid();
        Guid activationId = Guid.NewGuid();
        string rawCode = Convert.ToBase64String(Guid.NewGuid().ToByteArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        string codeHash = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(rawCode)));

        seed.Organizations.AddRange(
            new Organization
            {
                Id = orphanOrgId,
                Name = "Orphan Placeholder",
                Status = OrganizationStatus.Active,
                CreatedUtc = now,
                UpdatedUtc = now,
            },
            new Organization
            {
                Id = orgA,
                Name = "Org A",
                Status = OrganizationStatus.Active,
                CreatedUtc = now,
                UpdatedUtc = now,
            },
            new Organization
            {
                Id = orgB,
                Name = "Org B",
                Status = OrganizationStatus.Active,
                CreatedUtc = now,
                UpdatedUtc = now,
            });
        seed.PortalUsers.AddRange(
            CreatePortalUser(userA, "a@example.com", now),
            CreatePortalUser(userB, "b@example.com", now));
        seed.OrganizationMemberships.AddRange(
            new OrganizationMembership
            {
                Id = Guid.NewGuid(),
                OrganizationId = orgA,
                UserId = userA,
                Role = OrganizationMembershipRole.Owner,
                CreatedUtc = now,
            },
            new OrganizationMembership
            {
                Id = Guid.NewGuid(),
                OrganizationId = orgB,
                UserId = userB,
                Role = OrganizationMembershipRole.Owner,
                CreatedUtc = now,
            });
        seed.Installations.Add(new Installation
        {
            Id = installationId,
            OrganizationId = orphanOrgId,
            InstallationKey = Guid.NewGuid(),
            DisplayName = "Race Site",
            Domain = "race.example.com",
            Environment = InstallationEnvironment.Production,
            Status = InstallationStatus.PendingClaim,
            CreatedUtc = now,
            CredentialHash = "h",
            CredentialSalt = "s",
        });
        seed.InstallationActivationRequests.Add(new InstallationActivationRequest
        {
            Id = activationId,
            CodeHash = codeHash,
            InstallationId = installationId,
            CreatedUtc = now,
            ExpiresUtc = now.AddMinutes(15),
            Status = InstallationActivationStatus.Pending,
            DisplayName = "Race Site",
            Domain = "race.example.com",
            Environment = InstallationEnvironment.Production,
            Nonce = Convert.ToHexString(Guid.NewGuid().ToByteArray()),
        });
        await seed.SaveChangesAsync();
        await seed.DisposeAsync();

        var authz = new AlwaysAllowPortalAuthorization();
        var portalOptions = Microsoft.Extensions.Options.Options.Create(new EcosystemPortalOptions
        {
            PublicPortalBaseUrl = "https://portal.example.com",
        });
        var commerceOptions = Microsoft.Extensions.Options.Options.Create(new EcosystemCommerceOptions());

        await using EcosystemDbContext dbA = _fixture.CreateContext(databaseName);
        await using EcosystemDbContext dbB = _fixture.CreateContext(databaseName);
        var serviceA = new InstallationActivationService(dbA, authz, portalOptions, commerceOptions, FreePlans(dbA));
        var serviceB = new InstallationActivationService(dbB, authz, portalOptions, commerceOptions, FreePlans(dbB));

        Task<Exception?> raceA = RunConfirmAsync(serviceA, userA, orgA, rawCode);
        Task<Exception?> raceB = RunConfirmAsync(serviceB, userB, orgB, rawCode);
        Exception?[] outcomes = await Task.WhenAll(raceA, raceB);

        int succeeded = outcomes.Count(x => x is null);
        int rejected = outcomes.Count(x =>
            x is InvalidOperationException ioe
            && ioe.Message.Contains("already been used", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(1, succeeded);
        Assert.Equal(1, rejected);

        await using EcosystemDbContext verify = _fixture.CreateContext(databaseName);
        InstallationActivationRequest activation = await verify.InstallationActivationRequests
            .AsNoTracking()
            .SingleAsync(x => x.Id == activationId);
        Assert.Equal(InstallationActivationStatus.Consumed, activation.Status);
        Assert.NotNull(activation.ConsumedUtc);

        Installation installation = await verify.Installations.AsNoTracking()
            .SingleAsync(x => x.Id == installationId);
        Assert.Equal(InstallationStatus.Active, installation.Status);
        Assert.True(installation.OrganizationId == orgA || installation.OrganizationId == orgB);
        Assert.False(installation.OrganizationId == orgA && installation.OrganizationId == orgB);

        Guid winner = installation.OrganizationId;
        Guid loser = winner == orgA ? orgB : orgA;
        Assert.NotEqual(loser, installation.OrganizationId);
        Assert.Equal(1, await verify.Installations.CountAsync(x => x.Id == installationId && x.OrganizationId == winner));
        Assert.Equal(0, await verify.Installations.CountAsync(x => x.Id == installationId && x.OrganizationId == loser));
    }

    [Fact]
    public async Task Websites_On_One_Domain_Cannot_Take_More_Than_The_Limit_Together_On_SqlServer()
    {
        string databaseName = $"umbfy_allowance_{Guid.NewGuid():N}";
        await using EcosystemDbContext seed = await _fixture.CreateMigratedContextAsync(databaseName);
        FreePlanSeed site = await FreePlanSeed.CreateAsync(seed, limit: 5);
        Guid secondInstallation = await site.AddInstallationAsync(seed, "www.example.com");
        Assert.Equal(1, await FreePlans(seed).EnsureAsync(site.InstallationId));
        Assert.Equal(1, await FreePlans(seed).EnsureAsync(secondInstallation));
        await FreePlanSeed.IssueLicencesAsync(seed);

        Task<AllowanceReservationDto>[] requests = Enumerable.Range(0, 12).Select(async i =>
        {
            await using EcosystemDbContext db = _fixture.CreateContext(databaseName);
            return await new AllowanceService(db, TimeProvider.System).ReserveAsync(
                i % 2 == 0 ? site.InstallationId : secondInstallation,
                FreePlanSeed.PackageId,
                FreePlanSeed.Key,
                [$"page-{i}"]);
        }).ToArray();
        AllowanceReservationDto[] answers = await Task.WhenAll(requests);

        Assert.Equal(5, answers.Count(x => x.Allowed));
        Assert.All(answers.Where(x => !x.Allowed), x => Assert.Equal(AllowanceReasons.LimitReached, x.Reason));
        Assert.Equal(5, await seed.AllowanceUses.CountAsync());
    }

    private static FreePlanService FreePlans(EcosystemDbContext db) =>
        new(db, TimeProvider.System, Microsoft.Extensions.Logging.Abstractions.NullLogger<FreePlanService>.Instance);

    [Fact]
    public async Task PostCommit_License_Issuance_Failure_Does_Not_Duplicate_Assignment_On_SqlServer()
    {
        string databaseName = $"umbfy_lic_fail_{Guid.NewGuid():N}";
        await using EcosystemDbContext seed = await _fixture.CreateMigratedContextAsync(databaseName);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        Guid orgId = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        Guid productId = Guid.NewGuid();
        Guid planId = Guid.NewGuid();
        Guid entitlementId = Guid.NewGuid();
        Guid installationId = Guid.NewGuid();

        seed.Organizations.Add(new Organization
        {
            Id = orgId,
            Name = "License Fail Org",
            Status = OrganizationStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        seed.Products.Add(new Product
        {
            Id = productId,
            Sku = "SKU-FAIL",
            Code = $"fail-{Guid.NewGuid():N}"[..20],
            Name = "Fail Product",
            Status = ProductCatalogStatus.Active,
            PackageId = "UMBFY.Umbraco.ContentGuard",
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        seed.ProductPlans.Add(new ProductPlan
        {
            Id = planId,
            ProductId = productId,
            Code = "solo",
            Name = "Solo",
            BillingType = BillingType.Subscription,
            BillingInterval = BillingInterval.Monthly,
            InstallationLimit = 1,
            EntitlementType = "site",
            Status = ProductPlanStatus.Active,
            IsActive = true,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        seed.Entitlements.Add(new Entitlement
        {
            Id = entitlementId,
            OrganizationId = orgId,
            ProductId = productId,
            PlanId = planId,
            SourceType = EntitlementSourceType.ManualGrant,
            SourceId = Guid.NewGuid(),
            Status = EntitlementStatus.Active,
            ValidFromUtc = now,
            ValidUntilUtc = now.AddMonths(1),
            InstallationLimit = 1,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        seed.Installations.Add(new Installation
        {
            Id = installationId,
            OrganizationId = orgId,
            InstallationKey = Guid.NewGuid(),
            DisplayName = "Fail Site",
            Domain = "fail.example.com",
            Environment = InstallationEnvironment.Production,
            Status = InstallationStatus.Active,
            CreatedUtc = now,
            CredentialHash = "h",
            CredentialSalt = "s",
        });
        await seed.SaveChangesAsync();
        await seed.DisposeAsync();

        await using EcosystemDbContext db = _fixture.CreateContext(databaseName);
        var authz = new AlwaysAllowPortalAuthorization();
        var realIssuance = new LicenseIssuanceService(db, new NoOpNotificationPublisher());
        var failOnce = new FailFirstThenInnerLicenseIssuance(realIssuance);
        var service = new EntitlementService(db, authz, failOnce);

        InvalidOperationException first = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.AssignInstallationAsync(userId, orgId, entitlementId, installationId));
        Assert.Contains("transient", first.Message, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(1, await db.EntitlementAssignments.CountAsync(x => x.EntitlementId == entitlementId));
        Assert.Equal(1, await db.CommercialOutboxMessages.CountAsync(
            x => x.Type == "AssignmentCreated"));
        Assert.Equal(0, await db.Licenses.CountAsync(x => x.EntitlementId == entitlementId));
        Assert.Equal(1, failOnce.CallCount);

        // Customer retry: idempotent assignment reuse + successful issuance.
        PortalEntitlementAssignmentDto retry = await service.AssignInstallationAsync(
            userId,
            orgId,
            entitlementId,
            installationId);
        Assert.NotEqual(Guid.Empty, retry.Id);
        Assert.NotNull(retry.LicenseId);
        Assert.Equal(1, await db.EntitlementAssignments.CountAsync(x => x.EntitlementId == entitlementId));
        Assert.Equal(1, await db.CommercialOutboxMessages.CountAsync(
            x => x.Type == "AssignmentCreated"));
        Assert.Equal(1, await db.Licenses.CountAsync(x => x.EntitlementId == entitlementId));
        Assert.Equal(2, failOnce.CallCount);

        // EnsureLicense remains idempotent.
        Guid assignmentId = (await db.EntitlementAssignments.SingleAsync(x => x.EntitlementId == entitlementId)).Id;
        PortalCommerceLicenseDto again = await realIssuance.EnsureLicenseForAssignmentAsync(assignmentId);
        Assert.Equal(retry.LicenseId, again.Id);
        Assert.Equal(1, await db.Licenses.CountAsync(x => x.EntitlementId == entitlementId));
    }

    [Fact]
    public async Task Portal_Registration_Transaction_Works_Under_SqlServer_Execution_Strategy()
    {
        string databaseName = $"umbfy_reg_{Guid.NewGuid():N}";
        await using EcosystemDbContext db = await _fixture.CreateMigratedContextAsync(databaseName);
        Assert.True(db.Database.IsSqlServer());

        var portalOptions = Microsoft.Extensions.Options.Options.Create(new EcosystemPortalOptions
        {
            JwtSigningKey = new string('k', 32),
            PublicPortalBaseUrl = "https://portal.test",
            EmailVerificationHours = 24,
        });
        var auth = new PortalAuthService(
            db,
            new Pbkdf2CredentialHasher(),
            new PortalTokenService(portalOptions),
            new PortalSecurityTokenService(db, NullLogger<PortalSecurityTokenService>.Instance),
            new DevelopmentEmailSender(NullLogger<DevelopmentEmailSender>.Instance),
            new SecurityAuditLogger(NullLogger<SecurityAuditLogger>.Instance),
            new NoOpNotificationPublisher(),
            portalOptions,
            NullLogger<PortalAuthService>.Instance);

        PortalRegisterResult result = await auth.RegisterAsync(new PortalRegisterRequest
        {
            Email = $"reg-{Guid.NewGuid():N}@example.com",
            DisplayName = "Reg User",
            OrganizationName = "Reg Org",
            Password = "Password12345!",
        });

        Assert.NotEqual(Guid.Empty, result.UserId);
        Assert.Equal(1, await db.PortalUsers.CountAsync(x => x.Id == result.UserId));
        Assert.Equal(1, await db.Organizations.CountAsync());
        Assert.Equal(1, await db.OrganizationMemberships.CountAsync(x => x.UserId == result.UserId));
    }

    [Fact]
    public async Task Payment_Webhook_Transaction_Works_Under_SqlServer_Execution_Strategy()
    {
        string databaseName = $"umbfy_wh_{Guid.NewGuid():N}";
        await using EcosystemDbContext db = await _fixture.CreateMigratedContextAsync(databaseName);
        Assert.True(db.Database.IsSqlServer());

        DateTimeOffset now = DateTimeOffset.UtcNow;
        Guid orgId = Guid.NewGuid();
        db.Organizations.Add(new Organization
        {
            Id = orgId,
            Name = "Webhook Org",
            Status = OrganizationStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        await db.SaveChangesAsync();

        var commerce = Microsoft.Extensions.Options.Options.Create(new EcosystemCommerceOptions
        {
            Provider = "Test",
            TestWebhookSecret = "sql-webhook-secret",
        });
        var testProvider = new TestPaymentProvider(commerce);
        var services = new ServiceCollection();
        services.AddSingleton(testProvider);
        services.AddSingleton<TestPaymentProvider>(testProvider);
        ServiceProvider sp = services.BuildServiceProvider();
        var factory = new PaymentProviderFactory(sp, commerce);
        var ledger = new BillingLedgerService(db, commerce, new StubHostEnvironment());
        var dunning = new DunningService(db, commerce);
        var refunds = new RefundService(db, factory, new AdminAuditService(db));
        var webhook = new PaymentWebhookService(
            db,
            factory,
            commerce,
            ledger,
            dunning,
            refunds,
            new NoOpNotificationPublisher());

        string invoiceRef = $"in_{Guid.NewGuid():N}";
        string paymentRef = $"pi_{Guid.NewGuid():N}";
        string eventId = $"evt_{Guid.NewGuid():N}";
        string body = JsonSerializer.Serialize(new
        {
            eventId,
            type = "invoice.finalized",
            organizationId = orgId.ToString("D"),
            providerInvoiceReference = invoiceRef,
            providerPaymentReference = paymentRef,
            invoiceNumber = "INV-SQL",
            currency = "GBP",
            subtotalMinor = 500L,
            taxMinor = 0L,
            discountMinor = 0L,
            totalMinor = 500L,
            amountPaidMinor = 0L,
        });
        string signature = ComputeTestWebhookSignature(body, commerce.Value.TestWebhookSecret);

        await webhook.HandleAsync(new PaymentWebhookRequest
        {
            Body = Encoding.UTF8.GetBytes(body),
            SignatureHeader = signature,
        });

        Assert.Equal(1, await db.ProcessedPaymentEvents.CountAsync(x => x.ProviderEventId == eventId));
        Assert.Equal(1, await db.Invoices.CountAsync(x => x.ProviderInvoiceReference == invoiceRef));
    }

    [Fact]
    public async Task Refund_Create_Succeeds_On_SqlServer_With_Provider_Outside_Strategy()
    {
        string databaseName = $"umbfy_ref_{Guid.NewGuid():N}";
        await using EcosystemDbContext db = await _fixture.CreateMigratedContextAsync(databaseName);
        Assert.True(db.Database.IsSqlServer());

        (Guid paymentId, Guid operatorId, TestPaymentProvider provider, RefundService refunds) =
            await SeedRefundablePaymentAsync(db);

        AdminRefundSummaryDto result = await refunds.CreateRefundAsync(
            operatorId,
            "finance@umbfy.test",
            paymentId,
            new CreateRefundRequest { AmountMinor = 400, Reason = "partial sql refund" });

        Assert.Equal("Succeeded", result.Status);
        Assert.Equal(1, await db.Refunds.CountAsync(x => x.PaymentId == paymentId));
        Assert.Equal(1, provider.RefundCallCount);
        Assert.Equal(result.Id.ToString("N"), provider.RefundCalls[0].IdempotencyKey);
        PaymentRecord payment = await db.PaymentRecords.SingleAsync(x => x.Id == paymentId);
        Assert.Equal(400, payment.AmountRefundedMinor);
    }

    [Fact]
    public async Task Refund_Provider_Success_Then_Db_Reconcile_Failure_Recovers_Without_Duplicate_On_SqlServer()
    {
        string databaseName = $"umbfy_ref_rec_{Guid.NewGuid():N}";
        await using (EcosystemDbContext migrated = await _fixture.CreateMigratedContextAsync(databaseName))
        {
            Assert.True(migrated.Database.IsSqlServer());
        }

        var failOnce = new FailOnceOnSucceededRefundSaveInterceptor();
        var commerce = Microsoft.Extensions.Options.Options.Create(new EcosystemCommerceOptions { Provider = "Test" });
        var provider = new TestPaymentProvider(commerce);
        var services = new ServiceCollection();
        services.AddSingleton(provider);
        services.AddSingleton<TestPaymentProvider>(provider);
        ServiceProvider sp = services.BuildServiceProvider();
        var factory = new PaymentProviderFactory(sp, commerce);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        Guid orgId = Guid.NewGuid();
        Guid paymentId = Guid.NewGuid();
        Guid operatorId = Guid.NewGuid();
        string providerPaymentRef = $"pi_rec_{Guid.NewGuid():N}";

        await using (EcosystemDbContext seed = _fixture.CreateContext(databaseName))
        {
            seed.Organizations.Add(new Organization
            {
                Id = orgId,
                Name = "Refund Recover Org",
                Status = OrganizationStatus.Active,
                CreatedUtc = now,
                UpdatedUtc = now,
            });
            seed.PaymentRecords.Add(new PaymentRecord
            {
                Id = paymentId,
                OrganizationId = orgId,
                Provider = PaymentProviderKind.Test,
                ProviderPaymentReference = providerPaymentRef,
                Status = PaymentRecordStatus.Succeeded,
                AmountMinor = 1000,
                Currency = "GBP",
                PaidUtc = now,
                CreatedUtc = now,
                UpdatedUtc = now,
                AmountRefundedMinor = 0,
            });
            await seed.SaveChangesAsync();
        }

        Guid pendingRefundId;
        string stableKey;
        await using (EcosystemDbContext dbFail = _fixture.CreateContext(databaseName, failOnce))
        {
            var refundsFail = new RefundService(dbFail, factory, new AdminAuditService(dbFail));
            var request = new CreateRefundRequest { AmountMinor = 250, Reason = "recoverable refund" };

            InvalidOperationException first = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                refundsFail.CreateRefundAsync(operatorId, "finance@umbfy.test", paymentId, request));
            Assert.Contains("transient", first.Message, StringComparison.OrdinalIgnoreCase);

            Assert.Equal(1, await dbFail.Refunds.CountAsync(x => x.PaymentId == paymentId));
            Refund pending = await dbFail.Refunds.AsNoTracking().SingleAsync(x => x.PaymentId == paymentId);
            Assert.Equal(RefundStatus.Pending, pending.Status);
            Assert.Null(pending.ProviderRefundReference);
            pendingRefundId = pending.Id;
            stableKey = pending.Id.ToString("N");
            Assert.Equal(1, provider.RefundCallCount);
            Assert.Equal(stableKey, provider.RefundCalls[0].IdempotencyKey);
            Assert.Equal(providerPaymentRef, provider.RefundCalls[0].ProviderPaymentReference);
            Assert.Equal(250, provider.RefundCalls[0].AmountMinor);

            PaymentRecord afterFail = await dbFail.PaymentRecords.AsNoTracking().SingleAsync(x => x.Id == paymentId);
            Assert.Equal(0, afterFail.AmountRefundedMinor);
        }

        // New request scope (fresh DbContext): resume same Pending RefundId + same idempotency key.
        await using EcosystemDbContext dbRecover = _fixture.CreateContext(databaseName);
        var refundsRecover = new RefundService(dbRecover, factory, new AdminAuditService(dbRecover));
        AdminRefundSummaryDto recovered = await refundsRecover.CreateRefundAsync(
            operatorId,
            "finance@umbfy.test",
            paymentId,
            new CreateRefundRequest { AmountMinor = 250, Reason = "recoverable refund" });

        Assert.Equal(pendingRefundId, recovered.Id);
        Assert.Equal("Succeeded", recovered.Status);
        Assert.Equal(1, await dbRecover.Refunds.CountAsync(x => x.PaymentId == paymentId));
        Assert.Equal(2, provider.RefundCallCount);
        Assert.All(provider.RefundCalls, call => Assert.Equal(stableKey, call.IdempotencyKey));
        Assert.Single(provider.RefundCalls.Select(c => c.IdempotencyKey).Distinct());

        PaymentRecord afterRecover = await dbRecover.PaymentRecords.AsNoTracking().SingleAsync(x => x.Id == paymentId);
        Assert.Equal(250, afterRecover.AmountRefundedMinor);
        Refund finalRefund = await dbRecover.Refunds.AsNoTracking().SingleAsync(x => x.Id == pendingRefundId);
        Assert.Equal(RefundStatus.Succeeded, finalRefund.Status);
        Assert.Equal($"re_{stableKey}", finalRefund.ProviderRefundReference);
        Assert.NotNull(finalRefund.CompletedUtc);

        Assert.Equal(
            1,
            await dbRecover.AdminAuditEvents.CountAsync(x =>
                x.Action == "finance.refund.create" && x.Outcome == AdminAuditOutcome.Succeeded));
    }

    private async Task<(Guid PaymentId, Guid OperatorId, TestPaymentProvider Provider, RefundService Refunds)>
        SeedRefundablePaymentAsync(EcosystemDbContext db)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Guid orgId = Guid.NewGuid();
        Guid paymentId = Guid.NewGuid();
        Guid operatorId = Guid.NewGuid();

        db.Organizations.Add(new Organization
        {
            Id = orgId,
            Name = "Refund Org",
            Status = OrganizationStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        db.PaymentRecords.Add(new PaymentRecord
        {
            Id = paymentId,
            OrganizationId = orgId,
            Provider = PaymentProviderKind.Test,
            ProviderPaymentReference = $"pi_{Guid.NewGuid():N}",
            Status = PaymentRecordStatus.Succeeded,
            AmountMinor = 1000,
            Currency = "GBP",
            PaidUtc = now,
            CreatedUtc = now,
            UpdatedUtc = now,
            AmountRefundedMinor = 0,
        });
        await db.SaveChangesAsync();

        var commerce = Microsoft.Extensions.Options.Options.Create(new EcosystemCommerceOptions { Provider = "Test" });
        var provider = new TestPaymentProvider(commerce);
        var services = new ServiceCollection();
        services.AddSingleton(provider);
        services.AddSingleton<TestPaymentProvider>(provider);
        ServiceProvider sp = services.BuildServiceProvider();
        var factory = new PaymentProviderFactory(sp, commerce);
        var refunds = new RefundService(db, factory, new AdminAuditService(db));
        return (paymentId, operatorId, provider, refunds);
    }

    private static string ComputeTestWebhookSignature(string body, string secret)
    {
        byte[] hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static PortalUser CreatePortalUser(Guid id, string email, DateTimeOffset now) =>
        new()
        {
            Id = id,
            Email = email,
            DisplayName = email,
            PasswordHash = "hash",
            PasswordSalt = "salt",
            SecurityStamp = PortalUser.CreateSecurityStamp(),
            Status = PortalUserStatus.Active,
            EmailVerifiedUtc = now,
            CreatedUtc = now,
            UpdatedUtc = now,
        };

    private static async Task<Exception?> RunConfirmAsync(
        InstallationActivationService service,
        Guid userId,
        Guid organizationId,
        string rawCode)
    {
        try
        {
            await service.ConfirmActivationAsync(
                userId,
                organizationId,
                rawCode,
                new InstallationActivationConfirmRequest { OrganizationId = organizationId });
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    private static async Task<Exception?> RunAssignAsync(
        EntitlementService service,
        Guid userId,
        Guid organizationId,
        Guid entitlementId,
        Guid installationId)
    {
        try
        {
            await service.AssignInstallationAsync(userId, organizationId, entitlementId, installationId);
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    private sealed class AlwaysAllowPortalAuthorization : IPortalAuthorizationService
    {
        public Task<bool> EnsureMembershipAsync(
            Guid userId,
            Guid organizationId,
            OrganizationMembershipRole? minRole = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class StubLicenseIssuance : ILicenseIssuanceService
    {
        private int _issued;

        public int IssuedCount => Volatile.Read(ref _issued);

        public Task<PortalCommerceLicenseDto> EnsureLicenseForAssignmentAsync(
            Guid entitlementAssignmentId,
            CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _issued);
            return Task.FromResult(new PortalCommerceLicenseDto
            {
                Id = Guid.NewGuid(),
                OrganizationId = Guid.Empty,
                ProductId = Guid.Empty,
                Status = "Active",
                HumanStatus = "Active",
                EntitlementAssignmentId = entitlementAssignmentId,
            });
        }
    }

    private sealed class FailFirstThenInnerLicenseIssuance : ILicenseIssuanceService
    {
        private readonly ILicenseIssuanceService _inner;
        private int _calls;

        public FailFirstThenInnerLicenseIssuance(ILicenseIssuanceService inner) =>
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));

        public int CallCount => Volatile.Read(ref _calls);

        public Task<PortalCommerceLicenseDto> EnsureLicenseForAssignmentAsync(
            Guid entitlementAssignmentId,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _calls) == 1)
            {
                throw new InvalidOperationException("Simulated transient license issuance failure.");
            }

            return _inner.EnsureLicenseForAssignmentAsync(entitlementAssignmentId, cancellationToken);
        }
    }

    private sealed class NoOpNotificationPublisher : INotificationPublisher
    {
        public Task<bool> PublishAsync(
            NotificationPublishRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class StubHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }

    private sealed class FailOnceOnSucceededRefundSaveInterceptor : SaveChangesInterceptor
    {
        private int _remaining = 1;

        public override InterceptionResult<int> SavingChanges(
            DbContextEventData eventData,
            InterceptionResult<int> result)
        {
            MaybeFail(eventData.Context);
            return base.SavingChanges(eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            MaybeFail(eventData.Context);
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        private void MaybeFail(DbContext? context)
        {
            if (context is null || Volatile.Read(ref _remaining) <= 0)
            {
                return;
            }

            bool reconcileSave = context.ChangeTracker.Entries<Refund>()
                .Any(e => e.State == EntityState.Modified && e.Entity.Status == RefundStatus.Succeeded);
            if (!reconcileSave)
            {
                return;
            }

            if (Interlocked.Decrement(ref _remaining) < 0)
            {
                return;
            }

            throw new InvalidOperationException("Simulated transient DB failure during refund reconciliation.");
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

    public EcosystemDbContext CreateContext(string databaseName, params IInterceptor[] interceptors)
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
        if (interceptors.Length > 0)
        {
            optionsBuilder.AddInterceptors(interceptors);
        }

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
