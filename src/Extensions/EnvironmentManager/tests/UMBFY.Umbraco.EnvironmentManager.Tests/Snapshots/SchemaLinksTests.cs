using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Snapshots;

public sealed class SchemaLinksTests
{
    private static readonly Guid Page = Guid.Parse("10000000-0000-4000-8000-000000000001");
    private static readonly Guid Child = Guid.Parse("10000000-0000-4000-8000-000000000002");
    private static readonly Guid Layout = Guid.Parse("10000000-0000-4000-8000-000000000003");

    [Fact]
    public void FingerprintWithout_IsThatOfTheTypeAfterUmbracoDroppedTheMentions()
    {
        SnapshotItem before = Type(Page, "page", [Page, Child], [Layout], "layout");
        SnapshotItem after = Type(Page, "page", [Page], [], null);

        Assert.Equal(after.Fingerprint, SchemaLinks.FingerprintWithout(before, [Type(Child, "child"), Template()]));
    }

    [Fact]
    public void FingerprintWithout_WhatItDoesNotMention_StaysTheSame()
    {
        SnapshotItem item = Type(Page, "page", [Page], [Layout], "layout");

        Assert.Equal(item.Fingerprint, SchemaLinks.FingerprintWithout(item, [Type(Child, "child")]));
    }

    [Fact]
    public void AllowsBelow_GoesByAlias()
    {
        string data = Type(Page, "page", [Child]).CanonicalData;

        Assert.True(SchemaLinks.AllowsBelow(data, [Child.ToString()]));
        Assert.False(SchemaLinks.AllowsBelow(data, ["page"]));
        Assert.False(SchemaLinks.AllowsBelow(null, ["page"]));
    }

    [Fact]
    public void OwnersOf_ReadsTheOwner() =>
        Assert.Contains($"documenttype:{Page:D}", SchemaLinks.OwnersOf($"composition:{Page:D}:{Child:D}"));

    private static SnapshotItem Template() =>
        SnapshotItemFactory.Create(SnapshotItemKind.Template, Layout, "Layout", new { key = Layout }, "layout");

    private static SnapshotItem Type(Guid key, string alias, Guid[]? allowed = null, Guid[]? templates = null, string? byDefault = null) =>
        SnapshotItemFactory.Create(
            SnapshotItemKind.DocumentType,
            key,
            alias,
            new
            {
                key,
                alias,
                description = "Æ & <b>",
                allowedContentTypes = (allowed ?? []).Select(k => new { key = k, alias = k.ToString() }).ToArray(),
                allowedTemplates = (templates ?? []).Select(k => new { key = k, alias = "layout" }).ToArray(),
                defaultTemplateAlias = byDefault,
            },
            alias);
}
