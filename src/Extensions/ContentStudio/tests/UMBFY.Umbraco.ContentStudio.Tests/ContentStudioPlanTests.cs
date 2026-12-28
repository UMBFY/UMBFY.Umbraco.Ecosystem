using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Licensing;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using UMBFY.Umbraco.Shared.Licensing;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>What a website may start with its plan. The numbers here are not the numbers of any real plan.</summary>
public sealed class ContentStudioPlanTests
{
    private readonly PlanTestSite _site = new() { Limits = { [ContentStudioLimits.Pages] = 3, [ContentStudioLimits.Connections] = 2 } };
    private readonly InMemoryGenerationJobStore _jobs = new();
    private readonly InMemoryProposalStore _proposals;
    private readonly PlanCheckedJobStore _checked;

    public ContentStudioPlanTests()
    {
        _proposals = new InMemoryProposalStore(_jobs);
        _checked = new PlanCheckedJobStore(_jobs, _site.Plan);
    }

    [Theory]
    [InlineData("localhost", null)]
    [InlineData("site.test", null)]
    [InlineData(null, "https://localhost:44300/")]
    public async Task ALocalTestSite_HasEverything_AndAsksNobody(string? browser, string? main)
    {
        var site = new PlanTestSite(browser) { State = UmbfyLicenseState.Unlicensed, PortalIsDown = true };
        site.Hosting.ApplicationMainUrl = main is null ? null! : new Uri(main);
        var jobs = new PlanCheckedJobStore(_jobs, site.Plan);

        foreach (GenerationJobDto job in new[] { Page(), Translation("de-DE"), Job(PagePlanJobTypes.Picture) })
            Assert.True((await CreateAsync(job, jobs)).Created);
        await site.Plan.EnsureConnectionsAsync(50, adding: true);

        ContentStudioPlanView view = await site.Plan.GetAsync();
        Assert.Equal((ContentStudioPlanStates.Development, ContentStudioFeatures.All.Count), (view.State, view.Features.Count));
        Assert.Empty(site.Asked);
        Assert.Empty(site.Uses.Rows);
    }

    [Theory]
    [InlineData("www.example.com", "https://localhost/")]
    [InlineData(null, "https://www.example.com/")]
    [InlineData(null, null)]
    public async Task ALiveOrUnknownAddress_IsNeverALocalTestSite(string? browser, string? main)
    {
        var site = new PlanTestSite(browser) { State = UmbfyLicenseState.Unlicensed };
        site.Hosting.ApplicationMainUrl = main is null ? null! : new Uri(main);

        await Assert.ThrowsAsync<ContentStudioPlanException>(() => site.Plan.EnsureAsync(ContentStudioFeatures.Text));
    }

    [Theory]
    [InlineData(UmbfyLicenseState.Unlicensed, "choose the free plan")]
    [InlineData(UmbfyLicenseState.Expired, "Your Free plan has ended")]
    [InlineData(UmbfyLicenseState.Unavailable, "cannot be reached now")]
    public async Task WithoutAUsablePlan_NothingStarts_AndTheMessageSaysWhy(UmbfyLicenseState state, string expected)
    {
        _site.State = state;

        var refused = await Assert.ThrowsAsync<ContentStudioPlanException>(() => CreateAsync(Job("generate-fields")));

        Assert.Contains(expected, refused.Message, StringComparison.Ordinal);
        ContentStudioPlanView view = await _site.Plan.GetAsync();
        Assert.Equal((ContentStudioPlanStates.None, refused.Message, 0), (view.State, view.Message, view.Features.Count));
        Assert.Equal(0, (await _jobs.ListAsync(new GenerationJobListQuery { Take = 10 })).Total);
    }

    [Fact]
    public async Task ASiteThatWasJustConnectedOrUpgraded_DoesNotWaitForTheRememberedLicence()
    {
        _site.State = UmbfyLicenseState.Unlicensed;
        _site.NotYetKnown = () => _site.State = UmbfyLicenseState.Active;
        Assert.Equal(ContentStudioPlanStates.Active, (await _site.Plan.GetAsync()).State);

        // Asking again and again does not reach the portal every time.
        _site.NotYetKnown = () => _site.Features = null;
        await Assert.ThrowsAsync<ContentStudioPlanException>(() => _site.Plan.EnsureAsync(ContentStudioFeatures.Pictures));
        Assert.Equal(1, _site.Refreshes);
        _site.Time.Now += TimeSpan.FromSeconds(16);
        await _site.Plan.EnsureAsync(ContentStudioFeatures.Pictures);
        Assert.Equal(2, _site.Refreshes);

        // A plan that includes everything asked for is not checked again.
        _site.Time.Now += TimeSpan.FromSeconds(16);
        await _site.Plan.EnsureAsync(ContentStudioFeatures.Pictures);
        await _site.Plan.EnsureConnectionsAsync(1, adding: true);
        Assert.Equal(2, _site.Refreshes);
    }

