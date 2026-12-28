using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Licensing;
using Xunit;

namespace UMBFY.Umbraco.Hub.Ecosystem.Tests;

/// <summary>Contract: what the Hub asks about plan allowances is what the platform answers.</summary>
public sealed class HubAllowanceContractTests : IClassFixture<HubEcosystemE2EFactory>
{
    private const string PackageId = "UMBFY.Umbraco.ContentStudio.ContractTest";
    private const string Key = "content-studio.pages";

    private readonly HubEcosystemE2EFactory _factory;

    public HubAllowanceContractTests(HubEcosystemE2EFactory factory) => _factory = factory;

    [Fact]
    public async Task A_page_is_held_counted_and_given_back()
    {
        IUmbfyAllowanceClient client = await ConnectedClientAsync();
        Assert.Equal(UmbfyAllowanceOutcome.NotLicensed, (await client.ReserveAsync(PackageId, Key, ["a"])).Outcome);
        await LicenseAsync(limit: 2);

        UmbfyAllowanceReservation held = await client.ReserveAsync(PackageId, Key, ["a", "b"]);
        UmbfyAllowanceReservation full = await client.ReserveAsync(PackageId, Key, ["c"]);

        Assert.True(held.IsAllowed);
        Assert.Equal((2, 2, 0), (held.Limit, held.Used, held.Remaining));
        Assert.Equal(UmbfyAllowanceOutcome.LimitReached, full.Outcome);
        Assert.Equal("Free", full.PlanName);

        Assert.True(await client.ConfirmAsync(PackageId, Key, ["a"]));
        Assert.True(await client.ReleaseAsync(PackageId, Key, ["b"]));
        UmbfyPackageAllowances? left = await client.GetAllowancesAsync(PackageId);
        Assert.Equal(new UmbfyAllowance(Key, 2, 1, 1), left?.Find(Key));
        Assert.Null(left?.Find("something-unlimited"));
    }

    [Fact]
    public async Task The_licence_carries_the_numbers_so_only_a_limited_plan_asks_the_portal()
    {
        var portal = (HttpUmbfyEcosystemClient)await ConnectedClientAsync();
        await LicenseAsync(limit: 2);
        CachedUmbfyLicenseContext licences = new(
            portal, Options.Create(new UmbfyEcosystemOptions()), NullLogger<CachedUmbfyLicenseContext>.Instance);

        UmbfyLicenseInfo licence = await licences.GetAsync(PackageId);
        Assert.Equal(2, licence.Limits?[Key]);

        LicensedUmbfyAllowanceClient client = new(licences, portal);
        Assert.Equal(UmbfyAllowanceOutcome.LimitReached, (await client.ReserveAsync(PackageId, Key, ["a", "b", "c"])).Outcome);

        // The portal is gone: what the licence does not limit goes on, what it limits does not.
        LicensedUmbfyAllowanceClient offline = new(licences, new LocalUmbfyEcosystemClient());
        Assert.True((await offline.ReserveAsync(PackageId, "something-unlimited", ["a"])).IsAllowed);
        Assert.Equal(UmbfyAllowanceOutcome.Unavailable, (await offline.ReserveAsync(PackageId, Key, ["d"])).Outcome);
    }

    [Theory]
    [InlineData(System.Net.HttpStatusCode.ServiceUnavailable, true)]
    [InlineData(System.Net.HttpStatusCode.Unauthorized, false)]
    public async Task An_outage_is_not_read_as_no_licence(System.Net.HttpStatusCode status, bool outage)
    {
        using HttpClient http = new(new Answer(status)) { BaseAddress = new Uri("https://ecosystem.test/") };
        HttpUmbfyEcosystemClient client = Client(http, Guid.NewGuid(), Guid.NewGuid(), "secret");

        if (outage)
        {
            await Assert.ThrowsAsync<HttpRequestException>(() => client.GetInstallationLicensesAsync());
        }
        else
        {
            Assert.Empty(await client.GetInstallationLicensesAsync());
        }
    }

