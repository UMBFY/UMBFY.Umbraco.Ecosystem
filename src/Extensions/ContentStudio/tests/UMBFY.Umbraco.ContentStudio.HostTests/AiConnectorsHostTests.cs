using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Ai.Routing;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Translation;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.HostTests;

/// <summary>Several models and connections, what continues when a limit is reached, and switching a connector off.</summary>
[Collection(ContentStudioHostCollection.Name)]
public sealed class AiConnectorsHostTests(ContentStudioHost host) : IAsyncLifetime
{
    private const string First = "first-model";
    private const string Second = "second-model";

    private AiConnectionView _main = null!;
    private AiConnectionView _spare = null!;

    private IAiRoutingService Routing => host.Get<IAiRoutingService>();
    private ITranslationService Translations => host.Get<ITranslationService>();

    public async Task InitializeAsync()
    {
        host.Ai.UsedUp.Clear();
        _main = await ConnectAsync("Main", First, Second);
        _spare = await ConnectAsync("Spare", "spare-model");
        await ConsentAsync(_main);
    }

    public async Task DisposeAsync()
    {
        host.PauseWorker(false);
        host.Ai.UsedUp.Clear();
        await Routing.SetConnectorEnabledAsync(ScriptedAiProvider.Id, enabled: true, host.Admin.Key);
        await ChooseAsync();
        foreach (AiConnectionView connection in new[] { _main, _spare })
        {
            AiConnectionView now = (await host.Get<IAiConnectionService>().GetAsync(connection.Id))!;
            await host.Get<IAiConnectionService>().DeleteAsync(now.Id, now.Revision, host.Admin.Key);
        }
    }

    [Fact]
    public async Task Choices_AreKeptPerWebsite_AndAStaleSaveIsRefused()
    {
        await ChooseAsync(new AiModelChoice(_main.Id, Second), new AiModelChoice(_main.Id, First));

        AiChoicesView saved = await Routing.GetAsync(host.Home.Key, host.Admin);
        Assert.Equal([new(_main.Id, Second), new(_main.Id, First)], saved.Tasks[AiTasks.Translate]);
        Assert.Equal(new AiModelChoice(_main.Id, Second), saved.Defaults[AiTasks.Translate]);
        Assert.Contains(saved.Options, o => o.ConnectionId == _main.Id && o.ModelId == First);
        Assert.DoesNotContain(saved.Options, o => o.ConnectionId == _spare.Id);
        Assert.Empty((await Routing.GetAsync(Guid.NewGuid(), host.Admin)).Tasks[AiTasks.Translate]);

        await Assert.ThrowsAsync<AiConnectionConcurrencyException>(() => Routing.SaveAsync(
            new AiDefaultsWriteRequest { SiteRootKey = host.Home.Key, ExpectedRevision = saved.Revision - 1 }, host.Admin));
    }

    [Fact]
    public async Task CreditRunsOut_TheNextChosenModelFinishesTheJob_AndTheJobSaysSo()
    {
        await ChooseAsync(new AiModelChoice(_main.Id, First), new AiModelChoice(_main.Id, Second));
        host.Ai.UsedUp[First] = true;

        GenerationJobView job = await TranslateAsync(First);

        Assert.True(job.State == GenerationJobStates.Completed, $"{job.State} {job.FailureKind}: {job.FailureMessage}");
        Assert.Equal(Second, job.ModelId);
        Assert.Equal([$"{_main.DisplayName} · {First}"], job.SwitchedFrom);
        Assert.NotNull(await Translations.GetAsync(job.ProposalId, host.Admin));
    }

    [Fact]
    public async Task CreditRunsOut_WithoutANextModel_StopsWithAMessage()
    {
        host.Ai.UsedUp[First] = true;

        GenerationJobView job = await TranslateAsync(First);

        Assert.Equal((GenerationJobStates.Failed, GenerationJobFailureKinds.ServiceLimit), (job.State, job.FailureKind));
        Assert.False(string.IsNullOrWhiteSpace(job.FailureMessage));
        Assert.Empty(job.SwitchedFrom);
    }

    [Fact]
    public async Task AConnectionWithoutConsent_NeverContinuesAJob()
    {
        await ChooseAsync(new AiModelChoice(_main.Id, First), new AiModelChoice(_spare.Id, "spare-model"));
        host.Ai.UsedUp[First] = true;
        int before = host.Ai.Requests.Count;

        GenerationJobView job = await TranslateAsync(First);

        Assert.Equal((GenerationJobStates.Failed, GenerationJobFailureKinds.ServiceLimit), (job.State, job.FailureKind));
        Assert.All(host.Ai.Requests.Skip(before), r => Assert.Equal(First, r.ModelId));
    }

    [Fact]
    public async Task AModelThatIsNotAllowed_IsRefused()
    {
        IContent page = CreatePage();
        await Assert.ThrowsAsync<PagePlanningValidationException>(() => Translations.PreviewAsync(Request(page, "other-model"), host.Admin));
    }

