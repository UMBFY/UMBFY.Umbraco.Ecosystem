using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Services;
using Xunit;

namespace UMBFY.Ecosystem.Infrastructure.Tests;

/// <summary>
/// Keeping the catalogue in line with what is actually published.
/// </summary>
/// <remarks>
/// The catalogue was a hardcoded list and had drifted both ways: it carried Hub, which is not on
/// nuget.org, and omitted Shared, which is. These pin the rules that stop a sync doing damage while
/// it fixes that: it adds and refreshes, it never deletes, and it never overwrites an operator's
/// own words.
/// </remarks>
public sealed class PackageCatalogSyncTests : IAsyncLifetime
{
    private SqliteConnection? _connection;
    private ServiceProvider? _provider;
    private readonly StubFeed _feed = new();

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<EcosystemDbContext>(o => o.UseSqlite(_connection));
        services.AddSingleton<IPackageFeed>(_feed);
        services.AddSingleton<IAdminAuditService, NoopAudit>();
        services.Configure<EcosystemPackageFeedOptions>(o => o.CreateDraftProducts = false);
        services.AddScoped<IPackageCatalogSyncService, PackageCatalogSyncService>();
        _provider = services.BuildServiceProvider();

        using IServiceScope scope = _provider.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        await db.Database.EnsureCreatedAsync();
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
    public async Task A_package_the_catalogue_has_never_seen_is_written()
    {
        _feed.Packages = [Package("UMBFY.Umbraco.Shared", "1.0.0")];

        PackageCatalogSyncResult result = await SyncAsync();

        Assert.Equal(1, result.Discovered);
        Assert.Equal(1, result.PackagesAdded);
        CatalogPackage row = Assert.Single(await RowsAsync());
        Assert.Equal("UMBFY.Umbraco.Shared", row.PackageId);
        Assert.Equal("1.0.0", row.LatestStableVersion);
    }

    [Fact]
    public async Task Running_it_again_writes_nothing_new()
    {
        _feed.Packages = [Package("UMBFY.Umbraco.Shared", "1.0.0")];
        await SyncAsync();

        PackageCatalogSyncResult second = await SyncAsync();

        // It runs on a timer, so writing on every pass would churn the table for ever.
        Assert.Equal(0, second.PackagesAdded);
        Assert.Equal(0, second.PackagesUpdated);
        Assert.Single(await RowsAsync());
    }

    [Fact]
    public async Task A_new_release_moves_the_version()
    {
        _feed.Packages = [Package("UMBFY.Umbraco.Shared", "1.0.0")];
        await SyncAsync();

        _feed.Packages = [Package("UMBFY.Umbraco.Shared", "1.1.0")];
        PackageCatalogSyncResult result = await SyncAsync();

        Assert.Equal(1, result.PackagesUpdated);
        Assert.Equal("1.1.0", (await RowsAsync()).Single().LatestStableVersion);
    }

    [Fact]
    public async Task An_operators_own_wording_is_left_alone()
    {
        _feed.Packages = [Package("UMBFY.Umbraco.Shared", "1.0.0", description: "Nuspec text.")];
        await SyncAsync();

        using (IServiceScope edit = _provider!.CreateScope())
        {
            EcosystemDbContext db = edit.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            CatalogPackage row = await db.CatalogPackages.SingleAsync();
            row.Name = "Shared contracts, as we describe them";
            row.Description = "Written by a person who knows the product.";
            await db.SaveChangesAsync();
        }

        _feed.Packages = [Package("UMBFY.Umbraco.Shared", "1.2.0", description: "Nuspec text.")];
        await SyncAsync();

        // A sync that rewrote these every few hours would make the catalogue pointless to edit.
        CatalogPackage after = (await RowsAsync()).Single();
        Assert.Equal("Shared contracts, as we describe them", after.Name);
        Assert.Equal("Written by a person who knows the product.", after.Description);
        Assert.Equal("1.2.0", after.LatestStableVersion);
    }

    [Fact]
    public async Task A_package_that_leaves_the_feed_is_not_deleted()
    {
        _feed.Packages = [Package("UMBFY.Umbraco.Shared", "1.0.0")];
        await SyncAsync();

        // Unlisted, yanked, or a feed having a bad day. Customers may still be running it, and the
        // catalogue is what names their installed packages.
        _feed.Packages = [Package("UMBFY.Umbraco.MediaOrder", "0.1.1")];
        await SyncAsync();

        List<CatalogPackage> rows = await RowsAsync();
        Assert.Equal(2, rows.Count);
        Assert.Contains(rows, x => x.PackageId == "UMBFY.Umbraco.Shared");
    }

