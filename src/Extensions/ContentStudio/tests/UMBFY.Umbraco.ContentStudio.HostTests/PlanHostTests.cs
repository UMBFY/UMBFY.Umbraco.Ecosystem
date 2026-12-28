using System.Net;
using UMBFY.Umbraco.ContentStudio.Licensing;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.HostTests;

/// <summary>The list of counted pages in a real database, and that a site really uses the plan.</summary>
[Collection(ContentStudioHostCollection.Name)]
public sealed class PlanHostTests(ContentStudioHost host)
{
    private IPlanUseStore Uses => host.Get<IPlanUseStore>();

    [Fact]
    public async Task EveryJobOfASite_PassesThePlan()
    {
        Assert.IsType<PlanCheckedJobStore>(host.Get<IGenerationJobStore>());
        Assert.Contains(host.Services.GetServices<IHostedService>(), s => s is PlanUseSettler);
        Assert.Equal(ContentStudioPlanStates.Development, (await host.Get<IContentStudioPlan>().GetAsync()).State);
        using HttpClient visitor = host.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync("/umbraco/management/api/v1/umbfy/content-studio/plan")).StatusCode);
    }

    [Fact]
    public async Task ACountedPage_IsStoredOnce_AndOnlyItsOwnJobChangesIt()
    {
        PlanUseDto first = Held();
        await Uses.SaveAsync(first);
        PlanUseDto second = Held(first.Reference);
        await Uses.SaveAsync(second);

        Assert.False(await Uses.TryUpdateAsync(first, PlanUseStates.Used, settled: false, Now));
        Assert.True(await Uses.TryUpdateAsync(second, PlanUseStates.Used, settled: false, Now));
        Assert.False(await Uses.TryUpdateAsync(second, PlanUseStates.Returned, settled: false, Now));

        PlanUseDto stored = Assert.Single(await Uses.GetAsync([first.Reference, "page:unknown"]));
        Assert.Equal((second.JobId, PlanUseStates.Used, false), (stored.JobId, stored.State, stored.Settled));
        Assert.Empty(await Uses.GetAsync([]));
    }

    [Fact]
    public async Task OnlyPagesThatCanStillChange_AreLookedAt()
    {
        DateTime old = Now.AddDays(-40);
        PlanUseDto held = Held(), untold = Held(), recent = Held(), done = Held(), returned = Held();
        (held.UpdatedUtc, untold.UpdatedUtc, done.UpdatedUtc, returned.UpdatedUtc) = (Now, old, old, Now);
        (untold.State, untold.Settled) = (PlanUseStates.Used, false);
        recent.State = done.State = PlanUseStates.Used;
        returned.State = PlanUseStates.Returned;
        PlanUseDto[] all = [held, untold, recent, done, returned];
        foreach (PlanUseDto use in all)
            await Uses.SaveAsync(use);

        HashSet<string> open = [.. (await Uses.ListOpenAsync(Now.AddDays(-30))).Select(u => u.Reference)];

        Assert.Equal([true, true, true, false, false], all.Select(u => open.Contains(u.Reference)));
    }

    [Fact]
    public async Task TheSamePageAskedForAtTheSameMoment_IsStoredOnce()
    {
        string reference = Held().Reference;

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => Uses.SaveAsync(Held(reference)))));

        Assert.Single(await Uses.GetAsync([reference]));
    }

    private static DateTime Now => DateTime.UtcNow;

    private static PlanUseDto Held(string? reference = null) => new()
    {
        Reference = reference ?? ContentStudioPlan.NewPage(Guid.NewGuid()),
        JobId = Guid.NewGuid(),
        State = PlanUseStates.Held,
        Settled = true,
        UpdatedUtc = Now,
    };
}