    [Fact]
    public async Task ASiteWithoutTheHub_HasNoPlan()
    {
        var plan = new ContentStudioPlan(
            new ServiceCollection().BuildServiceProvider(), _site.Http, _site.Hosting, _site.Uses, _site.Time);

        Assert.Equal(ContentStudioPlanStates.None, (await plan.GetAsync()).State);
        await Assert.ThrowsAsync<ContentStudioPlanException>(() => plan.ReservePageAsync("page:1", Guid.NewGuid()));
    }

    [Theory]
    [InlineData(PagePlanJobTypes.Picture, "Pictures made by AI")]
    [InlineData(BusinessDiscoveryJobTypes.BusinessDiscovery, "Business profile and brand voice")]
    public async Task AFeatureOutsideThePlan_IsRefusedByName(string jobType, string name)
    {
        var refused = await Assert.ThrowsAsync<ContentStudioPlanException>(() => CreateAsync(Job(jobType)));
        Assert.Contains($"“{name}” is not part of your Free plan", refused.Message, StringComparison.Ordinal);

        _site.Features = null;
        Assert.True((await CreateAsync(Job(jobType))).Created);
    }

    [Fact]
    public async Task ExistingPages_AreImprovedWithoutLimit_AlsoWhenThePortalIsDown()
    {
        _site.Features = [];
        _site.PortalIsDown = true;

        for (int i = 0; i < 10; i++)
            Assert.True((await CreateAsync(Job("generate-fields"))).Created);

        Assert.Empty(_site.Asked);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public async Task NewAndTranslatedPages_ShareTheNumberOfThePlan(int limit)
    {
        _site.Limits[ContentStudioLimits.Pages] = limit;
        for (int i = 0; i < limit; i++)
            await CreateAsync(i % 2 == 0 ? Page() : Translation("de-DE"));

        var refused = await Assert.ThrowsAsync<ContentStudioPlanException>(() => CreateAsync(Page()));

        Assert.Contains($"All {limit} new or translated pages of your Free plan are used", refused.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<ContentStudioPlanException>(() => CreateAsync(Job(PagePlanJobTypes.PagePlan)));
        Assert.True((await CreateAsync(Job("generate-fields"))).Created);
        Assert.Equal(limit, _site.Counted);
        Assert.Equal(new ContentStudioPageAllowance(limit, limit, 0), (await _site.Plan.GetAsync()).Pages);

        // A bigger plan needs no new version of the package.
        _site.Limits[ContentStudioLimits.Pages] = limit + 1;
        Assert.True((await CreateAsync(Page())).Created);
    }

    [Fact]
    public async Task AskingForMoreThanIsLeft_IsSaidBeforeAnythingIsHeld()
    {
        await CreateAsync(Page());
        string[] four = [.. Enumerable.Range(0, 4).Select(_ => ContentStudioPlan.NewPage(Guid.NewGuid()))];

        var refused = await Assert.ThrowsAsync<ContentStudioPlanException>(() => _site.Plan.EnsurePagesLeftAsync(four));

        Assert.Contains("needs 4 pages, and your Free plan has 2 of 3 left", refused.Message, StringComparison.Ordinal);
        await _site.Plan.EnsurePagesLeftAsync(four[..2]);
        Assert.Equal(1, _site.Counted);
    }

    [Fact]
    public async Task TheSamePage_IsCountedOnce()
    {
        _site.Limits[ContentStudioLimits.Pages] = 1;
        GenerationJobDto first = Page();
        await CreateAsync(first);

        Assert.True((await CreateAsync(Page(PlanOf(first)))).Created);
        Assert.True((await CreateAsync(Page(PlanOf(first), rewrite: true))).Created);
        await _site.Plan.EnsurePagesLeftAsync([ContentStudioPlan.NewPage(PlanOf(first))]);

        Assert.Equal(1, _site.Counted);
    }

    [Fact]
    public async Task ARequestThatIsSentTwice_KeepsThePageWithTheJobThatExists()
    {
        GenerationJobDto job = Page();
        await CreateAsync(job);
        GenerationJobDto again = Page(PlanOf(job));
        again.IdempotencyKey = job.IdempotencyKey;

        Assert.False((await CreateAsync(again)).Created);

        Assert.Equal(job.Id, Assert.Single(_site.Uses.Rows.Values).JobId);
    }

    [Fact]
    public async Task WhenThePortalCannotCount_NoNewPageStarts()
    {
        _site.PortalIsDown = true;

        var refused = await Assert.ThrowsAsync<ContentStudioPlanException>(() => CreateAsync(Page()));
        Assert.Contains("cannot be reached now", refused.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<ContentStudioPlanException>(() => _site.Plan.EnsurePagesLeftAsync(["page:1"]));
        Assert.Equal((true, (ContentStudioPageAllowance?)null), await ViewAsync());

        // A plan without this limit does not claim that something is unknown.
        _site.Limits.Clear();
        Assert.Equal((false, (ContentStudioPageAllowance?)null), await ViewAsync());

        async Task<(bool, ContentStudioPageAllowance?)> ViewAsync()
        {
            ContentStudioPlanView view = await _site.Plan.GetAsync();
            return (view.PagesUnknown, view.Pages);
        }
    }

    [Fact]
    public async Task APlanWithoutLimits_KeepsNoList()
    {
        _site.Limits.Clear();
        _site.Features = null;

        for (int i = 0; i < 10; i++)
            await CreateAsync(Page());

        await _site.Plan.EnsureConnectionsAsync(50, adding: true);
        Assert.Empty(_site.Uses.Rows);
        Assert.Null((await _site.Plan.GetAsync()).Pages);
    }

    [Fact]
    public async Task Connections_StopAtTheNumberOfThePlan()
    {
        await _site.Plan.EnsureConnectionsAsync(2, adding: true);

        var adding = await Assert.ThrowsAsync<ContentStudioPlanException>(() => _site.Plan.EnsureConnectionsAsync(3, adding: true));
        var using_ = await Assert.ThrowsAsync<ContentStudioPlanException>(() => _site.Plan.EnsureConnectionsAsync(3, adding: false));

        Assert.StartsWith("Your Free plan includes 2 AI connections. Switch off", adding.Message, StringComparison.Ordinal);
        Assert.Contains("3 are switched on", using_.Message, StringComparison.Ordinal);
        Assert.Equal(2, (await _site.Plan.GetAsync()).Connections);
    }

    [Theory]
    [InlineData(GenerationJobStates.Completed, PlanUseStates.Used, 1)]
    [InlineData(GenerationJobStates.Failed, PlanUseStates.Returned, 0)]
    [InlineData(GenerationJobStates.Cancelled, PlanUseStates.Returned, 0)]
    [InlineData(GenerationJobStates.Running, PlanUseStates.Held, 1)]
    public async Task OnlyAFinishedPage_StaysCounted(string ended, string expected, int counted)
    {
        GenerationJobDto job = Page();
        await CreateAsync(job);
        EndAs(job, ended);

        await SettleAsync();
        await SettleAsync();

        PlanUseDto use = Assert.Single(_site.Uses.Rows.Values);
        Assert.Equal((expected, true, counted), (use.State, use.Settled, _site.Counted));
        Assert.Equal(ended == GenerationJobStates.Completed, _site.Confirmed.Values.Contains(true));
        Assert.Equal(ended == GenerationJobStates.Running ? 0 : 1, _site.Asked.Count(a => a is "confirm" or "release"));
    }

    [Fact]
    public async Task ARejectedResult_GivesThePageBack_AndTryingAgainCountsAgain()
    {
        GenerationJobDto job = Page();
        await CreateAsync(job);
        job.ProposalId = Guid.NewGuid();
        EndAs(job, GenerationJobStates.Completed);
        var proposal = new ProposalDto { Id = job.ProposalId, JobId = job.Id, State = ProposalStates.ReadyForReview };
        _proposals.Seed(proposal, []);
        await SettleAsync();
        Assert.Equal(1, _site.Counted);

        proposal.State = ProposalStates.Rejected;
        _proposals.Seed(proposal, []);
        await SettleAsync();
        Assert.Equal(0, _site.Counted);

        await CreateAsync(Page(PlanOf(job)));
        Assert.Equal(1, _site.Counted);
        Assert.Equal(PlanUseStates.Held, Assert.Single(_site.Uses.Rows.Values).State);
    }

    [Fact]
    public async Task WhatThePortalDidNotHear_IsToldLater()
    {
        GenerationJobDto job = Page();
        await CreateAsync(job);
        EndAs(job, GenerationJobStates.Failed);
        _site.PortalIsDown = true;
        await SettleAsync();
        Assert.Equal((PlanUseStates.Returned, false), State());

        _site.PortalIsDown = false;
        await SettleAsync();

        Assert.Equal((PlanUseStates.Returned, true), State());
        Assert.Equal(0, _site.Counted);

        (string, bool) State() => _site.Uses.Rows.Values.Select(u => (u.State, u.Settled)).Single();
    }

    [Fact]
    public async Task APageWhoseJobWasNeverStored_IsGivenBackLater()
    {
        await _site.Plan.ReservePageAsync("page:1", Guid.NewGuid());
        await SettleAsync();
        Assert.Equal(1, _site.Counted);

        _site.Time.Now += TimeSpan.FromMinutes(11);
        await SettleAsync();

        Assert.Equal(0, _site.Counted);
    }

    [Fact]
    public void EveryKeyHasTheFormThatThePortalAccepts()
    {
        Assert.All(
            [.. ContentStudioFeatures.All.Select(f => f.Key), ContentStudioLimits.Connections],
            key => Assert.Matches("^content-studio\\.[a-z-]+$", key));
        Assert.True(ContentStudioPlan.TranslatedPage(Guid.NewGuid(), "zh-Hant-TW").Length <= 100);
        Assert.Equal(
            [ContentStudioFeatures.Text], ContentStudioFeatures.All.Where(f => f.Core).Select(f => f.Key));
    }

    /// <summary>
    /// The portal offers these features for a plan. After a change, write the file again with:
    /// UMBFY_UPDATE_GENERATED=1 dotnet test --filter PortalCapabilityCatalog
    /// </summary>
    [Fact]
    public void PortalCapabilityCatalog_MatchesThePackage()
    {
        string expected = (JsonSerializer.Serialize(
            ContentStudioFeatures.All.Select(f => new { key = f.Key, name = f.Name, group = f.Group, core = f.Core }),
            new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n").Replace("\r\n", "\n");
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "LICENSE-COMMERCIAL.txt")))
            root = root.Parent;
        string path = Path.Combine(
            root!.FullName, "src", "Ecosystem", "UMBFY.Ecosystem.Application", "Catalog", ContentStudioConstants.PackageId + ".capabilities.json");
        if (Environment.GetEnvironmentVariable("UMBFY_UPDATE_GENERATED") == "1")
            File.WriteAllText(path, expected);

        Assert.True(File.Exists(path), "Missing " + path);
        Assert.Equal(expected, File.ReadAllText(path).Replace("\r\n", "\n"));
    }

    private Task<GenerationJobCreateResult> CreateAsync(GenerationJobDto job, PlanCheckedJobStore? jobs = null) =>
        (jobs ?? _checked).CreateAsync(job, new GenerationJobAuditDto { JobId = job.Id });

    private void EndAs(GenerationJobDto job, string state)
    {
        job.State = state;
        _jobs.SeedRunning(job);
    }

    private async Task SettleAsync()
    {
        await using ServiceProvider services = new ServiceCollection()
            .AddSingleton<IPlanUseStore>(_site.Uses)
            .AddSingleton<IGenerationJobStore>(_checked)
            .AddSingleton<IProposalStore>(_proposals)
            .AddSingleton<UMBFY.Umbraco.Shared.Ecosystem.IUmbfyAllowanceClient>(_site)
            .BuildServiceProvider();
        using var settler = new PlanUseSettler(
            services.GetRequiredService<IServiceScopeFactory>(), _site.Time, NullLogger<PlanUseSettler>.Instance);
        await settler.SettleAsync(CancellationToken.None);
    }

    private static Guid PlanOf(GenerationJobDto job) => PagePlanJobContextJson.Deserialize(job.JobContextJson)!.PlanProposalId;

    private static GenerationJobDto Page(Guid? plan = null, bool rewrite = false)
    {
        GenerationJobDto job = Job(PagePlanJobTypes.PageContent);
        job.JobContextJson = PagePlanJobContextJson.Serialize(new PagePlanJobContext
        {
            PlanProposalId = plan ?? Guid.NewGuid(),
            Rewrite = rewrite ? new(Guid.NewGuid(), "section", "shorter") : null,
        });
        return job;
    }

    private static GenerationJobDto Translation(string culture)
    {
        GenerationJobDto job = Job(PagePlanJobTypes.Translation);
        job.Culture = culture;
        return job;
    }

    private static GenerationJobDto Job(string jobType) => new()
    {
        Id = Guid.NewGuid(),
        JobType = jobType,
        State = GenerationJobStates.Queued,
        ContentKey = Guid.NewGuid(),
        Culture = "en-US",
        IdempotencyKey = Guid.NewGuid().ToString("N"),
        CreatedUtc = DateTime.UtcNow,
        ExpiresUtc = DateTime.UtcNow.AddDays(1),
    };
}