    [Theory]
    [InlineData(System.Net.HttpStatusCode.ServiceUnavailable)]
    [InlineData(System.Net.HttpStatusCode.Unauthorized)]
    [InlineData(System.Net.HttpStatusCode.OK)]
    public async Task No_readable_answer_is_not_permission(System.Net.HttpStatusCode status)
    {
        using HttpClient http = new(new Answer(status)) { BaseAddress = new Uri("https://ecosystem.test/") };
        IUmbfyAllowanceClient client = Client(http, Guid.NewGuid(), Guid.NewGuid(), "secret");

        Assert.Equal(UmbfyAllowanceOutcome.Unavailable, (await client.ReserveAsync(PackageId, Key, ["a"])).Outcome);
        Assert.Null(await client.GetAllowancesAsync(PackageId));
    }

    [Fact]
    public async Task A_website_that_is_not_connected_gets_no_permission()
    {
        IUmbfyAllowanceClient client = new LocalUmbfyEcosystemClient();

        Assert.False((await client.ReserveAsync(PackageId, Key, ["a"])).IsAllowed);
        Assert.False(await client.ConfirmAsync(PackageId, Key, ["a"]));
    }

    private Guid _installationId;

    private async Task<IUmbfyAllowanceClient> ConnectedClientAsync()
    {
        HttpClient api = _factory.CreateClient();
        using HttpResponseMessage response = await api.PostAsJsonAsync(
            "/api/v1/installations/register",
            new
            {
                organizationName = "Allowance Org",
                hubVersion = "1.1.0",
                environment = "Development",
                packages = new[] { new { packageId = PackageId, version = "1.0.0" } },
            });
        response.EnsureSuccessStatusCode();
        Registration registration = (await response.Content.ReadFromJsonAsync<Registration>())!;
        _installationId = registration.InstallationId;
        return Client(_factory.CreateClient(), registration.InstallationId, registration.InstallationKey, registration.Credential);
    }

    private async Task LicenseAsync(int limit)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string limitId = Guid.NewGuid().ToString("N")[..8];
        Installation installation = await db.Installations.SingleAsync(x => x.Id == _installationId);
        Product product = new()
        {
            Id = Guid.NewGuid(),
            Code = "contract-" + limitId,
            Sku = "CONTRACT-" + limitId,
            Name = "Contract",
            PackageId = PackageId,
            Status = ProductCatalogStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        ProductPlan plan = new()
        {
            Id = Guid.NewGuid(),
            ProductId = product.Id,
            Code = "free",
            Name = "Free",
            EntitlementType = "free",
            BillingType = BillingType.Free,
            InstallationLimit = 1,
            Status = ProductPlanStatus.Active,
            AllowancesJson = $$"""{"{{Key}}":{{limit}}}""",
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        db.AddRange(product, plan, new License
        {
            Id = Guid.NewGuid(),
            OrganizationId = installation.OrganizationId,
            ProductId = product.Id,
            PlanId = plan.Id,
            InstallationId = installation.Id,
            PackageId = PackageId,
            Status = LicenseStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        await db.SaveChangesAsync();
    }

    private static HttpUmbfyEcosystemClient Client(HttpClient http, Guid installationId, Guid key, string credential) => new(
        http,
        Options.Create(new UmbfyEcosystemOptions
        {
            Enabled = true,
            BaseUrl = "https://ecosystem.test",
            InstallationId = installationId,
            InstallationKey = key,
            Credential = credential,
        }),
        NullLogger<HttpUmbfyEcosystemClient>.Instance);

    private sealed record Registration(Guid InstallationId, Guid InstallationKey, string Credential);

    /// <summary>With 200 the body is a web page, as a proxy or login wall would send.</summary>
    private sealed class Answer(System.Net.HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent("<html></html>", System.Text.Encoding.UTF8, "application/json"),
            });
    }
}
