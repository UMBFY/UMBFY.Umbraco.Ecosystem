using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.ContentStudio.Semantics;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.HostTests;

/// <summary>Lets AI choose fields for a new page type, against a real Umbraco database.</summary>
[Collection(ContentStudioHostCollection.Name)]
public sealed class AiMappingHostTests(ContentStudioHost host)
{
    private IAiMappingService Service => host.Get<IAiMappingService>();
    private ISemanticMappingService Mappings => host.Get<ISemanticMappingService>();

    [Fact]
    public async Task AiFillsTheGaps_ButNeverWhatAPersonDecided_AlsoWhileItIsThinking()
    {
        IContentType type = await CreateTypeAsync();
        await DecideNoneAsync(type, SemanticRole.CtaText);
        AiMappingStatus status = await Service.GetStatusAsync(type.Key, host.Admin);
        Assert.False(status.AlreadyAsked);
        Assert.Equal((1, "Scripted", "api.provider.example", null), (status.OpenTypes, status.ConnectionName, status.ConnectionHost, status.Reason));

        AiMappingRun run = await RunAsync(
            type,
            new() { [SemanticRole.SupportingHeading] = "gamma", [SemanticRole.SeoTitle] = "alfa", [SemanticRole.SocialTitle] = "beta", [SemanticRole.PageHeading] = "f99" },
            whileThinking: () => DecideNoneAsync(type, SemanticRole.SocialTitle));

        Assert.Equal((GenerationJobStates.Completed, false), (run.State, run.Incomplete));
        AiMappingChoices choices = Assert.Single(run.Types);
        Assert.Equal(
            [(SemanticRole.SeoTitle, "alfa"), (SemanticRole.SupportingHeading, "gamma")],
            choices.Chosen.Select(c => (c.Role, c.PropertyAlias)).Order());

        // Only names were sent, and only for what was still open.
        string sent = string.Concat(host.Ai.Requests.Last().UntrustedSegments.Select(s => s.Text));
        Assert.Contains("\"alfa\"", sent, StringComparison.Ordinal);
        Assert.DoesNotContain(SemanticRole.CtaText, sent, StringComparison.Ordinal);

        SemanticMappingView title = await EffectiveAsync(type, SemanticRole.SeoTitle);
        Assert.Equal((SemanticMappingSource.Ai, "alfa", true), (title.Source, title.PropertyAlias, title.IsWriteEligible));
        foreach (string decided in new[] { SemanticRole.CtaText, SemanticRole.SocialTitle })
            Assert.Equal(SemanticMappingDisposition.None, (await EffectiveAsync(type, decided)).Disposition);

        // It is in use, so nobody is asked to review it.
        Guid proposalId = (await host.Get<IGenerationJobStore>().GetAsync(run.JobId))!.ProposalId;
        ProposalView stored = (await host.Get<IProposalService>().GetAuthorizedAsync(proposalId, host.Admin))!;
        Assert.Equal((ProposalStates.Applied, PagePlanJobTypes.FieldMapping), (stored.State, stored.ReviewKind));
        Assert.All(stored.Items, i => Assert.False(i.CanAccept));

        // A person's change makes it their choice.
        SemanticMappingView mine = await Mappings.UpdateAsync(
            title.Id,
            new SemanticMappingWriteRequest
            {
                ScopeKind = SemanticScopeKind.DocumentType, ContentTypeKey = type.Key, Role = SemanticRole.SeoTitle,
                Disposition = SemanticMappingDisposition.Property, PropertyAlias = "beta", ExpectedRevision = title.Revision,
            },
            host.Admin.Key);
        Assert.Equal((SemanticMappingSource.Explicit, "beta"), (mine.Source, mine.PropertyAlias));
    }

