using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Semantics;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>
/// M3.10.6: installation-wide / website / culture / composition suggestion decisions must be recognized
/// so bulk approval cannot silently override approved or None rows, and stale payloads cannot cross types.
/// </summary>
public sealed class ContentMappingScopeDecisionTests
{
    private static readonly Guid TypeKey = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid PropKey = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid SiteRoot = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001");
    private static readonly Guid OtherType = Guid.Parse("99999999-9999-9999-9999-999999990001");

    [Fact]
    public async Task Suggestions_InstallationWideInvariant_MarksExistingExplicitAsAlreadyDecided()
    {
        ContentTypeProfile type = TypeWithSeo();
        var store = new InMemorySemanticMappingStore();
        await InsertExplicitAsync(store, type, siteRootKey: Guid.Empty, culture: "");

        SemanticMappingService service = Service(store, type);
        IReadOnlyList<SemanticSuggestionView> views = await service.GetSuggestionsAsync(
            type.Key, siteRootKey: Guid.Empty, culture: null, includeAlreadyDecided: true);

        SemanticSuggestionView seo = Assert.Single(views, v => v.Role == SemanticRole.SeoTitle);
        Assert.True(seo.AlreadyDecided);

        IReadOnlyList<SemanticSuggestionView> undecidedOnly = await service.GetSuggestionsAsync(
            type.Key, siteRootKey: Guid.Empty, culture: null, includeAlreadyDecided: false);
        Assert.DoesNotContain(undecidedOnly, v => v.Role == SemanticRole.SeoTitle);
    }

    [Fact]
    public async Task Suggestions_InstallationWideInvariant_MarksExplicitNoneAsAlreadyDecided()
    {
        ContentTypeProfile type = TypeWithSeo();
        var store = new InMemorySemanticMappingStore();
        await store.InsertMappingAsync(new SemanticMappingDto
        {
            Id = Guid.NewGuid(),
            SiteRootKey = Guid.Empty,
            ScopeKind = SemanticScopeKind.DocumentType,
            ContentTypeKey = type.Key,
            ContentTypeAlias = type.Alias,
            Culture = "",
            Role = SemanticRole.SeoTitle,
            Disposition = SemanticMappingDisposition.None,
            PropertyTypeKey = null,
            PropertyAlias = null,
            Source = SemanticMappingSource.Explicit,
            BindingFingerprint = BindingFingerprint.ForNone(type, SemanticRole.SeoTitle),
            Status = SemanticMappingStatus.Valid,
            Revision = 1,
            CreatedUtc = DateTime.UtcNow,
            CreatedBy = Guid.NewGuid(),
            UpdatedUtc = DateTime.UtcNow,
            UpdatedBy = Guid.NewGuid(),
        });

        SemanticMappingService service = Service(store, type);
        SemanticSuggestionView seo = Assert.Single(
            await service.GetSuggestionsAsync(type.Key, Guid.Empty, null, includeAlreadyDecided: true),
            v => v.Role == SemanticRole.SeoTitle);
        Assert.True(seo.AlreadyDecided);
    }

    [Fact]
    public async Task Suggestions_WebsiteScopedDecision_RecognizedForThatSite()
    {
        ContentTypeProfile type = TypeWithSeo();
        var store = new InMemorySemanticMappingStore();
        await InsertExplicitAsync(store, type, siteRootKey: SiteRoot, culture: "");

        SemanticMappingService service = Service(store, type);
        SemanticSuggestionView atSite = Assert.Single(
            await service.GetSuggestionsAsync(type.Key, SiteRoot, null, includeAlreadyDecided: true),
            v => v.Role == SemanticRole.SeoTitle);
        Assert.True(atSite.AlreadyDecided);

        // Installation-wide view without the website row still sees the role as undecided.
        SemanticSuggestionView global = Assert.Single(
            await service.GetSuggestionsAsync(type.Key, Guid.Empty, null, includeAlreadyDecided: true),
            v => v.Role == SemanticRole.SeoTitle);
        Assert.False(global.AlreadyDecided);
    }

