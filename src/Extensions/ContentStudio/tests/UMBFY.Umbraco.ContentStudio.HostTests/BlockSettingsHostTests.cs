using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Semantics;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.HostTests;

/// <summary>Changing how AI uses a block, against a real Umbraco database.</summary>
[Collection(ContentStudioHostCollection.Name)]
public sealed class BlockSettingsHostTests(ContentStudioHost host)
{
    private IBlockSettingsService Service => host.Get<IBlockSettingsService>();
    private IBlockSettingsStore Store => host.Get<IBlockSettingsStore>();

    [Fact]
    public async Task AChange_CountsAtOnce_AndGoingBackToAutomaticLeavesNothingBehind()
    {
        IContentType type = await CreateBlockAsync();
        ComponentIntelligenceEntry block = await ReadAsync(type);
        Assert.Equal((BlockSettingSources.Automatic, true, 0), (block.PurposeSetBy, block.AiMayUse, block.SettingsRevision));
        Guid alfa = Field(block, "alfa").Key;
        Guid beta = Field(block, "beta").Key;

        ComponentIntelligenceEntry saved = await SaveAsync(type, 0, ComponentPurposeIds.Testimonials, aiMayUse: false,
            new BlockFieldSetting(alfa, "never", null), new BlockFieldSetting(beta, "ai", " In the customer's own words "), new BlockFieldSetting(Guid.NewGuid(), "you", null));
        Assert.Equal((BlockSettingSources.You, ComponentPurposeIds.Testimonials, false, 1), (saved.PurposeSetBy, saved.Purpose.PurposeId, saved.AiMayUse, saved.SettingsRevision));
        Assert.Equal(("never", "never"), (Field(saved, "alfa").Use, Field(saved, "alfa").FilledBy));

        // What equals the automatic behaviour is not stored, and neither is a field that is gone.
        Assert.Equal((null, "In the customer's own words"), (Field(saved, "beta").Use, Field(saved, "beta").Note));
        Assert.Equal(2, JsonDocument.Parse((await Store.ListAsync()).Single(r => r.ContentTypeKey == type.Key).FieldsJson).RootElement.GetArrayLength());

        await Assert.ThrowsAsync<ComponentIntelligenceConcurrencyException>(() => SaveAsync(type, 0, null, true));
        await Assert.ThrowsAsync<ComponentIntelligenceValidationException>(() => SaveAsync(type, 1, "nonsense", true));
        await Assert.ThrowsAsync<ComponentIntelligenceValidationException>(() => SaveAsync(type, 1, null, true, new BlockFieldSetting(alfa, "choice", null)));
        await Assert.ThrowsAsync<ComponentIntelligenceValidationException>(() => SaveAsync(type, 1, null, true, new BlockFieldSetting(alfa, null, new string('x', 501))));
        Assert.Null(await Service.SaveAsync(Guid.NewGuid(), new BlockSettingsWriteRequest(), host.Admin.Key));

        ComponentIntelligenceEntry back = await SaveAsync(type, 1, null, true);
        Assert.Equal((BlockSettingSources.Automatic, true, 0, "ai"), (back.PurposeSetBy, back.AiMayUse, back.SettingsRevision, Field(back, "alfa").FilledBy));
        Assert.DoesNotContain(await Store.ListAsync(), r => r.ContentTypeKey == type.Key);
    }

    [Fact]
    public async Task AiChoosesThePurpose_OfABlockWithUnclearNames_ButNeverOverAPerson()
    {
        IContentType type = await CreateBlockAsync();
        IContentType decided = await CreateBlockAsync();
        IAiMappingService ai = host.Get<IAiMappingService>();
        Assert.Equal((1, null), ((await ai.GetStatusAsync(type.Key, host.Admin)).OpenTypes, (await ai.GetStatusAsync(type.Key, host.Admin)).Reason));

        host.Ai.PlanJson = JsonSerializer.Serialize(new { b1 = ComponentPurposeIds.Faq });
        try
        {
            AiMappingRun run = await RunAsync(type);
            Assert.Equal((GenerationJobStates.Completed, false), (run.State, run.Incomplete));
            Assert.Equal(
                ("componentPurpose", ComponentPurposeIds.Faq),
                (Assert.Single(Assert.Single(run.Types).Chosen).Role, run.Types[0].Chosen[0].PropertyAlias));
            ComponentIntelligenceEntry block = await ReadAsync(type);
            Assert.Equal((BlockSettingSources.Ai, ComponentPurposeIds.Faq), (block.PurposeSetBy, block.Purpose.PurposeId));
            Assert.Equal(0, (await ai.GetStatusAsync(type.Key, host.Admin)).OpenTypes);

            // Changing something else keeps it a choice of AI; choosing another purpose makes it one of a person.
            Assert.Equal(BlockSettingSources.Ai, (await SaveAsync(type, 1, ComponentPurposeIds.Faq, false)).PurposeSetBy);
            Assert.Equal(BlockSettingSources.You, (await SaveAsync(type, 2, ComponentPurposeIds.Cta, true)).PurposeSetBy);

            host.Ai.WhileThinking = () => SaveAsync(decided, 0, ComponentPurposeIds.Hero, true);
            Assert.Empty((await RunAsync(decided)).Types.SelectMany(t => t.Chosen));
            Assert.Equal((BlockSettingSources.You, ComponentPurposeIds.Hero), ((await ReadAsync(decided)).PurposeSetBy, (await ReadAsync(decided)).Purpose.PurposeId));
        }
        finally
        {
            host.Ai.PlanJson = "{}";
            host.Ai.WhileThinking = null;
        }

        async Task<AiMappingRun> RunAsync(IContentType block)
        {
            Guid job = (await ai.StartAsync(new AiMappingRequest { ContentTypeKey = block.Key, RequestId = Guid.NewGuid() }, host.Admin)).JobId;
            for (int i = 0; ; i++)
            {
                AiMappingRun run = (await ai.GetAsync(job, host.Admin))!;
                if (i == 100 || GenerationJobStates.IsTerminal(run.State))
                    return run;
                await Task.Delay(250);
            }
        }
    }

    private async Task<ComponentIntelligenceEntry> ReadAsync(IContentType type) =>
        (await host.Get<IComponentIntelligenceService>().GetEntryAsync(type.Key))!;

    private static ComponentPropertyIntelligence Field(ComponentIntelligenceEntry block, string alias) => block.Properties.Single(p => p.Alias == alias);

    private async Task<ComponentIntelligenceEntry> SaveAsync(
        IContentType type, int revision, string? purpose, bool aiMayUse, params BlockFieldSetting[] fields) =>
        (await Service.SaveAsync(
            type.Key,
            new BlockSettingsWriteRequest { PurposeId = purpose, AiMayUse = aiMayUse, Fields = fields, ExpectedRevision = revision },
            host.Admin.Key))!;

    /// <summary>A block whose names say nothing, allowed in a list on a page.</summary>
    private async Task<IContentType> CreateBlockAsync()
    {
        IDataType text = await host.DataTypeAsync(Constants.DataTypes.Guids.TextstringGuid);
        string id = Guid.NewGuid().ToString("N")[..8];
        IContentType type = await host.TypeAsync($"vague{id}", element: true, varies: false, ("alfa", text, false), ("beta", text, false));
        IDataType list = await host.CreateDataTypeAsync(
            $"List {id}", Constants.PropertyEditors.Aliases.BlockList, "Umb.PropertyEditorUi.BlockList",
            new { blocks = new[] { new { contentElementTypeKey = type.Key } } });
        await host.TypeAsync($"pageOf{id}", element: false, varies: false, ("rows", list, false));
        return type;
    }
}
