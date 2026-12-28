using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Services;
using Xunit;

namespace UMBFY.Ecosystem.Infrastructure.Tests;

/// <summary>
/// Capacity becoming a licensed site without the customer having to know there was a second step.
/// </summary>
/// <remarks>
/// The rule these pin down is deliberately conservative: assign when the answer is not in doubt,
/// and assign nothing when it is. An entitlement spent on the wrong site is worse for the customer
/// than one they still have to place themselves.
/// </remarks>
public sealed class EntitlementAutoAssignmentTests : IAsyncLifetime
{
    private SqliteConnection? _connection;
    private ServiceProvider? _provider;

    private static readonly Guid OrganizationId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ProductId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid PlanId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<EcosystemDbContext>(o => o.UseSqlite(_connection));
        services.AddScoped<IEntitlementAutoAssignmentService, EntitlementAutoAssignmentService>();
        services.AddScoped<IPlanBundleExpansionService, PlanBundleExpansionService>();
        services.AddScoped<ILicenseIssuanceService, NoopLicenseIssuance>();
        services.AddScoped<INotificationDeliveryService, NoopNotificationDelivery>();
        services.AddScoped<IOperationalAlertSink, NoopAlertSink>();
        services.Configure<EcosystemHostingOptions>(_ => { });
        services.AddScoped<ICommercialOutboxProcessor, CommercialOutboxProcessor>();
        _provider = services.BuildServiceProvider();

        using IServiceScope scope = _provider.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        await db.Database.EnsureCreatedAsync();

