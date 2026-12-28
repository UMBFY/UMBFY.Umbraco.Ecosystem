using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Routing;
using UMBFY.Umbraco.ContentStudio.Licensing;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class AiRoutingServiceTests
{
    private static readonly Guid Site = AiTestContext.SiteA;
    private readonly PlanTestSite _site = new() { Features = null };
    private readonly AiTestContext _ai;
    private readonly IUser _user = new FakeUser { Key = AiTestContext.Actor };

    public AiRoutingServiceTests() => _ai = new AiTestContext(plan: _site.Plan);

    [Fact]
    public async Task ASmallerPlan_KeepsTheChoicesButDoesNotUseThem()
    {
        AiConnectionView first = await ConnectionAsync("First");
        AiConnectionView second = await ConnectionAsync("Second");
        await SaveAsync(AiTasks.Page, 0, new(first.Id, "model-a"), new(second.Id, "model-a"));
        Assert.Single((await ResolveAsync(first, null)).NextNames);

        _site.Features = [ContentStudioFeatures.Pages];
        Assert.Empty((await ResolveAsync(first, null)).NextNames);
        await Assert.ThrowsAsync<ContentStudioPlanException>(() => SaveAsync(AiTasks.Page, 1, new AiModelChoice(second.Id, "model-a")));
        await Assert.ThrowsAsync<ContentStudioPlanException>(() =>
            _ai.Routing.ResolveAsync(AiTasks.Translate, Site, first.Id, null, _user));

        _site.Features = null;
        Assert.Single((await ResolveAsync(first, null)).NextNames);
    }

    [Fact]
    public async Task MoreConnectionsThanThePlanIncludes_CannotBeSwitchedOnOrUsed()
    {
        AiConnectionView first = await ConnectionAsync("First");
        AiConnectionView second = await ConnectionAsync("Second");
        _site.Limits[ContentStudioLimits.Connections] = 1;

        await Assert.ThrowsAsync<ContentStudioPlanException>(() => ConnectionAsync("Third"));
        await Assert.ThrowsAsync<ContentStudioPlanException>(() => ResolveAsync(first, null));

        // Switching one off is always possible, and both ways to switch it on again are checked.
        second = await _ai.Connections.SetEnabledAsync(second.Id, false, second.Revision, AiTestContext.Actor);
        await ResolveAsync(first, null);
        await Assert.ThrowsAsync<ContentStudioPlanException>(() =>
            _ai.Connections.SetEnabledAsync(second.Id, true, second.Revision, AiTestContext.Actor));
        AiConnectionWriteRequest edit = AiTestContext.ApiKeyRequest("Second", secret: null);
        (edit.Enabled, edit.ExpectedRevision) = (true, second.Revision);
        await Assert.ThrowsAsync<ContentStudioPlanException>(() => _ai.Connections.UpdateAsync(second.Id, edit, AiTestContext.Actor));
    }

    [Fact]
    public async Task AConnection_AllowsItsOwnModelAndTheAddedOnes_AndNothingElse()
    {
        AiConnectionView view = await ConnectionAsync("Company", "model-b", "model-b", " model-c ");

        Assert.Equal(["model-a", "model-b", "model-c"], view.AllowedModels);
        Assert.Equal("model-a", (await ResolveAsync(view, null)).Connection.ModelId);
        Assert.Equal("model-c", (await ResolveAsync(view, "model-c")).Connection.ModelId);
        await Assert.ThrowsAsync<PagePlanningValidationException>(() => ResolveAsync(view, "model-d"));

        AiResolvedConnectionModel(await _ai.Connections.ResolveForOutboundAsync(
            view.Id, AiOutboundPurpose.ContentTransmission, Site, model: new AiModelUse("model-b")), "model-b");
        AiConnectionPolicyException refused = await Assert.ThrowsAsync<AiConnectionPolicyException>(() => _ai.Connections.ResolveForOutboundAsync(
            view.Id, AiOutboundPurpose.ContentTransmission, Site, model: new AiModelUse("model-d")));
        Assert.Equal(AiConnectionService.PolicyReason.ModelNotAllowed, refused.Reason);

        static void AiResolvedConnectionModel(AI.Abstractions.Contracts.AiResolvedConnection connection, string expected) =>
            Assert.Equal(expected, connection.ModelId);
    }

    [Fact]
    public async Task AnEditWithoutModels_KeepsTheAllowedOnes()
    {
        AiConnectionView view = await ConnectionAsync("Company", "model-b");
        AiConnectionWriteRequest edit = AiTestContext.ApiKeyRequest("Renamed", secret: null);
        edit.ExpectedRevision = view.Revision;

        AiConnectionView saved = await _ai.Connections.UpdateAsync(view.Id, edit, AiTestContext.Actor);

        Assert.Equal(["model-a", "model-b"], saved.AllowedModels);
        edit.ExpectedRevision = saved.Revision;
        edit.AllowedModels = [];
        Assert.Equal(["model-a"], (await _ai.Connections.UpdateAsync(view.Id, edit, AiTestContext.Actor)).AllowedModels);
    }

    [Fact]
    public async Task TheDefault_ComesFromTheAdministrator_AndTheRestContinuesInOrder()
    {
        AiConnectionView first = await ConnectionAsync("First", "model-b");
        AiConnectionView second = await ConnectionAsync("Second");

        AiChoicesView before = await _ai.Routing.GetAsync(Site, _user);
        Assert.Equal(new AiModelChoice(first.Id, "model-a"), before.Defaults[AiTasks.Translate]);
        Assert.Null(before.Defaults[AiTasks.Picture]);

        AiChoicesView saved = await SaveAsync(AiTasks.Translate, 0, new(second.Id, "model-a"), new(first.Id, "model-b"));

        Assert.Equal(new AiModelChoice(second.Id, "model-a"), saved.Defaults[AiTasks.Translate]);
        Assert.Equal(new AiModelChoice(first.Id, "model-a"), saved.Defaults[AiTasks.Page]);
        AiRoute route = await _ai.Routing.ResolveAsync(AiTasks.Translate, Site, second.Id, null, _user);
        Assert.Equal(["First · model-b"], route.NextNames);

        // Another model than the default continues with the default first, and other work has no fallback.
        route = await _ai.Routing.ResolveAsync(AiTasks.Translate, Site, first.Id, "model-a", _user);
        Assert.Equal(["Second · model-a", "First · model-b"], route.NextNames);
        Assert.Empty((await _ai.Routing.ResolveAsync(AiTasks.Page, Site, first.Id, null, _user)).NextNames);
    }

    [Fact]
    public async Task OnlyAConnectionWithConsent_CanBeChosenOrContinue()
    {
        AiConnectionView allowed = await ConnectionAsync("Allowed");
        AiConnectionView without = await _ai.CreateApiKeyConnectionAsync("Without");
        await SaveAsync(AiTasks.Page, 0, new(allowed.Id, "model-a"), new(without.Id, "model-a"));

        Assert.DoesNotContain((await _ai.Routing.GetAsync(Site, _user)).Options, o => o.ConnectionId == without.Id);
        Assert.Empty((await _ai.Routing.ResolveAsync(AiTasks.Page, Site, allowed.Id, null, _user)).NextNames);
    }

    [Fact]
    public async Task ASwitchedOffConnector_StopsItsConnections_AndBringsThemBackAsTheyWere()
    {
        AiConnectionView on = await ConnectionAsync("On");
        AiConnectionView off = await ConnectionAsync("Off");
        await _ai.Connections.SetEnabledAsync(off.Id, false, off.Revision, AiTestContext.Actor);

        await _ai.Routing.SetConnectorEnabledAsync(FakeAiProvider.Id, false, AiTestContext.Actor);

        Assert.False(Assert.Single(await _ai.Routing.ListConnectorsAsync()).Enabled);
        AiChoicesView choices = await _ai.Routing.GetAsync(Site, _user);
        Assert.Empty(choices.Options);
        Assert.Equal(AiChoicesBlockers.NoConnection, choices.Blocked);
        await Assert.ThrowsAsync<PagePlanningForbiddenException>(() => ResolveAsync(on, null));
        AiConnectionPolicyException refused = await Assert.ThrowsAsync<AiConnectionPolicyException>(() =>
            _ai.Connections.ResolveForOutboundAsync(on.Id, AiOutboundPurpose.ContentTransmission, Site));
        Assert.Equal(AiConnectionService.PolicyReason.ConnectorDisabled, refused.Reason);

        await _ai.Routing.SetConnectorEnabledAsync(FakeAiProvider.Id, true, AiTestContext.Actor);

        Assert.Equal(on.Id, Assert.Single((await _ai.Routing.GetAsync(Site, _user)).Options).ConnectionId);
        Assert.Equal(AiConnectionStatus.Disabled, (await _ai.Connections.GetAsync(off.Id))!.Status);
        Assert.Equal(2, _ai.RoutingStore.Audits.Count);
        await Assert.ThrowsAsync<AiConnectionNotFoundException>(() => _ai.Routing.SetConnectorEnabledAsync("unknown", false, AiTestContext.Actor));
    }

    [Fact]
    public async Task Saving_RefusesUnknownWorkModelsAndOldRevisions()
    {
        AiConnectionView view = await ConnectionAsync("Company");
        AiConnectionView otherSite = await _ai.CreateApiKeyConnectionAsync("Other", AiTestContext.SiteB);
        var good = new AiModelChoice(view.Id, "model-a");

        await Assert.ThrowsAsync<AiConnectionValidationException>(() => SaveAsync("cook", 0, good));
        await Assert.ThrowsAsync<AiConnectionValidationException>(() => SaveAsync(AiTasks.Page, 0, good with { ModelId = "model-z" }));
        await Assert.ThrowsAsync<AiConnectionValidationException>(() => SaveAsync(AiTasks.Page, 0, new AiModelChoice(otherSite.Id, "model-a")));
        await Assert.ThrowsAsync<AiConnectionValidationException>(() => SaveAsync(AiTasks.Picture, 0, good));
        await SaveAsync(AiTasks.Page, 0, good);
        await Assert.ThrowsAsync<AiConnectionConcurrencyException>(() => SaveAsync(AiTasks.Page, 0, good));
    }

    [Fact]
    public async Task APersonalConnection_IsForItsOwner_AndNeverADefault()
    {
        AiConnectionView view = await ConnectionAsync("Mine");
        Persistence.Dtos.AiConnectionDto row = (await _ai.Store.GetConnectionAsync(view.Id))!;
        row.OwnerUserKey = Guid.NewGuid();
        row.Revision++;
        await _ai.Store.UpdateConnectionAsync(row, view.Revision, new() { Id = Guid.NewGuid() }, null);

        await Assert.ThrowsAsync<PagePlanningForbiddenException>(() => ResolveAsync(view, null));
        await Assert.ThrowsAsync<AiConnectionValidationException>(() => SaveAsync(AiTasks.Page, 0, new AiModelChoice(view.Id, "model-a")));
    }

    private async Task<AiConnectionView> ConnectionAsync(string name, params string[] models)
    {
        AiConnectionWriteRequest request = AiTestContext.ApiKeyRequest(name);
        request.AllowedModels = [.. models];
        AiConnectionView view = await _ai.Connections.CreateAsync(request, AiTestContext.Actor);
        await _ai.GrantConsentAsync(view.Id, Site);
        return view;
    }

    private Task<AiRoute> ResolveAsync(AiConnectionView view, string? model) =>
        _ai.Routing.ResolveAsync(AiTasks.Page, Site, view.Id, model, _user);

    private Task<AiChoicesView> SaveAsync(string task, int revision, params AiModelChoice[] choices) =>
        _ai.Routing.SaveAsync(
            new AiDefaultsWriteRequest { SiteRootKey = Site, Tasks = new() { [task] = [.. choices] }, ExpectedRevision = revision }, _user);
}
