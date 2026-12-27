using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Execution;

public sealed class PromotionStepTests
{
    private static readonly SnapshotItem Type = Item(SnapshotItemKind.DocumentType);
    private static readonly SnapshotItem Template = Item(SnapshotItemKind.Template);

    [Fact]
    public void FindIn_TemplateSharingItsAliasWithTheDocumentType_IsTheTemplate() =>
        Assert.Same(Template, Step(SnapshotItemKind.Template, Template.StableKey).FindIn([Type, Template]));

    [Fact]
    public void FindIn_OtherKeyOnTheOtherSite_GoesByAliasWithinTheKind() =>
        Assert.Same(Template, Step(SnapshotItemKind.Template, "template:other").FindIn([Type, Template]));

    [Fact]
    public void FindIn_OnlyAnotherKindHasTheAlias_IsNothing() =>
        Assert.Null(Step(SnapshotItemKind.Template, "template:other").FindIn([Type]));

    private static SnapshotItem Item(SnapshotItemKind kind) =>
        SnapshotItemFactory.Create(kind, Guid.NewGuid(), "Article", new { alias = "article" }, logicalAlias: "article");

    private static PromotionStep Step(SnapshotItemKind kind, string stableKey) => new(
        Guid.NewGuid(),
        1,
        PlanOperation.Create,
        kind,
        stableKey,
        "Article",
        stableKey,
        targetIdentity: null,
        "template:article",
        default,
        [],
        ImpactRiskLevel.Low,
        0,
        destructive: false,
        impactFindingId: null,
        [],
        [],
        [],
        "fingerprint");
}
