using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Security;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Services;
using Xunit;

namespace UMBFY.Ecosystem.Infrastructure.Tests;

public sealed class PackageReleaseCatalogTests : IAsyncLifetime
{
    private SqliteConnection? _connection;
    private ServiceProvider? _provider;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<EcosystemDbContext>(o => o.UseSqlite(_connection));
        services.AddSingleton<ICredentialHasher, Pbkdf2CredentialHasher>();
        services.AddScoped<INotificationPublisher, NotificationPublisher>();
        services.AddScoped<IOrganizationService, OrganizationService>();
        services.AddScoped<IInstallationService, InstallationService>();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IFreePlanService, FreePlanService>();
        services.AddScoped<IPackageReleaseCatalog, PackageReleaseCatalog>();
        services.AddScoped<IPackageReleasePublisher, PackageReleasePublisher>();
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
    public async Task Publish_And_Reject_Duplicate_Identity_Mutation()
    {
        using IServiceScope scope = _provider!.CreateScope();
        IPackageReleasePublisher publisher = scope.ServiceProvider.GetRequiredService<IPackageReleasePublisher>();
        IPackageReleaseCatalog catalog = scope.ServiceProvider.GetRequiredService<IPackageReleaseCatalog>();

        PackageReleaseDto first = await publisher.UpsertDraftOrPublishAsync(new PublishPackageReleaseRequest
        {
            PackageId = "UMBFY.Umbraco.ContentGuard",
            Version = "1.0.0",
            SupportedUmbracoRange = "[17.0.0,19.0.0)",
            Summary = "First",
            PublishImmediately = true,
        });

        Assert.Equal(nameof(ReleasePublicationStatus.Published), first.Status);

        PackageReleaseDto second = await publisher.UpsertDraftOrPublishAsync(new PublishPackageReleaseRequest
        {
            PackageId = "UMBFY.Umbraco.ContentGuard",
            Version = "1.0.0",
            SupportedUmbracoRange = "[18.0.0,19.0.0)",
            Summary = "Corrected notes",
            PublishImmediately = true,
        });

        Assert.Equal("1.0.0", second.Version);
        Assert.Equal("[17.0.0,19.0.0)", second.SupportedUmbracoRange); // identity/range not silently mutated
        Assert.Equal("Corrected notes", second.Summary);

        IReadOnlyList<PackageReleaseDto> published = await catalog.ListPublishedAsync("UMBFY.Umbraco.ContentGuard");
        Assert.Single(published);
    }

    [Fact]
    public async Task Draft_Not_Listed_As_Published()
    {
        using IServiceScope scope = _provider!.CreateScope();
        IPackageReleasePublisher publisher = scope.ServiceProvider.GetRequiredService<IPackageReleasePublisher>();
        IPackageReleaseCatalog catalog = scope.ServiceProvider.GetRequiredService<IPackageReleaseCatalog>();

        await publisher.UpsertDraftOrPublishAsync(new PublishPackageReleaseRequest
        {
            PackageId = "UMBFY.Umbraco.ContentGuard",
            Version = "9.0.0-draft",
            SupportedUmbracoRange = "[17.0.0,19.0.0)",
            PublishImmediately = false,
        });

        IReadOnlyList<PackageReleaseDto> published = await catalog.ListPublishedAsync("UMBFY.Umbraco.ContentGuard");
        Assert.DoesNotContain(published, x => x.Version == "9.0.0-draft");
    }

    [Fact]
    public async Task Withdraw_Removes_From_Recommendations()
    {
        using IServiceScope scope = _provider!.CreateScope();
        IPackageReleasePublisher publisher = scope.ServiceProvider.GetRequiredService<IPackageReleasePublisher>();
        IPackageReleaseCatalog catalog = scope.ServiceProvider.GetRequiredService<IPackageReleaseCatalog>();

        PackageReleaseDto release = await publisher.UpsertDraftOrPublishAsync(new PublishPackageReleaseRequest
        {
            PackageId = "UMBFY.Umbraco.ContentGuard",
            Version = "1.4.0",
            SupportedUmbracoRange = "[17.0.0,19.0.0)",
            PublishImmediately = true,
        });

        await publisher.WithdrawAsync(release.Id);
        PackageReleaseDto? latest = await catalog.GetLatestCompatibleAsync(
            "UMBFY.Umbraco.ContentGuard",
            "17.0.0",
            "0.1.0");
        Assert.Null(latest);
    }

    [Fact]
    public async Task Heartbeat_Upserts_And_Marks_Removed_Packages()
    {
        using IServiceScope scope = _provider!.CreateScope();
        IInstallationService installations = scope.ServiceProvider.GetRequiredService<IInstallationService>();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();

        InstallationRegistrationResult reg = await installations.RegisterAsync(new InstallationRegistrationRequest
        {
            OrganizationName = "Release Org",
            HubVersion = "0.1.0",
            UmbracoVersion = "17.0.0",
            Environment = InstallationEnvironment.Development,
            Packages =
            [
                new InstallationPackageDto { PackageId = "UMBFY.Umbraco.ContentGuard", Version = "1.0.0" },
                new InstallationPackageDto { PackageId = "UMBFY.Umbraco.Hub", Version = "0.1.0" },
            ],
        });

        await installations.HeartbeatAsync(reg.InstallationId, new InstallationHeartbeatRequest
        {
            HubVersion = "0.1.0",
            UmbracoVersion = "17.1.0",
            Packages =
            [
                new InstallationPackageDto { PackageId = "UMBFY.Umbraco.ContentGuard", Version = "1.1.0" },
            ],
        });

        var packages = await db.InstallationPackages
            .Where(x => x.InstallationId == reg.InstallationId)
            .ToListAsync();

        Assert.Equal(2, packages.Count);
        Assert.Contains(packages, x => x.PackageId == "UMBFY.Umbraco.ContentGuard"
            && x.Version == "1.1.0"
            && x.ReportingStatus == InstallationPackageReportingStatus.Reported);
        Assert.Contains(packages, x => x.PackageId == "UMBFY.Umbraco.Hub"
            && x.ReportingStatus == InstallationPackageReportingStatus.NotCurrentlyReported);

        await installations.HeartbeatAsync(reg.InstallationId, new InstallationHeartbeatRequest
        {
            Packages =
            [
                new InstallationPackageDto { PackageId = "UMBFY.Umbraco.Hub", Version = "0.1.0" },
            ],
        });

        packages = await db.InstallationPackages
            .Where(x => x.InstallationId == reg.InstallationId)
            .ToListAsync();
        Assert.Contains(packages, x => x.PackageId == "UMBFY.Umbraco.Hub"
            && x.ReportingStatus == InstallationPackageReportingStatus.Reported);
        Assert.DoesNotContain(packages, x =>
            x.PackageId == "UMBFY.Umbraco.ContentGuard"
            && x.ReportingStatus == InstallationPackageReportingStatus.Reported);
    }
}