    [Fact]
    public async Task An_empty_answer_changes_nothing()
    {
        _feed.Packages = [Package("UMBFY.Umbraco.Shared", "1.0.0")];
        await SyncAsync();

        _feed.Packages = [];
        PackageCatalogSyncResult result = await SyncAsync();

        // One odd response must never be able to empty the catalogue.
        Assert.Equal(0, result.Discovered);
        Assert.Single(await RowsAsync());
    }

    [Fact]
    public async Task Draft_products_are_created_only_when_asked_and_never_twice()
    {
        using ServiceProvider provider = BuildProvider(createDraftProducts: true);
        _feed.Packages = [Package("UMBFY.Umbraco.MediaOrder", "0.1.1")];

        PackageCatalogSyncResult first = await SyncAsync(provider);
        Assert.Equal(1, first.DraftProductsCreated);

        PackageCatalogSyncResult second = await SyncAsync(provider);
        Assert.Equal(0, second.DraftProductsCreated);

        using IServiceScope scope = provider.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        Product product = await db.Products.SingleAsync();
        // A draft sells nothing: it waits for a plan and a price, which the feed knows nothing about.
        Assert.Equal(ProductCatalogStatus.Draft, product.Status);
        Assert.Equal("UMBFY.Umbraco.MediaOrder", product.PackageId);
    }

    [Fact]
    public async Task A_retired_product_tells_the_sync_this_package_is_not_for_sale()
    {
        using ServiceProvider provider = BuildProvider(createDraftProducts: true);
        _feed.Packages = [Package("UMBFY.Umbraco.Shared", "1.0.0")];
        await SyncAsync(provider);

        using (IServiceScope retire = provider.CreateScope())
        {
            EcosystemDbContext db = retire.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            Product product = await db.Products.SingleAsync();
            product.Status = ProductCatalogStatus.Retired;
            await db.SaveChangesAsync();
        }

        PackageCatalogSyncResult again = await SyncAsync(provider);

        // Retiring it is how an operator says "a contracts library is not a product". Proposing it
        // again every six hours would be nagging.
        Assert.Equal(0, again.DraftProductsCreated);
        Assert.Equal(1, again.Skipped);
    }

    private ServiceProvider BuildProvider(bool createDraftProducts)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<EcosystemDbContext>(o => o.UseSqlite(_connection!));
        services.AddSingleton<IPackageFeed>(_feed);
        services.AddSingleton<IAdminAuditService, NoopAudit>();
        services.Configure<EcosystemPackageFeedOptions>(o => o.CreateDraftProducts = createDraftProducts);
        services.AddScoped<IPackageCatalogSyncService, PackageCatalogSyncService>();
        return services.BuildServiceProvider();
    }

    private Task<PackageCatalogSyncResult> SyncAsync() => SyncAsync(_provider!);

    private static async Task<PackageCatalogSyncResult> SyncAsync(ServiceProvider provider)
    {
        using IServiceScope scope = provider.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IPackageCatalogSyncService>().SyncAsync();
    }

    private async Task<List<CatalogPackage>> RowsAsync()
    {
        using IServiceScope scope = _provider!.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        return await db.CatalogPackages.AsNoTracking().ToListAsync();
    }

    private static PublishedPackage Package(string id, string version, string? description = "From the nuspec.") =>
        new(id, version, id.Split('.').Last(), description, null);

    private sealed class StubFeed : IPackageFeed
    {
        public IReadOnlyList<PublishedPackage> Packages { get; set; } = [];

        public Task<IReadOnlyList<PublishedPackage>> ListPublishedAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Packages);
    }

    /// <summary>The sync audits what it did; these tests are about the catalogue, not the trail.</summary>
    private sealed class NoopAudit : IAdminAuditService
    {
        public Task WriteAsync(
            Guid? operatorId,
            string? operatorEmail,
            string action,
            string targetType,
            string? targetId,
            AdminAuditOutcome outcome,
            string? reason = null,
            string? correlationId = null,
            string? detailJson = null,
            CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<AdminPagedResultDto<AdminAuditEventDto>> QueryAsync(
            string? operatorEmail,
            string? action,
            string? targetType,
            DateTimeOffset? fromUtc,
            DateTimeOffset? toUtc,
            int skip,
            int take,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("Not used by these tests.");
    }
}
