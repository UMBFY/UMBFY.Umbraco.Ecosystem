using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Services;
using Xunit;

namespace UMBFY.Ecosystem.Infrastructure.Tests;

/// <summary>Free licences that websites get by themselves, and the pages counted against them.</summary>
public sealed class FreePlanAllowanceTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly Clock _clock = new();
    private EcosystemDbContext _db = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        _db = new EcosystemDbContext(new DbContextOptionsBuilder<EcosystemDbContext>().UseSqlite(_connection).Options);
        await _db.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task A_linked_website_gets_the_free_plan_once()
    {
        FreePlanSeed site = await FreePlanSeed.CreateAsync(_db);

        Assert.Equal(1, await FreePlans().EnsureAsync(site.InstallationId));
        Assert.Equal(0, await FreePlans().EnsureAsync(site.InstallationId));

        Entitlement entitlement = await _db.Entitlements.AsNoTracking().SingleAsync();
        Assert.Equal(EntitlementSourceType.FreePlan, entitlement.SourceType);
        EntitlementAssignment assignment = await _db.EntitlementAssignments.AsNoTracking().SingleAsync();
        Assert.True(await _db.CommercialOutboxMessages.AnyAsync(x => x.Type == "AssignmentCreated" && x.AggregateId == assignment.Id));
    }

    [Fact]
    public async Task Every_website_of_an_account_shares_one_free_entitlement()
    {
        FreePlanSeed site = await FreePlanSeed.CreateAsync(_db);
        Guid second = await site.AddInstallationAsync(_db, "other.example.org");

        await FreePlans().EnsureAsync(site.InstallationId);
        await FreePlans().EnsureAsync(second);

        Assert.Equal(1, await _db.Entitlements.CountAsync());
        Assert.Equal(2, await _db.EntitlementAssignments.CountAsync());
    }

    [Fact]
    public async Task A_website_nobody_linked_gets_nothing()
    {
        FreePlanSeed site = await FreePlanSeed.CreateAsync(_db, linked: false);

        Assert.Equal(0, await FreePlans().EnsureAsync(site.InstallationId));
        Assert.Empty(await _db.Entitlements.ToListAsync());
    }

    [Fact]
    public async Task A_heartbeat_does_not_undo_a_suspension()
    {
        FreePlanSeed site = await FreePlanSeed.CreateAsync(_db);
        await FreePlans().EnsureAsync(site.InstallationId);
        await _db.Entitlements.ExecuteUpdateAsync(x => x.SetProperty(e => e.Status, EntitlementStatus.Suspended));
        Guid second = await site.AddInstallationAsync(_db, "other.example.org");

        Assert.Equal(0, await FreePlans().EnsureAsync(second));
        Assert.Equal(EntitlementStatus.Suspended, (await _db.Entitlements.AsNoTracking().SingleAsync()).Status);
    }

    [Fact]
    public async Task A_bought_plan_still_finds_a_website_that_is_on_free()
    {
        FreePlanSeed site = await FreePlanSeed.CreateAsync(_db);
        await FreePlans().EnsureAsync(site.InstallationId);
        Guid bought = await site.BuyAsync(_db);

        EntitlementAutoAssignmentResult result = await new EntitlementAutoAssignmentService(_db).AutoAssignAsync(bought);

        Assert.Equal(1, result.Assigned);
    }

    [Fact]
    public async Task Pages_are_held_all_or_none()
    {
        FreePlanSeed site = await LicensedAsync();

        AllowanceReservationDto three = await ReserveAsync(site.InstallationId, "a", "b", "c");
        AllowanceReservationDto tooMany = await ReserveAsync(site.InstallationId, "d", "e", "f");
        AllowanceReservationDto two = await ReserveAsync(site.InstallationId, "d", "e");

        Assert.True(three.Allowed);
        Assert.Equal(2, three.Remaining);
        Assert.False(tooMany.Allowed);
        Assert.Equal(AllowanceReasons.LimitReached, tooMany.Reason);
        Assert.Equal(3, tooMany.Used);
        Assert.True(two.Allowed);
        Assert.Equal(0, two.Remaining);
    }

    [Fact]
    public async Task Asking_again_for_the_same_page_costs_nothing()
    {
        FreePlanSeed site = await LicensedAsync(limit: 1);

        Assert.True((await ReserveAsync(site.InstallationId, "a")).Allowed);
        Assert.True((await ReserveAsync(site.InstallationId, "a")).Allowed);
        await Allowances().ConfirmAsync(site.InstallationId, FreePlanSeed.PackageId, FreePlanSeed.Key, ["a"]);
        AllowanceReservationDto again = await ReserveAsync(site.InstallationId, "a");

        Assert.True(again.Allowed);
        Assert.Equal(1, again.Used);
        Assert.Equal(AllowanceUseStatus.Used, (await _db.AllowanceUses.AsNoTracking().SingleAsync()).Status);
    }

    [Fact]
    public async Task A_page_that_failed_gives_its_place_back()
    {
        FreePlanSeed site = await LicensedAsync(limit: 1);
        await ReserveAsync(site.InstallationId, "a");

        await Allowances().ReleaseAsync(site.InstallationId, FreePlanSeed.PackageId, FreePlanSeed.Key, ["a", "never-asked"]);

        Assert.True((await ReserveAsync(site.InstallationId, "b")).Allowed);
    }

    [Fact]
    public async Task A_page_without_an_answer_is_given_back_after_a_week_and_a_finished_one_never()
    {
        FreePlanSeed site = await LicensedAsync(limit: 2);
        await ReserveAsync(site.InstallationId, "lost", "done");
        await Allowances().ConfirmAsync(site.InstallationId, FreePlanSeed.PackageId, FreePlanSeed.Key, ["done"]);

        _clock.Now += AllowanceService.ReservationLifetime + TimeSpan.FromMinutes(1);

        AllowanceDto left = Assert.Single((await Allowances().GetAsync(site.InstallationId, FreePlanSeed.PackageId)).Allowances);
        Assert.Equal(1, left.Used);
        Assert.Equal(1, left.Remaining);
    }

    [Fact]
    public async Task Installing_again_on_the_same_domain_keeps_the_count_and_another_domain_has_its_own()
    {
        FreePlanSeed site = await LicensedAsync(limit: 2);
        await ReserveAsync(site.InstallationId, "a", "b");
        Guid again = await site.AddInstallationAsync(_db, "https://www.example.com/");
        Guid other = await site.AddInstallationAsync(_db, "other.example.org");
        await FreePlans().EnsureAsync(again);
        await FreePlans().EnsureAsync(other);
        await FreePlanSeed.IssueLicencesAsync(_db);

        Assert.False((await ReserveAsync(again, "c")).Allowed);
        Assert.True((await ReserveAsync(other, "c")).Allowed);
    }

    [Fact]
    public async Task The_package_id_is_matched_in_any_casing()
    {
        FreePlanSeed site = await LicensedAsync(limit: 1);
        await ReserveAsync(site.InstallationId, "a");

        AllowanceReservationDto answer = await Allowances().ReserveAsync(
            site.InstallationId,
            FreePlanSeed.PackageId.ToUpperInvariant(),
            FreePlanSeed.Key,
            ["b"]);

        Assert.False(answer.Allowed);
    }

    [Fact]
    public async Task Without_a_licence_nothing_is_allowed()
    {
        FreePlanSeed site = await FreePlanSeed.CreateAsync(_db);

        AllowanceReservationDto answer = await ReserveAsync(site.InstallationId, "a");

        Assert.False(answer.Allowed);
        Assert.Equal(AllowanceReasons.NotLicensed, answer.Reason);
        Assert.False((await Allowances().GetAsync(site.InstallationId, FreePlanSeed.PackageId)).Licensed);
    }

    [Fact]
    public async Task A_bought_plan_lifts_the_limit_and_the_free_one_returns_when_it_ends()
    {
        FreePlanSeed site = await LicensedAsync(limit: 1);
        await ReserveAsync(site.InstallationId, "a");
        Guid bought = await site.BuyAsync(_db);
        await new EntitlementAutoAssignmentService(_db).AutoAssignAsync(bought);
        await FreePlanSeed.IssueLicencesAsync(_db);

        AllowanceReservationDto paid = await ReserveAsync(site.InstallationId, "b", "c");
        InstallationLicenseDto sent = Assert.Single(await Licences(site.InstallationId));

        Assert.True(paid.Allowed);
        Assert.Null(paid.Limit);
        Assert.Equal("Pro", sent.PlanName);
        // What a paying customer does is not recorded.
        Assert.Equal(1, await _db.AllowanceUses.CountAsync());

        await _db.Licenses.Where(x => x.EntitlementId == bought)
            .ExecuteUpdateAsync(x => x.SetProperty(l => l.Status, LicenseStatus.Expired));

        Assert.Equal("Free", Assert.Single(await Licences(site.InstallationId)).PlanName);
        Assert.False((await ReserveAsync(site.InstallationId, "d")).Allowed);
    }

    [Fact]
    public async Task The_overview_counts_websites_by_licence_and_names_those_near_their_limit()
    {
        FreePlanSeed site = await LicensedAsync(limit: 5);
        await site.AddInstallationAsync(_db, "unlicensed.example.org");
        await ReserveAsync(site.InstallationId, "a", "b", "c");
        Assert.Empty((await Allowances().SummarizeAsync(30)).NearLimit);
        await ReserveAsync(site.InstallationId, "d");

        AdminConnectedUsageDto usage = await Allowances().SummarizeAsync(30);

        AdminPackageSitesDto package = Assert.Single(usage.Packages);
        Assert.Equal((2, 0, 1, 1, 0), (package.Sites, package.Paid, package.Free, package.Unlicensed, package.NotLinked));
        AdminAllowanceLeadDto lead = Assert.Single(usage.NearLimit);
        Assert.Equal(("Free customer", 4, 5), (lead.OrganizationName, lead.Used, lead.Limit));
    }

    private async Task<FreePlanSeed> LicensedAsync(int limit = 5)
    {
        FreePlanSeed site = await FreePlanSeed.CreateAsync(_db, limit);
        await FreePlans().EnsureAsync(site.InstallationId);
        await FreePlanSeed.IssueLicencesAsync(_db);
        return site;
    }

    private Task<AllowanceReservationDto> ReserveAsync(Guid installationId, params string[] references) =>
        Allowances().ReserveAsync(installationId, FreePlanSeed.PackageId, FreePlanSeed.Key, references);

    private Task<IReadOnlyList<InstallationLicenseDto>> Licences(Guid installationId) =>
        new InstallationLicenseQueryService(_db, Microsoft.Extensions.Options.Options.Create(new EcosystemCommerceOptions())).ListForInstallationAsync(installationId);

    private AllowanceService Allowances() => new(_db, _clock);

    private FreePlanService FreePlans() => new(_db, _clock, NullLogger<FreePlanService>.Instance);

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
