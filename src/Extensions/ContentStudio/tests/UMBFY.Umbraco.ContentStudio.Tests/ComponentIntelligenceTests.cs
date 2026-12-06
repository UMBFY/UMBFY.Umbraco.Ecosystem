using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class ComponentIntelligenceTests
{
    [Fact]
    public void PurposeSuggestor_Hero_FromShape_NotStarterKitAlias()
    {
        ContentTypeProfile type = Element(
            "acmeBannerStrip",
            "Banner strip",
            Prop("headline", PropertyEditorKind.ShortText),
            Prop("image", PropertyEditorKind.MediaPicker),
            Prop("button", PropertyEditorKind.MultiUrlPicker));

        ComponentPurposeSuggestion suggestion = ComponentPurposeSuggestor.Suggest(type);
        Assert.Equal(ComponentPurposeIds.Hero, suggestion.PurposeId);
        Assert.True(suggestion.Confidence >= 0.4);
    }

    [Fact]
    public void PurposeSuggestor_Faq_FromTokens()
    {
        ContentTypeProfile type = Element(
            "siteQuestions",
            "Site Questions",
            Prop("question", PropertyEditorKind.ShortText),
            Prop("answer", PropertyEditorKind.RichText));

        ComponentPurposeSuggestion suggestion = ComponentPurposeSuggestor.Suggest(type);
        Assert.Equal(ComponentPurposeIds.Faq, suggestion.PurposeId);
    }

    [Fact]
    public void PurposeSuggestor_LayoutContainer_WhenNestedBlocks()
    {
        ContentTypeProfile type = Element(
            "pageSections",
            "Page Sections",
            Prop("sections", PropertyEditorKind.BlockGrid));

        ComponentPurposeSuggestion suggestion = ComponentPurposeSuggestor.Suggest(type, hasNestedBlockEditor: true);
        Assert.Equal(ComponentPurposeIds.LayoutContainer, suggestion.PurposeId);
    }

    [Fact]
    public void PropertyClassifier_MapsGenerationClasses()
    {
        Assert.Equal(
            PropertyGenerationClass.AiGeneratable,
            PropertyGenerationClassifier.Classify(Prop("t", PropertyEditorKind.RichText)).GenerationClass);
        Assert.Equal(
            PropertyGenerationClass.ReferenceSelectionRequired,
            PropertyGenerationClassifier.Classify(Prop("m", PropertyEditorKind.MediaPicker)).GenerationClass);
        Assert.Equal(
            PropertyGenerationClass.DeterministicallyConfigurable,
            PropertyGenerationClassifier.Classify(Prop("b", PropertyEditorKind.Boolean)).GenerationClass);
        Assert.Equal(
            PropertyGenerationClass.Unsupported,
            PropertyGenerationClassifier.Classify(new PropertyCapability
            {
                Alias = "x",
                Name = "x",
                DataTypeKey = Guid.NewGuid(),
                PropertyEditorAlias = "Acme.Widget",
                Kind = PropertyEditorKind.Unknown,
                Supported = false,
                UnsupportedReason = "Custom",
            }).GenerationClass);
    }

    [Fact]
    public void Catalogue_BuildsFromCustomSchema_WithoutStarterKitAliases()
    {
        SchemaSnapshot snapshot = new()
        {
            Fingerprint = "fp-custom-1",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Cultures = ["en"],
            DocumentTypes =
            [
                new ContentTypeProfile
                {
                    Key = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
                    Alias = "acmeHome",
                    Name = "Home",
                    IsElement = false,
                    AllowedAsRoot = true,
                    Properties =
                    [
                        Prop("title", PropertyEditorKind.ShortText, mandatory: true),
                        Prop("body", PropertyEditorKind.RichText),
                        Prop("grid", PropertyEditorKind.BlockGrid),
                    ],
                },
            ],
            ElementTypes =
            [
                Element(
                    "acmeFaqItem",
                    "FAQ item",
                    Prop("question", PropertyEditorKind.ShortText, mandatory: true),
                    Prop("answer", PropertyEditorKind.RichText, mandatory: true)),
                Element(
                    "acmeUnsupported",
                    "Unsupported widget",
                    new PropertyCapability
                    {
                        Alias = "widget",
                        Name = "Widget",
                        DataTypeKey = Guid.NewGuid(),
                        PropertyEditorAlias = "Acme.Custom",
                        Kind = PropertyEditorKind.Unknown,
                        Supported = false,
                        Mandatory = true,
                        UnsupportedReason = "Custom editor",
                    }),
            ],
            BlockEditors =
            [
                new BlockEditorProfile
                {
                    DataTypeKey = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
                    DataTypeName = "Main Grid",
                    PropertyEditorAlias = "Umbraco.BlockGrid",
                    Kind = PropertyEditorKind.BlockGrid,
                    GridColumns = 12,
                    Blocks =
                    [
                        new BlockTypeCapability
                        {
                            ContentElementTypeKey = Guid.Empty, // filled below
                            ContentElementTypeAlias = "acmeFaqItem",
                            AllowAtRoot = true,
                            AllowInAreas = true,
                            Areas =
                            [
                                new BlockAreaCapability
                                {
                                    Key = Guid.NewGuid(),
                                    Alias = "main",
                                    Min = 0,
                                    Max = 4,
                                    ColumnSpan = 12,
                                    AllowedElementTypeAliases = ["acmeFaqItem"],
                                },
                            ],
                        },
                    ],
                },
            ],
            Coverage = new CapabilityCoverage
            {
                PropertyCount = 5,
                SupportedCount = 4,
                UnsupportedCount = 1,
                UnknownCount = 1,
            },
        };

        // Wire placement key to FAQ element.
        Guid faqKey = snapshot.ElementTypes[0].Key;
        snapshot = new SchemaSnapshot
        {
            Fingerprint = snapshot.Fingerprint,
            GeneratedUtc = snapshot.GeneratedUtc,
            Cultures = snapshot.Cultures,
            DocumentTypes = snapshot.DocumentTypes,
            ElementTypes = snapshot.ElementTypes,
            BlockEditors =
            [
                new BlockEditorProfile
                {
                    DataTypeKey = snapshot.BlockEditors[0].DataTypeKey,
                    DataTypeName = snapshot.BlockEditors[0].DataTypeName,
                    PropertyEditorAlias = snapshot.BlockEditors[0].PropertyEditorAlias,
                    Kind = snapshot.BlockEditors[0].Kind,
                    GridColumns = 12,
                    Blocks =
                    [
                        new BlockTypeCapability
                        {
                            ContentElementTypeKey = faqKey,
                            ContentElementTypeAlias = "acmeFaqItem",
                            AllowAtRoot = true,
                            AllowInAreas = true,
                            Areas = snapshot.BlockEditors[0].Blocks[0].Areas,
                        },
                    ],
                },
            ],
            Coverage = snapshot.Coverage,
        };

        ComponentIntelligenceCatalogue catalogue = ComponentIntelligenceService.Build(snapshot);
        Assert.Equal("fp-custom-1", catalogue.SchemaFingerprint);
        Assert.Equal(1, catalogue.Coverage.DocumentTypeCount);
        Assert.Equal(2, catalogue.Coverage.ElementTypeCount);
        Assert.Contains(catalogue.ElementTypes, e => e.Purpose.PurposeId == ComponentPurposeIds.Faq);
        ComponentIntelligenceEntry faq = Assert.Single(catalogue.ElementTypes, e => e.Alias == "acmeFaqItem");
        Assert.NotEmpty(faq.Placement);
        Assert.Equal(12, faq.Placement[0].GridColumns);
        ComponentIntelligenceEntry unsupported = Assert.Single(catalogue.ElementTypes, e => e.Alias == "acmeUnsupported");
        Assert.Equal(GenerationReadiness.NotReady, unsupported.GenerationReadiness);
        Assert.DoesNotContain(catalogue.DocumentTypes, e => e.Alias.StartsWith("umbfy", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(catalogue.ElementTypes, e => e.Alias.StartsWith("umbfySk", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Catalogue_BuildsFromRepresentativeWebsiteFixture_WithoutHardcodedKitAliases()
    {
        var docs = Helpers.RepresentativeWebsiteFixture.LoadDocumentTypes();
        Assert.NotEmpty(docs); // fixture must load; never silently skip custom-schema coverage
        SchemaSnapshot snapshot = new()
        {
            Fingerprint = "fp-rep-site",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Cultures = ["en", "da"],
            DocumentTypes = docs.Where(d => !d.IsElement).ToArray(),
            ElementTypes = docs.Where(d => d.IsElement).ToArray(),
            BlockEditors = [],
            Coverage = new CapabilityCoverage
            {
                PropertyCount = docs.Sum(d => d.Properties.Count),
                SupportedCount = docs.SelectMany(d => d.Properties).Count(p => p.Supported),
                UnsupportedCount = docs.SelectMany(d => d.Properties).Count(p => !p.Supported),
                UnknownCount = docs.SelectMany(d => d.Properties).Count(p => p.Kind == PropertyEditorKind.Unknown),
            },
        };

        ComponentIntelligenceCatalogue catalogue = ComponentIntelligenceService.Build(snapshot);
        Assert.True(catalogue.Coverage.DocumentTypeCount + catalogue.Coverage.ElementTypeCount > 0);
        Assert.All(catalogue.DocumentTypes.Concat(catalogue.ElementTypes), e =>
        {
            Assert.False(string.IsNullOrWhiteSpace(e.Purpose.PurposeId));
            Assert.Contains(e.GenerationReadiness, new[]
            {
                GenerationReadiness.Ready,
                GenerationReadiness.Partial,
                GenerationReadiness.NotReady,
            });
        });
    }

    [Fact]
    public void Catalogue_BuildsFromStarterKitShapedSchema_ViaHeuristicsNotHardcodedAliases()
    {
        // Simulates discovering an installed Starter Kit site. Production code must not special-case these aliases.
        Guid heroKey = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        Guid settingsKey = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        Guid nestedKey = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff");
        SchemaSnapshot snapshot = new()
        {
            Fingerprint = "fp-kit-shaped",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Cultures = ["en-US"],
            DocumentTypes =
            [
                new ContentTypeProfile
                {
                    Key = Guid.NewGuid(),
                    Alias = "umbfySkContentPage",
                    Name = "Content Page",
                    IsElement = false,
                    AllowedAsRoot = false,
                    Properties =
                    [
                        Prop("umbfySkPageBlocks", PropertyEditorKind.BlockGrid),
                    ],
                },
            ],
            ElementTypes =
            [
                new ContentTypeProfile
                {
                    Key = heroKey,
                    Alias = "umbfySkHero",
                    Name = "Hero",
                    IsElement = true,
                    Properties =
                    [
                        Prop("heading", PropertyEditorKind.ShortText, mandatory: true),
                        Prop("image", PropertyEditorKind.MediaPicker),
                        Prop("cta", PropertyEditorKind.MultiUrlPicker),
                    ],
                },
                new ContentTypeProfile
                {
                    Key = settingsKey,
                    Alias = "umbfySkHeroSettings",
                    Name = "Hero Settings",
                    IsElement = true,
                    Properties =
                    [
                        Prop("theme", PropertyEditorKind.Boolean),
                    ],
                },
                new ContentTypeProfile
                {
                    Key = nestedKey,
                    Alias = "umbfySkSection",
                    Name = "Section",
                    IsElement = true,
                    Properties =
                    [
                        Prop("inner", PropertyEditorKind.BlockGrid),
                    ],
                },
            ],
            BlockEditors =
            [
                new BlockEditorProfile
                {
                    DataTypeKey = Guid.NewGuid(),
                    DataTypeName = "Page Blocks",
                    PropertyEditorAlias = "Umbraco.BlockGrid",
                    Kind = PropertyEditorKind.BlockGrid,
                    GridColumns = 12,
                    Blocks =
                    [
                        new BlockTypeCapability
                        {
                            ContentElementTypeKey = heroKey,
                            ContentElementTypeAlias = "umbfySkHero",
                            SettingsElementTypeKey = settingsKey,
                            SettingsElementTypeAlias = "umbfySkHeroSettings",
                            AllowAtRoot = true,
                            AllowInAreas = false,
                            Areas =
                            [
                                new BlockAreaCapability
                                {
                                    Key = Guid.NewGuid(),
                                    Alias = "main",
                                    Min = 0,
                                    Max = 2,
                                    ColumnSpan = 12,
                                    AllowedElementTypeAliases = ["umbfySkSection"],
                                    AllowedElementTypeKeys = [nestedKey],
                                },
                            ],
                        },
                        new BlockTypeCapability
                        {
                            ContentElementTypeKey = nestedKey,
                            ContentElementTypeAlias = "umbfySkSection",
                            AllowAtRoot = false,
                            AllowInAreas = true,
                            Areas = [],
                        },
                    ],
                },
            ],
            Coverage = new CapabilityCoverage
            {
                PropertyCount = 5,
                SupportedCount = 5,
                UnsupportedCount = 0,
                UnknownCount = 0,
            },
        };

        ComponentIntelligenceCatalogue catalogue = ComponentIntelligenceService.Build(snapshot);
        ComponentIntelligenceEntry hero = Assert.Single(catalogue.ElementTypes, e => e.Alias == "umbfySkHero");
        Assert.Equal(ComponentPurposeIds.Hero, hero.Purpose.PurposeId);
        Assert.Equal(GenerationReadiness.Partial, hero.GenerationReadiness); // optional media/link refs
        Assert.NotEmpty(hero.Placement);
        Assert.False(hero.Placement[0].AllowInAreas);
        // Placement.AreaAliases = reverse index of parent areas that accept this element (not own nested areas).
        Assert.Empty(hero.Placement[0].AreaAliases);
        BlockEditorIntelligence editor = Assert.Single(catalogue.BlockEditors);
        BlockTypeIntelligence heroBlock = Assert.Single(editor.Blocks, b => b.ContentElementTypeAlias == "umbfySkHero");
        Assert.Equal(settingsKey, heroBlock.SettingsElementTypeKey);
        Assert.Equal("umbfySkHeroSettings", heroBlock.SettingsElementTypeAlias);
        Assert.Contains(heroBlock.Areas, a => a.Alias == "main"); // defined nested areas stay on the block
        ComponentIntelligenceEntry section = Assert.Single(catalogue.ElementTypes, e => e.Alias == "umbfySkSection");
        Assert.Equal(ComponentPurposeIds.LayoutContainer, section.Purpose.PurposeId);
        Assert.Contains(section.Placement[0].AreaAliases, a => a.Equals("main", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(ComponentIntelligenceService.MaxCatalogueRecursionDepth, BlockEditorIntrospector.MaxAreaNestingDepth);
    }

    [Fact]
    public void Catalogue_OptionalReferenceFields_ArePartialNotReady()
    {
        SchemaSnapshot snapshot = new()
        {
            Fingerprint = "fp-optional-ref",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Cultures = ["en"],
            DocumentTypes = [],
            ElementTypes =
            [
                Element(
                    "promoHero",
                    "Promo hero",
                    Prop("headline", PropertyEditorKind.ShortText, mandatory: true),
                    Prop("image", PropertyEditorKind.MediaPicker),
                    Prop("cta", PropertyEditorKind.MultiUrlPicker)),
            ],
            BlockEditors = [],
            Coverage = new CapabilityCoverage
            {
                PropertyCount = 3,
                SupportedCount = 3,
                UnsupportedCount = 0,
                UnknownCount = 0,
            },
        };

        ComponentIntelligenceEntry entry = Assert.Single(ComponentIntelligenceService.Build(snapshot).ElementTypes);
        Assert.Equal(GenerationReadiness.Partial, entry.GenerationReadiness);
        Assert.Contains(entry.ReadinessNotes, n => n.Contains("reference", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(
            entry.ReadinessNotes,
            n => n.Contains("All discovered fields are AI-generatable", StringComparison.Ordinal));
    }

    [Fact]
    public void PurposeSuggestor_CoversCtaTestimonialsAndServiceGrid()
    {
        Assert.Equal(
            ComponentPurposeIds.Cta,
            ComponentPurposeSuggestor.Suggest(Element(
                "promoCta",
                "Promo CTA",
                Prop("label", PropertyEditorKind.ShortText),
                Prop("link", PropertyEditorKind.MultiUrlPicker))).PurposeId);

        Assert.Equal(
            ComponentPurposeIds.Testimonials,
            ComponentPurposeSuggestor.Suggest(Element(
                "customerQuote",
                "Customer quote",
                Prop("quote", PropertyEditorKind.LongText),
                Prop("author", PropertyEditorKind.ShortText))).PurposeId);

        Assert.Equal(
            ComponentPurposeIds.ServiceGrid,
            ComponentPurposeSuggestor.Suggest(Element(
                "featureCards",
                "Feature cards",
                Prop("title", PropertyEditorKind.ShortText),
                Prop("services", PropertyEditorKind.ShortText))).PurposeId);
    }

    [Fact]
    public void CatalogueCache_InvalidatesOnFingerprintChange()
    {
        var cache = new ComponentIntelligenceCatalogueCache();
        var first = ComponentIntelligenceService.Build(MinimalSnapshot("fp-a"));
        cache.Set(first);
        Assert.Same(first, cache.TryGet("fp-a"));
        Assert.Null(cache.TryGet("fp-b"));
        cache.Invalidate();
        Assert.Null(cache.TryGet("fp-a"));
    }

    [Fact]
    public void Catalogue_PreservesCompositionAndCultureHints()
    {
        var compositionKey = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        SchemaSnapshot snapshot = MinimalSnapshot("fp-comp");
        snapshot = new SchemaSnapshot
        {
            Fingerprint = snapshot.Fingerprint,
            GeneratedUtc = snapshot.GeneratedUtc,
            Cultures = ["en-GB", "da"],
            DocumentTypes =
            [
                new ContentTypeProfile
                {
                    Key = Guid.NewGuid(),
                    Alias = "pageWithSeo",
                    Name = "Page with SEO",
                    IsElement = false,
                    Variations = "Culture",
                    Compositions = [new CompositionRef { Key = compositionKey, Alias = "seoBits" }],
                    Properties =
                    [
                        Prop("seoTitle", PropertyEditorKind.ShortText, mandatory: true),
                    ],
                },
            ],
            ElementTypes = [],
            BlockEditors = [],
            Coverage = new CapabilityCoverage
            {
                PropertyCount = 1,
                SupportedCount = 1,
                UnsupportedCount = 0,
                UnknownCount = 0,
            },
        };

        ComponentIntelligenceCatalogue catalogue = ComponentIntelligenceService.Build(snapshot);
        ComponentIntelligenceEntry page = Assert.Single(catalogue.DocumentTypes);
        Assert.Equal("Culture", page.Variations);
        Assert.Contains(page.Compositions, c => c.Alias == "seoBits");
        Assert.Equal(["en-GB", "da"], catalogue.Cultures);
        Assert.Equal(GenerationReadiness.Ready, page.GenerationReadiness);
    }

    private static SchemaSnapshot MinimalSnapshot(string fingerprint) =>
        new()
        {
            Fingerprint = fingerprint,
            GeneratedUtc = DateTimeOffset.UtcNow,
            Cultures = ["en"],
            DocumentTypes = [],
            ElementTypes = [],
            BlockEditors = [],
            Coverage = new CapabilityCoverage
            {
                PropertyCount = 0,
                SupportedCount = 0,
                UnsupportedCount = 0,
                UnknownCount = 0,
            },
        };

    private static ContentTypeProfile Element(string alias, string name, params PropertyCapability[] properties) =>
        new()
        {
            Key = Guid.NewGuid(),
            Alias = alias,
            Name = name,
            IsElement = true,
            Properties = properties,
        };

    private static PropertyCapability Prop(string alias, string kind, bool mandatory = false) =>
        new()
        {
            Key = Guid.NewGuid(),
            Alias = alias,
            Name = alias,
            DataTypeKey = Guid.NewGuid(),
            PropertyEditorAlias = kind switch
            {
                PropertyEditorKind.ShortText => "Umbraco.TextBox",
                PropertyEditorKind.RichText => "Umbraco.RichText",
                PropertyEditorKind.LongText => "Umbraco.TextArea",
                PropertyEditorKind.MediaPicker => "Umbraco.MediaPicker3",
                PropertyEditorKind.MultiUrlPicker => "Umbraco.MultiUrlPicker",
                PropertyEditorKind.Boolean => "Umbraco.TrueFalse",
                PropertyEditorKind.BlockGrid => "Umbraco.BlockGrid",
                PropertyEditorKind.BlockList => "Umbraco.BlockList",
                _ => "Umbraco.Label",
            },
            Kind = kind,
            Supported = kind is not PropertyEditorKind.Unknown and not PropertyEditorKind.Unsupported,
            Mandatory = mandatory,
        };
}