    [Fact]
    public async Task NoClearField_IsAResultToo_AndTheSameClickIsPaidOnce()
    {
        IContentType type = await CreateTypeAsync();
        host.PauseWorker(true);
        var request = new AiMappingRequest { ContentTypeKey = type.Key, RequestId = Guid.NewGuid() };
        AiMappingRun first = await Service.StartAsync(request, host.Admin);
        Assert.Equal(first.JobId, (await Service.StartAsync(request, host.Admin)).JobId);

        // Another tab finds the work that is going on.
        Assert.Equal(first.JobId, (await Service.StartAsync(new AiMappingRequest { ContentTypeKey = type.Key, RequestId = Guid.NewGuid() }, host.Admin)).JobId);
        Assert.Equal(first.JobId, (await Service.GetStatusAsync(type.Key, host.Admin)).RunningJobId);
        host.PauseWorker(false);

        AiMappingRun done = await EndedAsync(first.JobId);
        Assert.Equal(GenerationJobStates.Completed, done.State);
        Assert.Empty(done.Types);

        // The gaps are still open, but the same question is not offered as new.
        AiMappingStatus after = await Service.GetStatusAsync(type.Key, host.Admin);
        Assert.Equal((1, null, true), (after.OpenTypes, after.RunningJobId, after.AlreadyAsked));
    }

    [Fact]
    public async Task ARunThatStoppedHalfway_ContinuesWhereItWas()
    {
        for (int i = 0; i < 8; i++)
            await CreateTypeAsync();
        var all = new AiMappingRequest { RequestId = Guid.NewGuid() };
        int before = host.Ai.Requests.Count;
        try
        {
            // The first part is answered, and nothing after it.
            host.Ai.WhileThinking = () =>
            {
                host.Ai.PlanJson = host.Ai.Requests.Count == before + 1 ? """{"t1":{}}""" : "broken";
                return Task.CompletedTask;
            };
            AiMappingRun half = await EndedAsync((await Service.StartAsync(all, host.Admin)).JobId);
            Assert.Equal((GenerationJobStates.Completed, true), (half.State, half.Incomplete));
            Assert.False((await Service.GetStatusAsync(null, host.Admin)).AlreadyAsked);
            string first = Sent(before);

            host.Ai.WhileThinking = null;
            host.Ai.PlanJson = """{"t1":{}}""";
            before = host.Ai.Requests.Count;
            AiMappingRun rest = await EndedAsync((await Service.StartAsync(new AiMappingRequest { RequestId = Guid.NewGuid() }, host.Admin)).JobId);
            Assert.Equal((GenerationJobStates.Completed, false), (rest.State, rest.Incomplete));
            Assert.True((await Service.GetStatusAsync(null, host.Admin)).AlreadyAsked);
            Assert.DoesNotContain(Names(Sent(before)), Names(first).Contains);
        }
        finally
        {
            host.Ai.WhileThinking = null;
            host.Ai.PlanJson = "{}";
        }

        string Sent(int index) => host.Ai.Requests.ElementAt(index).UntrustedSegments[0].Text;
        static string[] Names(string types) => [.. JsonNode.Parse(types)!.AsArray().Select(t => (string)t!["name"]!)];
    }

    [Fact]
    public async Task WithoutConsentOrSettings_NothingIsSent()
    {
        IContentType type = await CreateTypeAsync();
        var stranger = host.Get<IUserService>().CreateUserWithIdentity($"stranger {Guid.NewGuid():N}", $"{Guid.NewGuid():N}@example.invalid");
        await Assert.ThrowsAsync<PagePlanningForbiddenException>(() => Service.StartAsync(Request(type), stranger));

        int sent = host.Ai.Requests.Count;
        host.PauseWorker(true);
        AiMappingRun waiting = await Service.StartAsync(Request(type), host.Admin);
        Assert.Null(await Service.GetAsync(waiting.JobId, stranger));
        await host.RevokeConsentAsync();
        try
        {
            Assert.NotNull((await Service.GetStatusAsync(type.Key, host.Admin)).Reason);
            host.PauseWorker(false);
            AiMappingRun refused = await EndedAsync(waiting.JobId);
            Assert.Equal(GenerationJobStates.Failed, refused.State);
            Assert.Contains("consent", refused.Message, StringComparison.OrdinalIgnoreCase);
            await Assert.ThrowsAsync<PagePlanningValidationException>(() => Service.StartAsync(Request(type), host.Admin));
        }
        finally
        {
            host.PauseWorker(false);
            await host.GrantConsentAsync();
        }

        Assert.Equal(sent, host.Ai.Requests.Count);
    }

