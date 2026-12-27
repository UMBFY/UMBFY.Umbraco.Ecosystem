using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies.Extractors;
using UMBFY.Umbraco.EnvironmentManager.Domain.Deploy;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Persistence;
using UMBFY.Umbraco.EnvironmentManager.Services;
using UMBFY.Umbraco.EnvironmentManager.Snapshots;
using Umbraco.Cms.Core.Models;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Deploy;

public sealed class ContentDeploymentTests
{
    private static readonly Guid Page = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Other = new("22222222-2222-2222-2222-222222222222");

    [Fact]
    public void Payload_SurvivesTheTrip()
    {
        SnapshotItem item = Item(new ContentPayload
        {
            Key = Page,
            TypeAlias = "article",
            Cultures = [new ContentPayloadCulture("en-us", "Hello", true)],
            Values =
            [
                new ContentPayloadValue("title", "en-us", null, "Hi"),
                new ContentPayloadValue("title", "en-us", "vip", "Hi you"),
                new ContentPayloadValue("intro", null, "vip", "x"),
                new ContentPayloadValue("order", null, null, "3"),
            ],
            Files = [new ContentPayloadFile("a/b.jpg", "00ff", 12)],
        });

        ContentPayload read = ContentPayload.Parse(item.CanonicalData);

        Assert.Equal(
            [("intro", null, "vip", "x"), ("order", null, null, "3"), ("title", "en-us", null, "Hi"), ("title", "en-us", "vip", "Hi you")],
            read.Values.OrderBy(v => v.Alias).ThenBy(v => v.Segment).Select(v => (v.Alias, v.Culture, v.Segment, v.Value)));
        Assert.Equal(new ContentPayloadFile("a/b.jpg", "00ff", 12), Assert.Single(read.Files));
        Assert.True(Assert.Single(read.Cultures).Published);
    }

