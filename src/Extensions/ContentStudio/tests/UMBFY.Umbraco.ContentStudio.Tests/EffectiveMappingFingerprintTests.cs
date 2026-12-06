using UMBFY.Umbraco.ContentStudio.Semantics;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class EffectiveMappingFingerprintTests
{
    private static readonly Guid ContentType = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Site = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public void ComputeRevision_Empty_ReturnsZero()
    {
        Assert.Equal(0, EffectiveMappingFingerprint.ComputeRevision(ContentType, Site, "en-US", []));
    }

    [Fact]
    public void ComputeRevision_IsStable_ForSameEffectiveSet()
    {
        SemanticMappingView[] maps =
        [
            Map(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), "seoTitle", revision: 3, alias: "metaTitle"),
            Map(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"), "pageHeading", revision: 1, alias: "heading"),
        ];

        int a = EffectiveMappingFingerprint.ComputeRevision(ContentType, Site, "en-US", maps);
        int b = EffectiveMappingFingerprint.ComputeRevision(ContentType, Site, "en-US", maps.Reverse().ToArray());
        Assert.True(a > 0);
        Assert.Equal(a, b);
    }

    [Fact]
    public void ComputeRevision_Changes_WhenLowerRevisionMappingChanges_WithoutMaxChange()
    {
        Guid highId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        Guid lowId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        SemanticMappingView[] before =
        [
            Map(highId, "seoTitle", revision: 5, alias: "metaTitle"),
            Map(lowId, "pageHeading", revision: 2, alias: "heading"),
        ];
        SemanticMappingView[] after =
        [
            Map(highId, "seoTitle", revision: 5, alias: "metaTitle"),
            // Independent edit to the lower-revision row: property alias changes, Max(revision) stays 5.
            Map(lowId, "pageHeading", revision: 2, alias: "pageTitle"),
        ];

        Assert.Equal(5, before.Max(m => m.Revision));
        Assert.Equal(5, after.Max(m => m.Revision));

        int beforeRev = EffectiveMappingFingerprint.ComputeRevision(ContentType, Site, "en-US", before);
        int afterRev = EffectiveMappingFingerprint.ComputeRevision(ContentType, Site, "en-US", after);
        Assert.NotEqual(beforeRev, afterRev);
    }

    [Fact]
    public void ComputeRevision_Changes_WhenEligibilityOrCultureChanges()
    {
        SemanticMappingView eligible = Map(
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            "seoTitle",
            revision: 1,
            alias: "metaTitle",
            writeEligible: true);
        SemanticMappingView ineligible = Map(
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            "seoTitle",
            revision: 1,
            alias: "metaTitle",
            writeEligible: false,
            status: "NeedsReview");

        int a = EffectiveMappingFingerprint.ComputeRevision(ContentType, Site, "en-US", [eligible]);
        int b = EffectiveMappingFingerprint.ComputeRevision(ContentType, Site, "en-US", [ineligible]);
        int c = EffectiveMappingFingerprint.ComputeRevision(ContentType, Site, "da-DK", [eligible]);
        Assert.NotEqual(a, b);
        Assert.NotEqual(a, c);
    }

    private static SemanticMappingView Map(
        Guid id,
        string role,
        int revision,
        string alias,
        bool writeEligible = true,
        string status = "Valid") =>
        new()
        {
            Id = id,
            SiteRootKey = Site,
            ScopeKind = "Website",
            ContentTypeKey = ContentType,
            ContentTypeAlias = "page",
            Culture = "en-US",
            Role = role,
            Disposition = "Property",
            PropertyTypeKey = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
            PropertyAlias = alias,
            Source = "Explicit",
            BindingFingerprint = $"bf-{alias}",
            Status = status,
            Revision = revision,
            Confidence = "Explicit",
            IsWriteEligible = writeEligible,
        };
}
