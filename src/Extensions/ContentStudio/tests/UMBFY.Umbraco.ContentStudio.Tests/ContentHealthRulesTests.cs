using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Health.Rules;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class ContentHealthRulesTests
{
    private static ContentHealthFinding Evaluate(IContentHealthRule rule, ContentAssessmentContext context) =>
        rule.Evaluate(context);

    private static IReadOnlyDictionary<string, object?> Values(params (string Alias, object? Value)[] values) =>
        values.ToDictionary(v => v.Alias, v => v.Value, StringComparer.Ordinal);

    [Fact]
    public void FieldNames_AreTheNamesAnEditorSees()
    {
        PropertyCapability title = HealthTestData.Property("metaTitle");
        PropertyCapability summary = HealthTestData.Property("summary");
        ContentTypeProfile type = HealthTestData.DocumentType("page", title, summary, HealthTestData.Property("body"));
        var finding = new ContentHealthFinding
        {
            RuleId = "x", RuleVersion = "1", Category = "x", Severity = "x", Status = "x", Title = "x", Explanation = "x", Remediation = "x",
            PropertyAlias = "metaTitle",
            EvidenceSummary = "metaTitle, summary",
        };

        Assert.Equal([title.Name, summary.Name], ContentHealthAssessmentService.FieldNames(finding, type));
    }

    // ---- Mandatory properties -------------------------------------------------------------------------------

    [Fact]
    public void Mandatory_EmptySupportedProperty_Fails_AsCritical()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("heading", mandatory: true));

        ContentHealthFinding finding = Evaluate(new MandatoryPropertyFilledRule(), HealthTestData.Context(type));

        Assert.Equal(ContentHealthEvaluationStatus.Fail, finding.Status);
        Assert.Equal(ContentHealthSeverity.Critical, finding.Severity);
        Assert.Equal(ContentHealthCategory.ContentQuality, finding.Category);
        Assert.Contains("heading", finding.EvidenceSummary);
        Assert.False(string.IsNullOrWhiteSpace(finding.Remediation));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("null")]
    public void Mandatory_BlankPayloads_AreTreatedAsEmpty(string value)
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("heading", mandatory: true));

        ContentHealthFinding finding = Evaluate(new MandatoryPropertyFilledRule(), HealthTestData.Context(type, Values(("heading", value))));

        Assert.Equal(ContentHealthEvaluationStatus.Fail, finding.Status);
    }

    [Fact]
    public void Mandatory_FilledProperty_Passes()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("heading", mandatory: true));

        ContentHealthFinding finding = Evaluate(new MandatoryPropertyFilledRule(), HealthTestData.Context(type, Values(("heading", "Hello"))));

        Assert.Equal(ContentHealthEvaluationStatus.Pass, finding.Status);
    }

    [Fact]
    public void Mandatory_UnsupportedEditor_IsNotGuessedAbout()
    {
        ContentTypeProfile type = HealthTestData.DocumentType(
            "page",
            HealthTestData.Property("widget", PropertyEditorKind.Unsupported, supported: false, mandatory: true));

        ContentHealthFinding finding = Evaluate(new MandatoryPropertyFilledRule(), HealthTestData.Context(type));

        Assert.Equal(ContentHealthEvaluationStatus.Pass, finding.Status);
    }

    [Fact]
    public void Mandatory_UnreadableProperty_IsPermissionRestricted_NotFailed()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("heading", mandatory: true));

        ContentHealthFinding finding = Evaluate(
            new MandatoryPropertyFilledRule(),
            HealthTestData.Context(type, unreadable: new HashSet<string> { "heading" }));

        Assert.Equal(ContentHealthEvaluationStatus.PermissionRestricted, finding.Status);
        Assert.Equal("heading", finding.PropertyAlias);
    }

    // ---- SEO title ------------------------------------------------------------------------------------------

    [Fact]
    public void SeoTitle_WithoutAnyMapping_IsUnknown_NotAFailure()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("colour"));

        ContentHealthFinding finding = Evaluate(new SeoTitlePresentRule(), HealthTestData.Context(type));

        Assert.Equal(ContentHealthEvaluationStatus.Unknown, finding.Status);
        Assert.Equal(ContentHealthCategory.SeoReadiness, finding.Category);
    }

    [Fact]
    public void SeoTitle_SuggestedMapping_EmptyFails_FilledPasses()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("seoTitle"));

        ContentHealthFinding empty = Evaluate(new SeoTitlePresentRule(), HealthTestData.Context(type));
        ContentHealthFinding filled = Evaluate(new SeoTitlePresentRule(), HealthTestData.Context(type, Values(("seoTitle", "Hello world"))));

        Assert.Equal(ContentHealthEvaluationStatus.Fail, empty.Status);
        Assert.Equal("seoTitle", empty.PropertyAlias);
        Assert.Equal(SemanticMappingConfidence.Automatic, empty.EvidenceSummary);
        Assert.Contains("configured metadata", empty.Explanation, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(ContentHealthEvaluationStatus.Pass, filled.Status);
    }

    [Fact]
    public void SeoTitle_ExplicitMapping_IsUsedAndReported()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("browserLabel"));

        ContentHealthFinding finding = Evaluate(
            new SeoTitlePresentRule(),
            HealthTestData.Context(type, semantics: HealthTestData.Explicit("page", SemanticRole.SeoTitle, "browserLabel")));

        Assert.Equal(ContentHealthEvaluationStatus.Fail, finding.Status);
        Assert.Equal("browserLabel", finding.PropertyAlias);
        Assert.Equal(SemanticMappingConfidence.Explicit, finding.EvidenceSummary);
    }

    [Fact]
    public void SeoTitle_UnreadableProperty_IsPermissionRestricted()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("seoTitle"));

        ContentHealthFinding finding = Evaluate(
            new SeoTitlePresentRule(),
            HealthTestData.Context(type, unreadable: new HashSet<string> { "seoTitle" }));

        Assert.Equal(ContentHealthEvaluationStatus.PermissionRestricted, finding.Status);
    }

    [Theory]
    [InlineData("Hi", ContentHealthEvaluationStatus.Fail)]
    [InlineData("A perfectly reasonable page title", ContentHealthEvaluationStatus.Pass)]
    public void SeoTitleLength_IsAnAdvisoryRange(string title, string expected)
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("seoTitle"));

        ContentHealthFinding finding = Evaluate(new SeoTitleLengthRule(), HealthTestData.Context(type, Values(("seoTitle", title))));

        Assert.Equal(expected, finding.Status);
        Assert.Equal(ContentHealthSeverity.Advisory, finding.Severity);
    }

    [Fact]
    public void SeoTitleLength_TooLong_FailsAsAdvisory()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("seoTitle"));

        ContentHealthFinding finding = Evaluate(
            new SeoTitleLengthRule(),
            HealthTestData.Context(type, Values(("seoTitle", new string('x', 120)))));

        Assert.Equal(ContentHealthEvaluationStatus.Fail, finding.Status);
        Assert.Equal("chars=120", finding.EvidenceSummary);
    }

    [Fact]
    public void SeoTitleLength_Empty_IsNotApplicable_BecausePresenceRuleCoversIt()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("seoTitle"));

        ContentHealthFinding finding = Evaluate(new SeoTitleLengthRule(), HealthTestData.Context(type));

        Assert.Equal(ContentHealthEvaluationStatus.NotApplicable, finding.Status);
    }

    // ---- Thin content / utility pages -----------------------------------------------------------------------

    [Fact]
    public void ThinContent_UtilityPage_IsNotApplicable_EvenWhenShort()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("contactPage", HealthTestData.Property("bodyText", PropertyEditorKind.RichText));

        ContentHealthFinding finding = Evaluate(
            new ThinContentAdvisoryRule(),
            HealthTestData.Context(
                type,
                Values(("bodyText", "<p>Call us.</p>")),
                HealthTestData.Explicit("contactPage", SemanticRole.MainContent, "bodyText")));

        Assert.Equal(ContentHealthEvaluationStatus.NotApplicable, finding.Status);
    }

    [Fact]
    public void ThinContent_UtilityNameAlone_IsEnoughToSkip()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("bodyText", PropertyEditorKind.RichText));

        ContentHealthFinding finding = Evaluate(
            new ThinContentAdvisoryRule(),
            HealthTestData.Context(
                type,
                Values(("bodyText", "Thanks!")),
                HealthTestData.Explicit("page", SemanticRole.MainContent, "bodyText"),
                contentName: "Thank-you"));

        Assert.Equal(ContentHealthEvaluationStatus.NotApplicable, finding.Status);
    }

    [Fact]
    public void ThinContent_WithoutExplicitMapping_IsNotApplicable()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("article", HealthTestData.Property("bodyText", PropertyEditorKind.RichText));

        ContentHealthFinding finding = Evaluate(
            new ThinContentAdvisoryRule(),
            HealthTestData.Context(type, Values(("bodyText", "short"))));

        Assert.Equal(ContentHealthEvaluationStatus.NotApplicable, finding.Status);
    }

    [Fact]
    public void ThinContent_ExplicitMapping_ShortFails_LongPasses()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("article", HealthTestData.Property("bodyText", PropertyEditorKind.RichText));
        var semantics = HealthTestData.Explicit("article", SemanticRole.MainContent, "bodyText");
        string longText = "<p>" + string.Join(' ', Enumerable.Repeat("word", 60)) + "</p>";

        ContentHealthFinding thin = Evaluate(new ThinContentAdvisoryRule(), HealthTestData.Context(type, Values(("bodyText", "<p>Only a few words</p>")), semantics));
        ContentHealthFinding enough = Evaluate(new ThinContentAdvisoryRule(), HealthTestData.Context(type, Values(("bodyText", longText)), semantics));

        Assert.Equal(ContentHealthEvaluationStatus.Fail, thin.Status);
        Assert.Equal(ContentHealthSeverity.Advisory, thin.Severity);
        Assert.Equal("words=4", thin.EvidenceSummary);
        Assert.Equal(ContentHealthEvaluationStatus.Pass, enough.Status);
    }

    [Fact]
    public void MainContent_UtilityPage_IsNotApplicable_ButEmptyArticleFails()
    {
        ContentTypeProfile contact = HealthTestData.DocumentType("contactPage", HealthTestData.Property("bodyText", PropertyEditorKind.RichText));
        ContentTypeProfile article = HealthTestData.DocumentType("article", HealthTestData.Property("bodyText", PropertyEditorKind.RichText));

        ContentHealthFinding utility = Evaluate(new ExpectedMainContentRule(), HealthTestData.Context(contact));
        ContentHealthFinding empty = Evaluate(new ExpectedMainContentRule(), HealthTestData.Context(article));
        ContentHealthFinding filled = Evaluate(new ExpectedMainContentRule(), HealthTestData.Context(article, Values(("bodyText", "<p>Hello</p>"))));

        Assert.Equal(ContentHealthEvaluationStatus.NotApplicable, utility.Status);
        Assert.Equal(ContentHealthEvaluationStatus.Fail, empty.Status);
        Assert.Equal(ContentHealthEvaluationStatus.Pass, filled.Status);
    }

    [Fact]
    public void MainContent_Unmapped_IsUnknown()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("article", HealthTestData.Property("colour"));

        ContentHealthFinding finding = Evaluate(new ExpectedMainContentRule(), HealthTestData.Context(type));

        Assert.Equal(ContentHealthEvaluationStatus.Unknown, finding.Status);
    }

    // ---- Duplicate SEO titles -------------------------------------------------------------------------------

    [Fact]
    public void DuplicateTitle_AppearingTwice_Fails()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("seoTitle"));
        var counts = new Dictionary<string, int> { ["welcome home"] = 2 };

        ContentHealthFinding finding = Evaluate(
            new DuplicateSeoTitleRule(),
            HealthTestData.Context(type, Values(("seoTitle", "Welcome Home")), titleCounts: counts));

        Assert.Equal(ContentHealthEvaluationStatus.Fail, finding.Status);
        Assert.Equal("count=2", finding.EvidenceSummary);
    }

    [Fact]
    public void DuplicateTitle_UniqueTitle_Passes()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("seoTitle"));
        var counts = new Dictionary<string, int> { ["welcome home"] = 1, ["other"] = 3 };

        ContentHealthFinding finding = Evaluate(
            new DuplicateSeoTitleRule(),
            HealthTestData.Context(type, Values(("seoTitle", "Welcome Home")), titleCounts: counts));

        Assert.Equal(ContentHealthEvaluationStatus.Pass, finding.Status);
    }

    [Fact]
    public void DuplicateTitle_WithoutSiblingIndex_IsUnknown_NotPass()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("seoTitle"));

        ContentHealthFinding finding = Evaluate(
            new DuplicateSeoTitleRule(),
            HealthTestData.Context(type, Values(("seoTitle", "Welcome Home"))));

        Assert.Equal(ContentHealthEvaluationStatus.Unknown, finding.Status);
    }

    [Fact]
    public void DuplicateTitle_EmptyTitle_IsNotApplicable_AndUnmappedIsUnknown()
    {
        ContentTypeProfile mapped = HealthTestData.DocumentType("page", HealthTestData.Property("seoTitle"));
        ContentTypeProfile unmapped = HealthTestData.DocumentType("page", HealthTestData.Property("colour"));
        var counts = new Dictionary<string, int> { ["x"] = 1 };

        ContentHealthFinding empty = Evaluate(new DuplicateSeoTitleRule(), HealthTestData.Context(mapped, titleCounts: counts));
        ContentHealthFinding none = Evaluate(new DuplicateSeoTitleRule(), HealthTestData.Context(unmapped, titleCounts: counts));

        Assert.Equal(ContentHealthEvaluationStatus.NotApplicable, empty.Status);
        Assert.Equal(ContentHealthEvaluationStatus.Unknown, none.Status);
    }

    // ---- Block Grid / List JSON -----------------------------------------------------------------------------

    [Theory]
    [InlineData("{ this is not json")]
    [InlineData("<html></html>")]
    public void BlockJson_Malformed_IsUnknown_AndNeverThrows(string json)
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("blocks", PropertyEditorKind.BlockGrid));

        ContentHealthFinding finding = Evaluate(new BlockGridRequiredContentRule(), HealthTestData.Context(type, Values(("blocks", json))));

        Assert.Equal(ContentHealthEvaluationStatus.Unknown, finding.Status);
        Assert.Equal("Block payload not parseable", finding.Title);
        Assert.Equal("blocks", finding.PropertyAlias);
    }

    [Fact]
    public void BlockJson_WithoutContentData_IsUnknown_RatherThanGuessed()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("blocks", PropertyEditorKind.BlockList));

        ContentHealthFinding finding = Evaluate(
            new BlockGridRequiredContentRule(),
            HealthTestData.Context(type, Values(("blocks", "{\"layout\":{}}"))));

        Assert.Equal(ContentHealthEvaluationStatus.Unknown, finding.Status);
        Assert.Equal("Block payload format unsupported", finding.Title);
    }

    [Fact]
    public void BlockJson_ValidBlocks_Pass()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("blocks", PropertyEditorKind.BlockGrid));
        string json = "{\"contentData\":[{\"contentTypeKey\":\"" + Guid.NewGuid() + "\",\"key\":\"" + Guid.NewGuid() + "\"}]}";

        ContentHealthFinding finding = Evaluate(new BlockGridRequiredContentRule(), HealthTestData.Context(type, Values(("blocks", json))));

        Assert.Equal(ContentHealthEvaluationStatus.Pass, finding.Status);
    }

    [Fact]
    public void BlockJson_BlockWithoutContentTypeIdentity_Fails()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("blocks", PropertyEditorKind.BlockGrid));
        string json = "{\"contentData\":[{\"key\":\"" + Guid.NewGuid() + "\"}]}";

        ContentHealthFinding finding = Evaluate(new BlockGridRequiredContentRule(), HealthTestData.Context(type, Values(("blocks", json))));

        Assert.Equal(ContentHealthEvaluationStatus.Fail, finding.Status);
        Assert.Contains("blocks", finding.EvidenceSummary);
    }

    [Fact]
    public void BlockJson_MandatoryEmptyEditor_Fails()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("blocks", PropertyEditorKind.BlockGrid, mandatory: true));

        ContentHealthFinding finding = Evaluate(new BlockGridRequiredContentRule(), HealthTestData.Context(type));

        Assert.Equal(ContentHealthEvaluationStatus.Fail, finding.Status);
    }

    [Fact]
    public void BlockJson_ExceedingNodeLimit_IsUnknown()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("blocks", PropertyEditorKind.BlockGrid));
        string node = "{\"contentTypeKey\":\"" + Guid.NewGuid() + "\"}";
        string json = "{\"contentData\":[" + node + "," + node + "," + node + "]}";

        ContentHealthFinding finding = Evaluate(
            new BlockGridRequiredContentRule(),
            HealthTestData.Context(type, Values(("blocks", json)), maxBlockNodes: 2));

        Assert.Equal(ContentHealthEvaluationStatus.Unknown, finding.Status);
        Assert.Equal("limit=2", finding.EvidenceSummary);
    }

    [Fact]
    public void BlockJson_NoBlockEditors_IsNotApplicable()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("heading"));

        ContentHealthFinding finding = Evaluate(new BlockGridRequiredContentRule(), HealthTestData.Context(type));

        Assert.Equal(ContentHealthEvaluationStatus.NotApplicable, finding.Status);
    }

    // ---- Link labels ----------------------------------------------------------------------------------------

    [Fact]
    public void LinkLabels_EmptyName_Fails()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("links", PropertyEditorKind.MultiUrlPicker));

        ContentHealthFinding finding = Evaluate(
            new LinkLabelRule(),
            HealthTestData.Context(type, Values(("links", "[{\"name\":\"\",\"url\":\"/about\"}]"))));

        Assert.Equal(ContentHealthEvaluationStatus.Fail, finding.Status);
        Assert.Contains("empty link name", finding.EvidenceSummary);
        Assert.Equal(ContentHealthCategory.AccessibilityMedia, finding.Category);
    }

    [Fact]
    public void LinkLabels_MissingDestination_Fails()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("links", PropertyEditorKind.MultiUrlPicker));

        ContentHealthFinding finding = Evaluate(
            new LinkLabelRule(),
            HealthTestData.Context(type, Values(("links", "[{\"name\":\"Read more\",\"url\":\"\",\"udi\":\"\"}]"))));

        Assert.Equal(ContentHealthEvaluationStatus.Fail, finding.Status);
        Assert.Contains("empty link destination", finding.EvidenceSummary);
    }

    [Fact]
    public void LinkLabels_NamedLinkWithDestination_Passes()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("links", PropertyEditorKind.MultiUrlPicker));

        ContentHealthFinding finding = Evaluate(
            new LinkLabelRule(),
            HealthTestData.Context(type, Values(("links", "[{\"name\":\"About us\",\"url\":\"/about\"}]"))));

        Assert.Equal(ContentHealthEvaluationStatus.Pass, finding.Status);
    }

    [Fact]
    public void LinkLabels_InternalLinkWithUdiOnly_Passes()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("links", PropertyEditorKind.MultiUrlPicker));

        ContentHealthFinding finding = Evaluate(
            new LinkLabelRule(),
            HealthTestData.Context(type, Values(("links", "[{\"name\":\"Home\",\"udi\":\"umb://document/abc\"}]"))));

        Assert.Equal(ContentHealthEvaluationStatus.Pass, finding.Status);
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("{\"a\":1}")]
    public void LinkLabels_UnparseableOrUnexpectedPayload_IsUnknown(string json)
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("links", PropertyEditorKind.MultiUrlPicker));

        ContentHealthFinding finding = Evaluate(new LinkLabelRule(), HealthTestData.Context(type, Values(("links", json))));

        Assert.Equal(ContentHealthEvaluationStatus.Unknown, finding.Status);
    }

    [Fact]
    public void LinkLabels_NoPickers_IsNotApplicable_AndEmptyPickerPasses()
    {
        ContentTypeProfile none = HealthTestData.DocumentType("page", HealthTestData.Property("heading"));
        ContentTypeProfile picker = HealthTestData.DocumentType("page", HealthTestData.Property("links", PropertyEditorKind.MultiUrlPicker));

        Assert.Equal(ContentHealthEvaluationStatus.NotApplicable, Evaluate(new LinkLabelRule(), HealthTestData.Context(none)).Status);
        Assert.Equal(ContentHealthEvaluationStatus.Pass, Evaluate(new LinkLabelRule(), HealthTestData.Context(picker)).Status);
    }

    [Fact]
    public void LinkLabels_UnreadableProperty_IsPermissionRestricted()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("links", PropertyEditorKind.MultiUrlPicker));

        ContentHealthFinding finding = Evaluate(
            new LinkLabelRule(),
            HealthTestData.Context(type, unreadable: new HashSet<string> { "links" }));

        Assert.Equal(ContentHealthEvaluationStatus.PermissionRestricted, finding.Status);
    }

    // ---- Canonical URL --------------------------------------------------------------------------------------

    [Theory]
    [InlineData("", ContentHealthEvaluationStatus.Pass)]
    [InlineData("https://example.test/page", ContentHealthEvaluationStatus.Pass)]
    [InlineData("/relative/path", ContentHealthEvaluationStatus.Fail)]
    [InlineData("ftp://example.test/file", ContentHealthEvaluationStatus.Fail)]
    public void CanonicalUrl_MustBeAbsoluteHttpWhenSet(string value, string expected)
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("canonicalUrl"));

        ContentHealthFinding finding = Evaluate(new CanonicalUrlRule(), HealthTestData.Context(type, Values(("canonicalUrl", value))));

        Assert.Equal(expected, finding.Status);
    }

    [Fact]
    public void CanonicalUrl_Unmapped_IsNotApplicable()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("heading"));

        ContentHealthFinding finding = Evaluate(new CanonicalUrlRule(), HealthTestData.Context(type));

        Assert.Equal(ContentHealthEvaluationStatus.NotApplicable, finding.Status);
    }

    // ---- Catalog --------------------------------------------------------------------------------------------

    [Fact]
    public void Catalog_RulesHaveUniqueIds_VersionsAndKnownCategories()
    {
        var catalog = new ContentHealthRuleCatalog();
        string[] categories =
        [
            ContentHealthCategory.ContentQuality,
            ContentHealthCategory.SeoReadiness,
            ContentHealthCategory.AccessibilityMedia,
            ContentHealthCategory.StructureTrust,
        ];

        Assert.Equal(catalog.All.Count, catalog.All.Select(r => r.RuleId).Distinct(StringComparer.Ordinal).Count());
        Assert.All(catalog.All, rule =>
        {
            Assert.False(string.IsNullOrWhiteSpace(rule.RuleVersion));
            Assert.Contains(rule.Category, categories);
        });
    }

    [Fact]
    public void Catalog_EveryRuleReturnsAFindingForAnEmptyDocumentType_WithoutThrowing()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page");

        foreach (IContentHealthRule rule in new ContentHealthRuleCatalog().All)
        {
            ContentHealthFinding finding = rule.Evaluate(HealthTestData.Context(type));

            Assert.Equal(rule.RuleId, finding.RuleId);
            Assert.False(string.IsNullOrWhiteSpace(finding.Remediation), rule.RuleId);
        }
    }
}