    [Fact]
    public async Task Suggestions_CultureScopedDecision_RecognizedForThatCulture()
    {
        ContentTypeProfile type = TypeWithSeo();
        var store = new InMemorySemanticMappingStore();
        await InsertExplicitAsync(store, type, siteRootKey: Guid.Empty, culture: "da-DK");

        SemanticMappingService service = Service(store, type);
        SemanticSuggestionView da = Assert.Single(
            await service.GetSuggestionsAsync(type.Key, Guid.Empty, "da-DK", includeAlreadyDecided: true),
            v => v.Role == SemanticRole.SeoTitle);
        Assert.True(da.AlreadyDecided);

        SemanticSuggestionView invariant = Assert.Single(
            await service.GetSuggestionsAsync(type.Key, Guid.Empty, null, includeAlreadyDecided: true),
            v => v.Role == SemanticRole.SeoTitle);
        Assert.False(invariant.AlreadyDecided);
    }

    [Fact]
    public async Task Suggestions_CompositionInherited_RemainsReviewable_NotAlreadyDecided()
    {
        Guid compositionKey = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        ContentTypeProfile type = TypeWithSeo();
        type = new ContentTypeProfile
        {
            Key = type.Key,
            Alias = type.Alias,
            Name = type.Name,
            IsElement = false,
            Properties = type.Properties,
            Compositions = [new CompositionRef { Key = compositionKey, Alias = "seoComposition" }],
        };

        var store = new InMemorySemanticMappingStore();
        await store.InsertMappingAsync(new SemanticMappingDto
        {
            Id = Guid.NewGuid(),
            SiteRootKey = Guid.Empty,
            ScopeKind = SemanticScopeKind.DocumentType,
            ContentTypeKey = compositionKey,
            ContentTypeAlias = "seoComposition",
            Culture = "",
            Role = SemanticRole.SeoTitle,
            Disposition = SemanticMappingDisposition.Property,
            PropertyTypeKey = type.Properties[0].Key,
            PropertyAlias = "seoTitle",
            Source = SemanticMappingSource.Explicit,
            BindingFingerprint = BindingFingerprint.ForProperty(type, type.Properties[0], SemanticRole.SeoTitle),
            Status = SemanticMappingStatus.Valid,
            Revision = 1,
            CreatedUtc = DateTime.UtcNow,
            CreatedBy = Guid.NewGuid(),
            UpdatedUtc = DateTime.UtcNow,
            UpdatedBy = Guid.NewGuid(),
        });

        SemanticMappingService service = Service(store, type);
        SemanticSuggestionView seo = Assert.Single(
            await service.GetSuggestionsAsync(type.Key, Guid.Empty, null, includeAlreadyDecided: true),
            v => v.Role == SemanticRole.SeoTitle);
        Assert.False(seo.AlreadyDecided);
    }

    [Fact]
    public async Task BulkPromote_ExpectedContentTypeKeyMismatch_Throws()
    {
        ContentTypeProfile type = TypeWithSeo();
        var store = new InMemorySemanticMappingStore();
        SemanticMappingService service = Service(store, type);

        SemanticMappingValidationException ex = await Assert.ThrowsAsync<SemanticMappingValidationException>(() =>
            service.PromoteSuggestionsBulkAsync(
                new SemanticBulkPromoteRequest
                {
                    ExpectedContentTypeKey = OtherType,
                    Items =
                    [
                        new SemanticMappingWriteRequest
                        {
                            SiteRootKey = Guid.Empty,
                            ScopeKind = SemanticScopeKind.DocumentType,
                            ContentTypeKey = type.Key,
                            ContentTypeAlias = type.Alias,
                            Role = SemanticRole.SeoTitle,
                            Disposition = SemanticMappingDisposition.Property,
                            PropertyTypeKey = type.Properties[0].Key,
                            PropertyAlias = "seoTitle",
                        },
                    ],
                },
                Guid.NewGuid()));

        Assert.Contains("document type", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await store.ListMappingsAsync());
    }