    [Fact]
    public void Difference_NamesTheProperty()
    {
        SnapshotItem before = Item(new ContentPayload { Key = Page, Values = [new ContentPayloadValue("title", null, null, "Old")] });
        SnapshotItem after = Item(new ContentPayload
        {
            Key = Page,
            Values = [new ContentPayloadValue("intro", null, null, "x"), new ContentPayloadValue("title", null, null, "New")],
        });

        IEnumerable<string> paths = CanonicalFieldDiffer.Diff(after.CanonicalData, before.CanonicalData).Select(d => d.Path);

        Assert.Equal(["values.intro", "values.title"], paths.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(ValueStorageType.Integer, 42)]
    [InlineData(ValueStorageType.Ntext, "1.5")]
    public void Value_ComesBackAsItWasStored(ValueStorageType storage, object value) =>
        Assert.Equal(value, ContentValue.FromText(ContentValue.ToText(value), storage));

    [Fact]
    public void DecimalAndDate_DoNotDependOnTheDatabase()
    {
        // SQL Server returns 1.500000 where SQLite returns 1.5.
        Assert.Equal(ContentValue.ToText(1.5m), ContentValue.ToText(1.500000m));
        var date = new DateTime(2026, 12, 27, 10, 20, 30, DateTimeKind.Unspecified);
        Assert.Equal(date, ContentValue.FromText(ContentValue.ToText(date.AddMilliseconds(3)), ValueStorageType.Date));
    }

    [Theory]
    [InlineData("abc123/photo.jpg", true)]
    [InlineData("a b/photo (1).jpg", true)]
    [InlineData("../web.config", false)]
    [InlineData("a/../../web.config", false)]
    [InlineData("/etc/passwd", false)]
    [InlineData("C:/x.jpg", false)]
    [InlineData("a\\..\\x.jpg", false)]
    [InlineData("a//x.jpg", false)]
    [InlineData("", false)]
    public void File_StaysInTheMediaFolder(string path, bool allowed) => Assert.Equal(allowed, ContentFileStore.IsSafePath(path));

    [Fact]
    public void References_AreFoundInPickersRichTextAndNestedBlocks()
    {
        string value = $$"""
            {"src":"umb://media/{{Page:N}}","a":[{"mediaKey":"{{Other:D}}"}],
             "nested":"{\"contentTypeKey\":\"{{Page:D}}\",\"mediaKey\":\"{{Other:D}}\"}","contentTypeKey":"{{Other:D}}"}
            """;

        Assert.Equal([Page, Other], ContentReferences.Media(value).Distinct());
        Assert.Equal([Page, Other], ContentReferences.ElementTypes(value).Distinct().Order());
    }

    [Fact]
    public void Document_NeedsItsParentTypeTemplateAndLanguage_ButNotThePagesItLinksTo()
    {
        SnapshotItem item = Item(new ContentPayload
        {
            Key = Page,
            TypeKey = Guid.NewGuid(),
            TypeAlias = "article",
            ParentKey = Other,
            TemplateKey = Guid.NewGuid(),
            TemplateAlias = "article",
            Cultures = [new ContentPayloadCulture("da", "Hej", true)],
            Values = [new ContentPayloadValue("link", null, null, $"umb://document/{Guid.NewGuid():N}")],
        });

        Assert.Equal(
            [SnapshotItemKind.Template, SnapshotItemKind.DocumentType, SnapshotItemKind.Language, SnapshotItemKind.Content],
            new ContentDependencyExtractor().Extract(item)
                .Select(r => r.ExpectedTargetKind!.Value)
                .OrderBy(k => Array.IndexOf(
                    [SnapshotItemKind.Template, SnapshotItemKind.DocumentType, SnapshotItemKind.Language, SnapshotItemKind.Content], k)));
    }

    [Fact]
    public void Warns_WhenTheTargetWasEditedAfterTheLastDeployment()
    {
        SnapshotItem source = Item(new ContentPayload { Key = Page, Name = "new" }, updated: "2026-01-02T00:00:00Z");
        SnapshotItem target = Item(new ContentPayload { Key = Page, Name = "edited" }, updated: "2026-01-01T00:00:00Z");
        var difference = new EnvironmentDifference(SnapshotItemKind.Content, source.StableKey, DifferenceState.Modified, source, target);

        string? Warning(string? left) => ScopedDifferences
            .Warn([difference], left is null ? new Dictionary<string, string>() : new() { [target.StableKey] = left }, "Live")
            .GetValueOrDefault(source.StableKey);

        Assert.Contains("since it was last deployed", Warning("something else"), StringComparison.Ordinal);
        Assert.Null(Warning(target.Fingerprint));
        Assert.Null(Warning(null));
    }

    [Fact]
    public async Task ContentSnapshots_DoNotStandInForTheSchemaSnapshot()
    {
        var store = new InMemorySnapshotStore();
        Guid site = Guid.NewGuid();
        EnvironmentSnapshot schema = await store.SaveAsync(Snapshot(site, null));
        EnvironmentSnapshot content = await store.SaveAsync(Snapshot(site, new ContentScope { Documents = [Other, Page] }));

        Assert.Equal(schema.SnapshotId, (await store.GetLatestSuccessfulAsync(site))?.SnapshotId);

        // Same scope, whatever the order.
        var same = new ContentScope { Documents = [Page, Other] };
        Assert.Equal(content.SnapshotId, (await store.GetLatestSuccessfulAsync(site, same, default))?.SnapshotId);
        Assert.Null(await store.GetLatestSuccessfulAsync(site, same with { Descendants = true }, default));
    }

    /// <summary>Rolling back a remote site used to change the site it was started from.</summary>
    [Theory]
    [InlineData(PlanOperation.Create)]
    [InlineData(PlanOperation.Update)]
    [InlineData(PlanOperation.Delete)]
    public async Task Step_ForAnotherSite_NeverTouchesThisOne(PlanOperation operation)
    {
        var local = new RecordingAdapter();
        var remote = new RecordingRemote();
        var applier = new TargetStepApplier(local, remote, null!, EnvironmentManagerOptionsFor(new() { LocalIdentity = "here" }));
        var step = new TargetStepApplier.Step(Guid.NewGuid(), "fp", operation, SnapshotItemKind.Content, "content:x", null, "old", "{}");

        await applier.ApplyAsync(Site("https://live.example.com", "live"), "live", step);

        Assert.Equal(0, local.Calls);
        Assert.Equal(operation, Assert.Single(remote.Steps).Operation);

        await applier.ApplyAsync(Site(null, null), null, step);

        Assert.Equal(1, local.Calls);
        Assert.Single(remote.Steps);
    }

    [Fact]
    public async Task Step_WithoutATarget_IsRefused()
    {
        var local = new RecordingAdapter();
        var applier = new TargetStepApplier(local, new RecordingRemote(), null!, EnvironmentManagerOptionsFor(new()));

        StepResult result = await applier.ApplyAsync(
            null, null, new TargetStepApplier.Step(Guid.NewGuid(), "fp", PlanOperation.Delete, SnapshotItemKind.Content, "content:x", null, "old", null));

        Assert.False(result.Success);
        Assert.Equal(0, local.Calls);
    }

    private static ManagedEnvironment Site(string? endpoint, string? identity)
    {
        var registry = new InMemoryEnvironmentRegistry();
        return registry.RegisterAsync(
                new EnvironmentRegistrationRequest(
                    "Site",
                    endpoint is null ? EnvironmentType.Local : EnvironmentType.Production,
                    endpoint is null ? null : new Uri(endpoint),
                    true,
                    null,
                    AuthenticationType.None,
                    identity),
                EnvironmentConnectionState.Empty,
                "test")
            .GetAwaiter()
            .GetResult();
    }

    private static EnvironmentSnapshot Snapshot(Guid site, ContentScope? scope) =>
        new(Guid.NewGuid(), site, DateTimeOffset.UtcNow, SnapshotSchemaVersion.CurrentLabel, [], scope: scope);

    private static SnapshotItem Item(ContentPayload payload, string? updated = null) => SnapshotItemFactory.Create(
        SnapshotItemKind.Content,
        payload.Key,
        "Page",
        payload.ToCanonical(),
        attributes: updated is null ? null : new Dictionary<string, string> { [ContentAttributes.Updated] = updated });

    private sealed class RecordingRemote : IRemoteMutationStepClient
    {
        public List<RemoteMutationStepRequest> Steps { get; } = [];

        public Task<StepResult> ExecuteAsync(RemoteConnectionRequest connection, RemoteMutationStepRequest step, CancellationToken cancellationToken = default)
        {
            Steps.Add(step);
            return Task.FromResult(new StepResult(true, step.Operation, step.Kind, step.Identity, null, null, null, "done"));
        }
    }

    private sealed class RecordingAdapter : ISchemaMutationAdapter
    {
        public int Calls { get; private set; }

        public bool Supports(SnapshotItemKind kind, PlanOperation operation) => true;

        public Task<MutationInspectResult> InspectAsync(SnapshotItemKind kind, string identity, string? logicalAlias, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<StepResult> CreateAsync(SnapshotItemKind kind, string identity, string? logicalAlias, string canonicalData, CancellationToken cancellationToken = default) =>
            Done(PlanOperation.Create, kind, identity);

        public Task<StepResult> UpdateAsync(SnapshotItemKind kind, string identity, string? logicalAlias, string expectedFingerprint, string canonicalData, CancellationToken cancellationToken = default) =>
            Done(PlanOperation.Update, kind, identity);

        public Task<StepResult> DeleteAsync(SnapshotItemKind kind, string identity, string? logicalAlias, string expectedFingerprint, CancellationToken cancellationToken = default) =>
            Done(PlanOperation.Delete, kind, identity);

        private Task<StepResult> Done(PlanOperation operation, SnapshotItemKind kind, string identity)
        {
            Calls++;
            return Task.FromResult(new StepResult(true, operation, kind, identity, null, null, null, "done"));
        }
    }
}
