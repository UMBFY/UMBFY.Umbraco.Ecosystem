using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Services;
using Xunit;

namespace UMBFY.Ecosystem.Infrastructure.Tests;

/// <summary>
/// One purchase licensing several packages.
/// </summary>
/// <remarks>
/// A bundle is a commerce idea: the packages stay independent and each still finds its own licence
/// by its own package id. Buying the bundle creates one entitlement per included plan, so these
/// tests are about what the customer ends up holding, not about how a package is built.
/// </remarks>
public sealed class PlanBundleExpansionTests : IAsyncLifetime
{
    private SqliteConnection? _connection;
    private ServiceProvider? _provider;

    private static readonly Guid OrganizationId = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<EcosystemDbContext>(o => o.UseSqlite(_connection));
        services.AddScoped<IPlanBundleExpansionService, PlanBundleExpansionService>();
        services.AddScoped<IEntitlementAutoAssignmentService, EntitlementAutoAssignmentService>();
        _provider = services.BuildServiceProvider();

        using IServiceScope scope = _provider.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        await db.Database.EnsureCreatedAsync();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        db.Organizations.Add(new Organization
        {
            Id = OrganizationId,
            Name = "Bundle customer",
            Status = OrganizationStatus.Active,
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
    public async Task Buying_a_bundle_hands_over_every_plan_it_includes()
    {
        Guid starterKit = await SeedPlanAsync("Starter Kit", "UMBFY.Umbraco.StarterKit", installationLimit: 1);
        Guid mediaOrder = await SeedPlanAsync("Media Order", "UMBFY.Umbraco.MediaOrder", installationLimit: 1);
        Guid collaboration = await SeedPlanAsync("Collaboration", "UMBFY.Umbraco.Collaboration", installationLimit: 1);
        Guid suite = await SeedPlanAsync("Agency Suite", packageId: null, installationLimit: 5);
        await IncludeAsync(suite, starterKit, mediaOrder, collaboration);

        Guid purchase = await SeedEntitlementAsync(suite, installationLimit: 5);
        int created = await ExpandAsync(purchase);

        Assert.Equal(3, created);
        List<Entitlement> held = await ChildrenAsync(purchase);
        Assert.Equal(
            new[] { starterKit, mediaOrder, collaboration }.OrderBy(x => x).ToList(),
            held.Select(x => x.PlanId!.Value).OrderBy(x => x).ToList());
        Assert.All(held, x => Assert.Equal(purchase, x.ParentEntitlementId));
    }

    [Fact]
    public async Task Each_part_covers_the_sites_the_bundle_was_sold_for()
    {
        Guid starterKit = await SeedPlanAsync("Starter Kit", "UMBFY.Umbraco.StarterKit", installationLimit: 1);
        Guid suite = await SeedPlanAsync("Agency Suite", packageId: null, installationLimit: 5);
        await IncludeAsync(suite, starterKit);

        Guid purchase = await SeedEntitlementAsync(suite, installationLimit: 5);
        await ExpandAsync(purchase);

        // "Five sites" means five sites of each included package, not whatever the one-site plan
        // sells on its own. The bundle is what the customer bought.
        Entitlement child = Assert.Single(await ChildrenAsync(purchase));
        Assert.Equal(5, child.InstallationLimit);
    }

    [Fact]
    public async Task The_parts_expire_with_the_purchase()
    {
        Guid included = await SeedPlanAsync("Starter Kit", "UMBFY.Umbraco.StarterKit", installationLimit: 1);
        Guid suite = await SeedPlanAsync("Agency Suite", packageId: null, installationLimit: 1);
        await IncludeAsync(suite, included);

        DateTimeOffset expiry = DateTimeOffset.UtcNow.AddDays(30);
        Guid purchase = await SeedEntitlementAsync(suite, installationLimit: 1, validUntil: expiry);
        await ExpandAsync(purchase);

        Entitlement child = Assert.Single(await ChildrenAsync(purchase));
        Assert.Equal(expiry, child.ValidUntilUtc);
    }

    [Fact]
    public async Task Expanding_again_creates_nothing_more()
    {
        Guid included = await SeedPlanAsync("Starter Kit", "UMBFY.Umbraco.StarterKit", installationLimit: 1);
        Guid suite = await SeedPlanAsync("Agency Suite", packageId: null, installationLimit: 1);
        await IncludeAsync(suite, included);
        Guid purchase = await SeedEntitlementAsync(suite, installationLimit: 1);

        Assert.Equal(1, await ExpandAsync(purchase));

        // The outbox retries, and connecting a site re-raises activation, so this runs repeatedly by
        // design. A customer must not collect a second copy of what they bought once.
        Assert.Equal(0, await ExpandAsync(purchase));
        Assert.Single(await ChildrenAsync(purchase));
    }

    [Fact]
    public async Task A_part_is_never_itself_expanded()
    {
        Guid included = await SeedPlanAsync("Starter Kit", "UMBFY.Umbraco.StarterKit", installationLimit: 1);
        Guid suite = await SeedPlanAsync("Agency Suite", packageId: null, installationLimit: 1);
        await IncludeAsync(suite, included);
        Guid purchase = await SeedEntitlementAsync(suite, installationLimit: 1);
        await ExpandAsync(purchase);

        Entitlement child = Assert.Single(await ChildrenAsync(purchase));
        Assert.Equal(0, await ExpandAsync(child.Id));
    }

    [Fact]
    public async Task A_plan_retired_after_the_sale_is_left_out_and_the_rest_still_arrive()
    {
        Guid live = await SeedPlanAsync("Starter Kit", "UMBFY.Umbraco.StarterKit", installationLimit: 1);
        Guid retired = await SeedPlanAsync(
            "Media Order",
            "UMBFY.Umbraco.MediaOrder",
            installationLimit: 1,
            planStatus: ProductPlanStatus.Retired);
        Guid suite = await SeedPlanAsync("Agency Suite", packageId: null, installationLimit: 1);
        await IncludeAsync(suite, live, retired);

        Guid purchase = await SeedEntitlementAsync(suite, installationLimit: 1);

        // The customer is not handed something the catalogue has withdrawn, and one withdrawn plan
        // does not cost them the rest of what they paid for.
        Assert.Equal(1, await ExpandAsync(purchase));
        Entitlement child = Assert.Single(await ChildrenAsync(purchase));
        Assert.Equal(live, child.PlanId);
    }

    [Fact]
    public async Task An_ordinary_plan_expands_to_nothing()
    {
        Guid plain = await SeedPlanAsync("Starter Kit", "UMBFY.Umbraco.StarterKit", installationLimit: 1);
        Guid purchase = await SeedEntitlementAsync(plain, installationLimit: 1);

        Assert.Equal(0, await ExpandAsync(purchase));
        Assert.Empty(await ChildrenAsync(purchase));
    }

    [Fact]
    public async Task The_bundle_itself_is_never_put_on_a_site()
    {
        Guid included = await SeedPlanAsync("Starter Kit", "UMBFY.Umbraco.StarterKit", installationLimit: 1);
        Guid suite = await SeedPlanAsync("Agency Suite", packageId: null, installationLimit: 1);
        await IncludeAsync(suite, included);
        await SeedInstallationAsync();
        Guid purchase = await SeedEntitlementAsync(suite, installationLimit: 1);

        using IServiceScope scope = _provider!.CreateScope();
        IEntitlementAutoAssignmentService assign = scope.ServiceProvider
            .GetRequiredService<IEntitlementAutoAssignmentService>();
        EntitlementAutoAssignmentResult result = await assign.AutoAssignAsync(purchase);

        // The bundle is a container. Its product has no package for a site to match, so a place
        // spent on it would buy the customer nothing; the parts are what reach the site.
        Assert.Equal(0, result.Assigned);
        using IServiceScope check = _provider!.CreateScope();
        EcosystemDbContext db = check.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        Assert.False(await db.EntitlementAssignments.AnyAsync(x => x.EntitlementId == purchase));
    }

    private async Task<int> ExpandAsync(Guid entitlementId)
    {
        using IServiceScope scope = _provider!.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IPlanBundleExpansionService>()
            .ExpandAsync(entitlementId);
    }

    private async Task<List<Entitlement>> ChildrenAsync(Guid parentId)
    {
        using IServiceScope scope = _provider!.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        return await db.Entitlements.AsNoTracking()
            .Where(x => x.ParentEntitlementId == parentId)
            .ToListAsync();
    }

    private async Task IncludeAsync(Guid bundlePlanId, params Guid[] includedPlanIds)
    {
        using IServiceScope scope = _provider!.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        foreach (Guid includedPlanId in includedPlanIds)
        {
            db.PlanBundleItems.Add(new PlanBundleItem
            {
                Id = Guid.NewGuid(),
                BundlePlanId = bundlePlanId,
                IncludedPlanId = includedPlanId,
                CreatedUtc = DateTimeOffset.UtcNow,
            });
        }

        await db.SaveChangesAsync();
    }

    private async Task<Guid> SeedPlanAsync(
        string name,
        string? packageId,
        int installationLimit,
        ProductPlanStatus planStatus = ProductPlanStatus.Active)
    {
        using IServiceScope scope = _provider!.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string slug = name.ToLowerInvariant().Replace(' ', '-');
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Code = slug,
            Sku = slug.ToUpperInvariant(),
            Name = name,
            PackageId = packageId,
            Status = ProductCatalogStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        var plan = new ProductPlan
        {
            Id = Guid.NewGuid(),
            ProductId = product.Id,
            Code = slug + "-plan",
            Name = "Pro",
            EntitlementType = slug,
            BillingType = BillingType.Subscription,
            BillingInterval = BillingInterval.Monthly,
            InstallationLimit = installationLimit,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        plan.ApplyStatus(planStatus);
        db.Products.Add(product);
        db.ProductPlans.Add(plan);
        await db.SaveChangesAsync();
        return plan.Id;
    }

    private async Task<Guid> SeedEntitlementAsync(
        Guid planId,
        int installationLimit,
        DateTimeOffset? validUntil = null)
    {
        using IServiceScope scope = _provider!.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        ProductPlan plan = await db.ProductPlans.AsNoTracking().SingleAsync(x => x.Id == planId);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Guid id = Guid.NewGuid();
        db.Entitlements.Add(new Entitlement
        {
            Id = id,
            OrganizationId = OrganizationId,
            ProductId = plan.ProductId,
            PlanId = plan.Id,
            SourceType = EntitlementSourceType.Subscription,
            SourceId = id,
            Status = EntitlementStatus.Active,
            ValidFromUtc = now,
            ValidUntilUtc = validUntil,
            InstallationLimit = installationLimit,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        await db.SaveChangesAsync();
        return id;
    }

    private async Task SeedInstallationAsync()
    {
        using IServiceScope scope = _provider!.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        db.Installations.Add(new Installation
        {
            Id = Guid.NewGuid(),
            OrganizationId = OrganizationId,
            InstallationKey = Guid.NewGuid(),
            DisplayName = "Customer site",
            Status = InstallationStatus.Active,
            CredentialHash = "hash",
            CredentialSalt = "salt",
            CreatedUtc = now,
        });
        await db.SaveChangesAsync();
    }
}