    [Fact]
    public async Task BulkPromote_AmbiguousSuggestion_FailsWithoutWrite()
    {
        ContentTypeProfile type = new()
        {
            Key = TypeKey,
            Alias = "contentPage",
            Name = "Content Page",
            IsElement = false,
            Properties =
            [
                new PropertyCapability
                {
                    Key = PropKey,
                    Alias = "seoTitle",
                    Name = "SEO Title",
                    DataTypeKey = Guid.NewGuid(),
                    PropertyEditorAlias = "Umbraco.TextBox",
                    Kind = PropertyEditorKind.ShortText,
                    Supported = true,
                },
                new PropertyCapability
                {
                    Key = Guid.Parse("33333333-3333-3333-3333-333333333333"),
                    Alias = "metaTitle",
                    Name = "Meta Title",
                    DataTypeKey = Guid.NewGuid(),
                    PropertyEditorAlias = "Umbraco.TextBox",
                    Kind = PropertyEditorKind.ShortText,
                    Supported = true,
                },
            ],
            Compositions = [],
        };

        var store = new InMemorySemanticMappingStore();
        SemanticMappingService service = Service(store, type);

        SemanticBulkPromoteResult result = await service.PromoteSuggestionsBulkAsync(
            new SemanticBulkPromoteRequest
            {
                ExpectedContentTypeKey = type.Key,
                Items =
                [
                    new SemanticMappingWriteRequest
                    {
                        SiteRootKey = Guid.Empty,
                        ScopeKind = SemanticScopeKind.DocumentType,
                        ContentTypeKey = type.Key,
                        ContentTypeAlias = type.Alias,
                        Role = SemanticRole.SeoTitle,
                        Disposition = SemanticMappingDisposition.Property,
                        PropertyTypeKey = type.Properties[0].Key,
                        PropertyAlias = "seoTitle",
                    },
                ],
            },
            Guid.NewGuid());

        Assert.Empty(result.Created);
        Assert.Empty(result.Skipped);
        Assert.Single(result.Failures);
        Assert.Contains("Ambiguous", result.Failures[0].Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await store.ListMappingsAsync());
    }

    private static SemanticMappingService Service(InMemorySemanticMappingStore store, ContentTypeProfile type) =>
        new(store, new FixedSchema(type), new SemanticPropertyResolver(store));

    private static ContentTypeProfile TypeWithSeo() =>
        new()
        {
            Key = TypeKey,
            Alias = "contentPage",
            Name = "Content Page",
            IsElement = false,
            Properties =
            [
                new PropertyCapability
                {
                    Key = PropKey,
                    Alias = "seoTitle",
                    Name = "SEO Title",
                    DataTypeKey = Guid.NewGuid(),
                    PropertyEditorAlias = "Umbraco.TextBox",
                    Kind = PropertyEditorKind.ShortText,
                    Supported = true,
                },
            ],
            Compositions = [],
        };

    private static async Task InsertExplicitAsync(
        InMemorySemanticMappingStore store,
        ContentTypeProfile type,
        Guid siteRootKey,
        string culture)
    {
        await store.InsertMappingAsync(new SemanticMappingDto
        {
            Id = Guid.NewGuid(),
            SiteRootKey = siteRootKey,
            ScopeKind = SemanticScopeKind.DocumentType,
            ContentTypeKey = type.Key,
            ContentTypeAlias = type.Alias,
            Culture = culture,
            Role = SemanticRole.SeoTitle,
            Disposition = SemanticMappingDisposition.Property,
            PropertyTypeKey = type.Properties[0].Key,
            PropertyAlias = "seoTitle",
            Source = SemanticMappingSource.Explicit,
            BindingFingerprint = BindingFingerprint.ForProperty(type, type.Properties[0], SemanticRole.SeoTitle),
            Status = SemanticMappingStatus.Valid,
            Revision = 1,
            CreatedUtc = DateTime.UtcNow,
            CreatedBy = Guid.NewGuid(),
            UpdatedUtc = DateTime.UtcNow,
            UpdatedBy = Guid.NewGuid(),
        });
    }

    private sealed class FixedSchema(ContentTypeProfile type) : ISchemaDiscoveryService
    {
        public Task<SchemaSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new SchemaSnapshot
            {
                Fingerprint = "fp",
                GeneratedUtc = DateTimeOffset.UtcNow,
                DocumentTypes = [type],
                ElementTypes = [],
                Coverage = new CapabilityCoverage
                {
                    PropertyCount = type.Properties.Count,
                    SupportedCount = type.Properties.Count,
                    UnsupportedCount = 0,
                    UnknownCount = 0,
                },
            });
    }
}
