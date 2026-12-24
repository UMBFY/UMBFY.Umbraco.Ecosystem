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

public sealed class EcosystemPersistenceTests : IAsyncLifetime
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
        services.AddScoped<ISupportSubmissionService, SupportSubmissionService>();
        services.AddScoped<IRatingService, RatingService>();
        _provider = services.BuildServiceProvider();

        using IServiceScope scope = _provider.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        await db.Database.EnsureCreatedAsync();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        db.CatalogPackages.Add(new UMBFY.Ecosystem.Domain.Entities.CatalogPackage
        {
            PackageId = "UMBFY.Umbraco.Hub",
            Name = "UMBFY Hub",
            Description = "Hub",
            LatestStableVersion = "0.1.0",
            Status = CatalogPackageStatus.Active,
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
    public async Task Support_Create_Is_Idempotent_On_ClientSubmissionId()
    {
        using IServiceScope scope = _provider!.CreateScope();
        IInstallationService installations = scope.ServiceProvider.GetRequiredService<IInstallationService>();
        ISupportSubmissionService support = scope.ServiceProvider.GetRequiredService<ISupportSubmissionService>();

        var registration = await installations.RegisterAsync(new InstallationRegistrationRequest
        {
            OrganizationName = "Test",
            HubVersion = "0.1.0",
            Environment = InstallationEnvironment.Development,
        });

        Guid clientId = Guid.NewGuid();
        var first = await support.CreateAsync(registration.InstallationId, new SupportSubmissionCreateRequest
        {
            ClientSubmissionId = clientId,
            Type = SupportSubmissionType.Bug,
            Title = "Bug",
            Description = "Something broke",
        });
        var second = await support.CreateAsync(registration.InstallationId, new SupportSubmissionCreateRequest
        {
            ClientSubmissionId = clientId,
            Type = SupportSubmissionType.Bug,
            Title = "Bug again",
            Description = "Should not create duplicate",
        });

        Assert.Equal(first.Id, second.Id);
        Assert.Equal("Bug", second.Title);
    }

    [Fact]
    public async Task Rating_Upsert_And_Tenant_Isolation()
    {
        using IServiceScope scope = _provider!.CreateScope();
        IInstallationService installations = scope.ServiceProvider.GetRequiredService<IInstallationService>();
        IRatingService ratings = scope.ServiceProvider.GetRequiredService<IRatingService>();
        ISupportSubmissionService support = scope.ServiceProvider.GetRequiredService<ISupportSubmissionService>();

        var a = await installations.RegisterAsync(new InstallationRegistrationRequest { OrganizationName = "A" });
        var b = await installations.RegisterAsync(new InstallationRegistrationRequest { OrganizationName = "B" });

        await ratings.UpsertAsync(a.InstallationId, "UMBFY.Umbraco.Hub", new RatingUpsertRequest
        {
            UserKeyHash = "user-a",
            Score = 5,
        });
        await ratings.UpsertAsync(a.InstallationId, "UMBFY.Umbraco.Hub", new RatingUpsertRequest
        {
            UserKeyHash = "user-a",
            Score = 4,
            Comment = "updated",
        });

        var owned = await ratings.GetAsync(a.InstallationId, "UMBFY.Umbraco.Hub", "user-a");
        var other = await ratings.GetAsync(b.InstallationId, "UMBFY.Umbraco.Hub", "user-a");
        Assert.NotNull(owned);
        Assert.Equal(4, owned.Score);
        Assert.Null(other);

        var submission = await support.CreateAsync(a.InstallationId, new SupportSubmissionCreateRequest
        {
            ClientSubmissionId = Guid.NewGuid(),
            Type = SupportSubmissionType.GeneralFeedback,
            Title = "Hi",
            Description = "Hello",
        });
        var foreign = await support.GetAsync(submission.Id);
        Assert.NotNull(foreign);
        Assert.Equal(a.InstallationId, foreign.InstallationId);
        Assert.NotEqual(b.InstallationId, foreign.InstallationId);
    }
}