    [Fact]
    public async Task ConnectorOff_StopsNewAndWaitingJobs_AndOnBringsTheConnectionsBack()
    {
        IContent page = CreatePage();
        host.PauseWorker(true);
        TranslationStartRequest request = await ConfirmedAsync(page, First);
        GenerationJobView waiting = await Translations.StartAsync(request, host.Admin);
        int sent = host.Ai.Requests.Count;

        await Routing.SetConnectorEnabledAsync(ScriptedAiProvider.Id, enabled: false, host.Admin.Key);
        Assert.False(Assert.Single(await Routing.ListConnectorsAsync(), c => c.ProviderId == ScriptedAiProvider.Id).Enabled);
        Assert.Empty((await Routing.GetAsync(host.Home.Key, host.Admin)).Options);
        await Assert.ThrowsAsync<PagePlanningForbiddenException>(() => Translations.PreviewAsync(Request(page, First), host.Admin));
        host.PauseWorker(false);
        GenerationJobView stopped = await EndedAsync(waiting);
        Assert.Equal(GenerationJobStates.Failed, stopped.State);
        Assert.False(string.IsNullOrWhiteSpace(stopped.FailureMessage));
        Assert.Equal(sent, host.Ai.Requests.Count);

        await Routing.SetConnectorEnabledAsync(ScriptedAiProvider.Id, enabled: true, host.Admin.Key);
        Assert.Contains((await Routing.GetAsync(host.Home.Key, host.Admin)).Options, o => o.ConnectionId == _main.Id);
        Assert.Equal(GenerationJobStates.Completed, (await TranslateAsync(First)).State);
    }

    private Task<AiConnectionView> ConnectAsync(string name, string model, params string[] more) =>
        host.Get<IAiConnectionService>().CreateAsync(
            new AiConnectionWriteRequest
            {
                ProviderId = ScriptedAiProvider.Id,
                DisplayName = $"{name} {Guid.NewGuid():N}",
                EndpointBaseUrl = "https://api.provider.example/v1",
                ModelId = model,
                AllowedModels = [.. more],
                AuthenticationMode = nameof(AiAuthenticationMode.ApiKeyHeader),
                Secret = "not-a-real-credential-0123456789",
            },
            host.Admin.Key);

    private Task ConsentAsync(AiConnectionView connection) => host.Get<IAiTransmissionConsentService>().GrantAsync(
        new AiConsentGrantRequest
        {
            ConnectionId = connection.Id,
            SiteRootKey = host.Home.Key,
            DataCategories = [.. AiConsentDataCategory.All],
            PolicyVersion = ContentStudioAiConstants.ConsentPolicyVersion,
            Acknowledged = true,
        },
        host.Admin.Key);

    private async Task ChooseAsync(params AiModelChoice[] order) => await Routing.SaveAsync(
        new AiDefaultsWriteRequest
        {
            SiteRootKey = host.Home.Key,
            Tasks = new() { [AiTasks.Translate] = [.. order] },
            ExpectedRevision = (await Routing.GetAsync(host.Home.Key, host.Admin)).Revision,
        },
        host.Admin);

    private IContent CreatePage()
    {
        IContentService contents = host.Get<IContentService>();
        IContent page = contents.Create("Connector page", host.Home.Id, host.VariantPageType.Alias);
        page.SetCultureName($"Connector page {Guid.NewGuid():N}", ContentStudioHost.English);
        page.SetValue("title", "Bike repair", ContentStudioHost.English);
        Assert.True(contents.Save(page).Success);
        return page;
    }

    private TranslationStartRequest Request(IContent page, string model) => new()
    {
        SiteRootKey = host.Home.Key,
        ContentKey = page.Key,
        SourceCulture = ContentStudioHost.English,
        TargetCulture = ContentStudioHost.Danish,
        ProviderConnectionId = _main.Id,
        ModelId = model,
        IdempotencyKey = Guid.NewGuid().ToString("N"),
    };

    private async Task<TranslationStartRequest> ConfirmedAsync(IContent page, string model)
    {
        TranslationStartRequest request = Request(page, model);
        request.ConfirmationBound = (await Translations.PreviewAsync(request, host.Admin)).ConfirmationBound;
        return request;
    }

    private async Task<GenerationJobView> TranslateAsync(string model) =>
        await EndedAsync(await Translations.StartAsync(await ConfirmedAsync(CreatePage(), model), host.Admin));

    private async Task<GenerationJobView> EndedAsync(GenerationJobView job)
    {
        for (int i = 0; i < 100 && job.State is (GenerationJobStates.Queued or GenerationJobStates.Running); i++)
        {
            await Task.Delay(250);
            job = (await host.Get<IGenerationJobService>().GetAuthorizedAsync(job.Id, host.Admin))!;
        }

        return job;
    }
}