        DateTimeOffset now = DateTimeOffset.UtcNow;
        db.Organizations.Add(new Organization
        {
            Id = OrganizationId,
            Name = "Auto assign customer",
            Status = OrganizationStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        db.Products.Add(new Product
        {
            Id = ProductId,
            Code = "auto-assign",
            Sku = "AUTO-ASSIGN",
            Name = "Auto assign product",
            Status = ProductCatalogStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        db.ProductPlans.Add(new ProductPlan
        {
            Id = PlanId,
            ProductId = ProductId,
            Code = "pro",
            Name = "Pro",
            EntitlementType = "pro",
            BillingType = BillingType.Subscription,
            BillingInterval = BillingInterval.Monthly,
            InstallationLimit = 1,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        if (_provider is not null)
        {
            await _provider.DisposeAsync();
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task One_site_and_one_place_is_assigned_without_being_asked()
    {
        Guid installationId = await SeedInstallationAsync("Only site");
        Guid entitlementId = await SeedEntitlementAsync(installationLimit: 1);

        EntitlementAutoAssignmentResult result = await RunAsync(entitlementId);

        Assert.Equal(1, result.Assigned);
        Assert.Equal(0, result.RemainingCapacity);
        Assert.Equal(0, result.AwaitingChoice);
        Assert.Equal([installationId], await AssignedInstallationsAsync(entitlementId));
    }

    [Fact]
    public async Task Every_site_is_taken_when_they_all_fit()
    {
        await SeedInstallationAsync("First");
        await SeedInstallationAsync("Second");
        Guid entitlementId = await SeedEntitlementAsync(installationLimit: 3);

        EntitlementAutoAssignmentResult result = await RunAsync(entitlementId);

        Assert.Equal(2, result.Assigned);
        Assert.Equal(1, result.RemainingCapacity);
        Assert.Equal(2, (await AssignedInstallationsAsync(entitlementId)).Count);
    }

    [Fact]
    public async Task More_sites_than_places_leaves_the_choice_to_the_customer()
    {
        await SeedInstallationAsync("First");
        await SeedInstallationAsync("Second");
        await SeedInstallationAsync("Third");
        Guid entitlementId = await SeedEntitlementAsync(installationLimit: 2);

        EntitlementAutoAssignmentResult result = await RunAsync(entitlementId);

        Assert.Equal(0, result.Assigned);
        Assert.Equal(2, result.RemainingCapacity);
        Assert.Equal(3, result.AwaitingChoice);
        Assert.Empty(await AssignedInstallationsAsync(entitlementId));
    }

    [Fact]
    public async Task Running_it_again_changes_nothing()
    {
        await SeedInstallationAsync("Only site");
        Guid entitlementId = await SeedEntitlementAsync(installationLimit: 1);

        Assert.Equal(1, (await RunAsync(entitlementId)).Assigned);
        EntitlementAutoAssignmentResult second = await RunAsync(entitlementId);

        // The outbox retries, and a site connecting re-raises the activation, so this runs more than
        // once by design. It must not double-assign or spend capacity it already spent.
        Assert.Equal(0, second.Assigned);
        Assert.Single(await AssignedInstallationsAsync(entitlementId));
    }

    [Fact]
    public async Task A_site_already_covered_for_the_product_is_not_taken_again()
    {
        Guid installationId = await SeedInstallationAsync("Only site");
        Guid first = await SeedEntitlementAsync(installationLimit: 1);
        await RunAsync(first);

        // A second plan for the same product must not consume a place on a site that is licensed
        // for it already; that capacity belongs on a site that has none.
        Guid second = await SeedEntitlementAsync(installationLimit: 1);
        EntitlementAutoAssignmentResult result = await RunAsync(second);

        Assert.Equal(0, result.Assigned);
        Assert.Equal([installationId], await AssignedInstallationsAsync(first));
        Assert.Empty(await AssignedInstallationsAsync(second));
    }

    [Theory]
    [InlineData(EntitlementStatus.Suspended)]
    [InlineData(EntitlementStatus.Expired)]
    public async Task A_dead_entitlement_licenses_nothing(EntitlementStatus status)
    {
        await SeedInstallationAsync("Only site");
        Guid entitlementId = await SeedEntitlementAsync(installationLimit: 1, status: status);

        EntitlementAutoAssignmentResult result = await RunAsync(entitlementId);

        Assert.Equal(0, result.Assigned);
        Assert.Empty(await AssignedInstallationsAsync(entitlementId));
    }

    [Fact]
    public async Task A_site_that_is_not_active_is_not_a_candidate()
    {
        await SeedInstallationAsync("Suspended site", InstallationStatus.Suspended);
        await SeedInstallationAsync("Unclaimed site", InstallationStatus.PendingClaim);
        Guid entitlementId = await SeedEntitlementAsync(installationLimit: 2);

        EntitlementAutoAssignmentResult result = await RunAsync(entitlementId);

        Assert.Equal(0, result.Assigned);
        Assert.Equal(0, result.AwaitingChoice);
    }

    [Fact]
    public async Task Each_assignment_asks_for_a_licence_the_usual_way()
    {
        await SeedInstallationAsync("Only site");
        Guid entitlementId = await SeedEntitlementAsync(installationLimit: 1);

        await RunAsync(entitlementId);

        using IServiceScope scope = _provider!.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        Guid assignmentId = await db.EntitlementAssignments
            .Where(x => x.EntitlementId == entitlementId)
            .Select(x => x.Id)
            .SingleAsync();

        // Licences are issued by the existing AssignmentCreated handler, so an automatic assignment
        // must leave the same trail as one made by hand rather than a quiet row with no licence.
        Assert.True(await db.CommercialOutboxMessages
            .AnyAsync(x => x.Type == "AssignmentCreated" && x.AggregateId == assignmentId));
    }

    [Fact]
    public async Task The_outbox_puts_a_newly_activated_entitlement_to_work()
    {
        Guid installationId = await SeedInstallationAsync("Only site");
        Guid entitlementId = await SeedEntitlementAsync(installationLimit: 1);

        using (IServiceScope seed = _provider!.CreateScope())
        {
            EcosystemDbContext db = seed.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            DateTimeOffset now = DateTimeOffset.UtcNow;
            db.CommercialOutboxMessages.Add(new CommercialOutboxMessage
            {
                Id = Guid.NewGuid(),
                Type = "EntitlementActivated",
                AggregateId = entitlementId,
                PayloadJson = $$"""{"entitlementId":"{{entitlementId}}"}""",
                Status = CommercialOutboxStatus.Pending,
                CreatedUtc = now,
                AvailableUtc = now,
            });
            await db.SaveChangesAsync();
        }

        // The real processor, not the service alone: the wiring is the part that decides whether a
        // granted plan ever reaches a site, and it is the part a unit test of the service misses.
        using (IServiceScope scope = _provider!.CreateScope())
        {
            ICommercialOutboxProcessor processor = scope.ServiceProvider
                .GetRequiredService<ICommercialOutboxProcessor>();
            await processor.ProcessPendingAsync();
        }

        Assert.Equal([installationId], await AssignedInstallationsAsync(entitlementId));
    }

    private async Task<EntitlementAutoAssignmentResult> RunAsync(Guid entitlementId)
    {
        using IServiceScope scope = _provider!.CreateScope();
        IEntitlementAutoAssignmentService service = scope.ServiceProvider
            .GetRequiredService<IEntitlementAutoAssignmentService>();
        return await service.AutoAssignAsync(entitlementId);
    }

    private async Task<List<Guid>> AssignedInstallationsAsync(Guid entitlementId)
    {
        using IServiceScope scope = _provider!.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        return await db.EntitlementAssignments
            .Where(x => x.EntitlementId == entitlementId)
            .Select(x => x.InstallationId)
            .ToListAsync();
    }

    private async Task<Guid> SeedInstallationAsync(
        string displayName,
        InstallationStatus status = InstallationStatus.Active)
    {
        using IServiceScope scope = _provider!.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var installation = new Installation
        {
            Id = Guid.NewGuid(),
            OrganizationId = OrganizationId,
            InstallationKey = Guid.NewGuid(),
            DisplayName = displayName,
            Status = status,
            CredentialHash = "hash",
            CredentialSalt = "salt",
            CreatedUtc = now.AddMinutes(db.Installations.Count()),
        };
        db.Installations.Add(installation);
        await db.SaveChangesAsync();
        return installation.Id;
    }

    private async Task<Guid> SeedEntitlementAsync(
        int installationLimit,
        EntitlementStatus status = EntitlementStatus.Active)
    {
        using IServiceScope scope = _provider!.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Guid entitlementId = Guid.NewGuid();
        var entitlement = new Entitlement
        {
            Id = entitlementId,
            OrganizationId = OrganizationId,
            ProductId = ProductId,
            PlanId = PlanId,
            SourceType = EntitlementSourceType.ManualGrant,
            // Its own id, as a real grant does: (OrganizationId, SourceType, SourceId) is unique,
            // so a shared id would cap an organization at one grant.
            SourceId = entitlementId,
            Status = status,
            ValidFromUtc = now,
            InstallationLimit = installationLimit,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        db.Entitlements.Add(entitlement);
        await db.SaveChangesAsync();
        return entitlement.Id;
    }
}

/// <summary>
/// Stands in for the collaborators the outbox processor needs, so the wiring test is about whether
/// an activated entitlement reaches a site and not about licence signing or notification delivery.
/// </summary>
internal sealed class NoopLicenseIssuance : ILicenseIssuanceService
{
    public Task<PortalCommerceLicenseDto> EnsureLicenseForAssignmentAsync(
        Guid entitlementAssignmentId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new PortalCommerceLicenseDto
        {
            Id = Guid.NewGuid(),
            OrganizationId = Guid.NewGuid(),
            ProductId = Guid.NewGuid(),
            Status = "Active",
            HumanStatus = "Licensed",
            EntitlementAssignmentId = entitlementAssignmentId,
        });
}

internal sealed class NoopNotificationDelivery : INotificationDeliveryService
{
    public Task ProcessOutboxPayloadAsync(string payloadJson, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task DeliverEventAsync(Guid notificationEventId, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}

internal sealed class NoopAlertSink : IOperationalAlertSink
{
    public Task RaiseAsync(OperationalAlert alert, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task ResolveAsync(string dedupeKey, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<IReadOnlyList<OperationalAlertStateDto>> ListActiveAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<OperationalAlertStateDto>>([]);
}
