using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.MsSql;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Operations;
using UMBFY.Ecosystem.Infrastructure.Options;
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
        var serviceA = new InstallationActivationService(dbA, authz, portalOptions, commerceOptions);
        var serviceB = new InstallationActivationService(dbB, authz, portalOptions, commerceOptions);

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