    [Fact]
    public async Task ChangingADataType_DoesNotAskToCheckTheFieldsAgain()
    {
        IDataType text = await host.CreateDataTypeAsync("Short line", Constants.PropertyEditors.Aliases.TextBox, "Umb.PropertyEditorUi.TextBox", new { maxChars = 60 });
        IContentType type = await host.TypeAsync($"unclear{Guid.NewGuid():N}"[..14], element: false, varies: false, ("alfa", text, false));
        await Mappings.CreateAsync(
            new SemanticMappingWriteRequest
            {
                ScopeKind = SemanticScopeKind.DocumentType, ContentTypeKey = type.Key, Role = SemanticRole.SeoTitle,
                Disposition = SemanticMappingDisposition.Property, PropertyAlias = "alfa",
            },
            host.Admin.Key);
        text = await host.DataTypeAsync(text.Key);
        text.ConfigurationData = new Dictionary<string, object> { ["maxChars"] = 70 };
        Assert.True((await host.Get<IDataTypeService>().UpdateAsync(text, host.Admin.Key)).Success);

        SemanticMappingView mapping = await EffectiveAsync(type, SemanticRole.SeoTitle);
        Assert.Equal((SemanticMappingStatus.Valid, true), (mapping.Status, mapping.IsWriteEligible));
    }

    /// <summary>A page type whose field names say nothing.</summary>
    private async Task<IContentType> CreateTypeAsync()
    {
        IDataType text = await host.DataTypeAsync(Constants.DataTypes.Guids.TextstringGuid);
        return await host.TypeAsync(
            $"unclear{Guid.NewGuid():N}"[..14], element: false, varies: false, ("alfa", text, false), ("beta", text, false), ("gamma", text, false));
    }

    private Task DecideNoneAsync(IContentType type, string role) =>
        Mappings.CreateAsync(
            new SemanticMappingWriteRequest
            {
                ScopeKind = SemanticScopeKind.DocumentType, ContentTypeKey = type.Key, Role = role, Disposition = SemanticMappingDisposition.None,
            },
            host.Admin.Key);

    private async Task<SemanticMappingView> EffectiveAsync(IContentType type, string role) =>
        (await Mappings.GetEffectiveAsync(type.Key, host.Home.Key, null)).Mappings.Single(m => m.Role == role);

    private static AiMappingRequest Request(IContentType type) => new() { ContentTypeKey = type.Key, RequestId = Guid.NewGuid() };

    /// <summary>The answer holds per role the alias of a field, or an id that was never offered.</summary>
    private async Task<AiMappingRun> RunAsync(IContentType type, Dictionary<string, string> answer, Func<Task> whileThinking)
    {
        // The fields get their ids in the order of the page type.
        string[] fields = [.. host.Get<IContentTypeService>().Get(type.Key)!.PropertyTypes.Select(p => p.Alias).Order(StringComparer.Ordinal)];
        var chosen = new JsonObject(answer.Select(a => new KeyValuePair<string, JsonNode?>(
            a.Key, Array.IndexOf(fields, a.Value) is var i and >= 0 ? $"f{i + 1}" : a.Value)));
        host.Ai.PlanJson = JsonSerializer.Serialize(new { t1 = chosen });
        host.Ai.WhileThinking = whileThinking;
        try
        {
            return await EndedAsync((await Service.StartAsync(Request(type), host.Admin)).JobId);
        }
        finally
        {
            host.Ai.PlanJson = "{}";
            host.Ai.WhileThinking = null;
        }
    }

    private async Task<AiMappingRun> EndedAsync(Guid jobId)
    {
        for (int i = 0; ; i++)
        {
            AiMappingRun run = (await Service.GetAsync(jobId, host.Admin))!;
            if (i == 100 || GenerationJobStates.IsTerminal(run.State))
                return run;
            await Task.Delay(250);
        }
    }
}
