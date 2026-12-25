using System.Reflection;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Xunit;
using AreaAllowanceKind = UMBFY.Umbraco.ContentStudio.Discovery.Models.AreaAllowanceKind;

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
                                    AllowanceKind = AreaAllowanceKind.Restricted,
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
                                    AllowanceKind = AreaAllowanceKind.Restricted,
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

    [Fact]
    public void Catalogue_PreservesPropertyDataTypeKeyAndDoesNotMergeDistinctBlockGrids()
    {
        Guid heroKey = Guid.Parse("11111111-1111-1111-1111-111111111111");
        Guid promoKey = Guid.Parse("22222222-2222-2222-2222-222222222222");
        Guid gridA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        Guid gridB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        Guid pageKey = Guid.Parse("33333333-3333-3333-3333-333333333333");
        Guid propA = Guid.Parse("44444444-4444-4444-4444-444444444444");
        Guid propB = Guid.Parse("55555555-5555-5555-5555-555555555555");

        SchemaSnapshot snapshot = new()
        {
            Fingerprint = "fp-multi-grid",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Cultures = ["en"],
            DocumentTypes =
            [
                new ContentTypeProfile
                {
                    Key = pageKey,
                    Alias = "landing",
                    Name = "Landing",
                    IsElement = false,
                    Properties =
                    [
                        new PropertyCapability
                        {
                            Key = propA,
                            Alias = "mainGrid",
                            Name = "Main grid",
                            DataTypeKey = gridA,
                            PropertyEditorAlias = "Umbraco.BlockGrid",
                            Kind = PropertyEditorKind.BlockGrid,
                            Supported = true,
                        },
                        new PropertyCapability
                        {
                            Key = propB,
                            Alias = "promoGrid",
                            Name = "Promo grid",
                            DataTypeKey = gridB,
                            PropertyEditorAlias = "Umbraco.BlockGrid",
                            Kind = PropertyEditorKind.BlockGrid,
                            Supported = true,
                        },
                    ],
                },
            ],
            ElementTypes =
            [
                new ContentTypeProfile
                {
                    Key = heroKey,
                    Alias = "heroBlock",
                    Name = "Hero",
                    IsElement = true,
                    Properties = [Prop("title", PropertyEditorKind.ShortText)],
                },
                new ContentTypeProfile
                {
                    Key = promoKey,
                    Alias = "promoBlock",
                    Name = "Promo",
                    IsElement = true,
                    Properties = [Prop("title", PropertyEditorKind.ShortText)],
                },
            ],
            BlockEditors =
            [
                new BlockEditorProfile
                {
                    DataTypeKey = gridA,
                    DataTypeName = "Main Grid",
                    PropertyEditorAlias = "Umbraco.BlockGrid",
                    Kind = PropertyEditorKind.BlockGrid,
                    ConfigurationFingerprint = "fp-a",
                    Blocks =
                    [
                        new BlockTypeCapability
                        {
                            ContentElementTypeKey = heroKey,
                            ContentElementTypeAlias = "heroBlock",
                            AllowAtRoot = true,
                            Areas = [],
                        },
                    ],
                },
                new BlockEditorProfile
                {
                    DataTypeKey = gridB,
                    DataTypeName = "Promo Grid",
                    PropertyEditorAlias = "Umbraco.BlockGrid",
                    Kind = PropertyEditorKind.BlockGrid,
                    ConfigurationFingerprint = "fp-b",
                    Blocks =
                    [
                        new BlockTypeCapability
                        {
                            ContentElementTypeKey = promoKey,
                            ContentElementTypeAlias = "promoBlock",
                            AllowAtRoot = true,
                            Areas = [],
                        },
                    ],
                },
            ],
            Coverage = new CapabilityCoverage
            {
                PropertyCount = 4,
                SupportedCount = 4,
                UnsupportedCount = 0,
                UnknownCount = 0,
            },
        };

        ComponentIntelligenceCatalogue catalogue = ComponentIntelligenceService.Build(snapshot);
        ComponentIntelligenceEntry page = Assert.Single(catalogue.DocumentTypes);
        Assert.Equal(gridA, Assert.Single(page.Properties, p => p.Alias == "mainGrid").DataTypeKey);
        Assert.Equal(gridB, Assert.Single(page.Properties, p => p.Alias == "promoGrid").DataTypeKey);
        Assert.Equal("fp-a", Assert.Single(page.Properties, p => p.Alias == "mainGrid").ConfigurationFingerprint);
        Assert.Equal("fp-b", Assert.Single(page.Properties, p => p.Alias == "promoGrid").ConfigurationFingerprint);

        ComponentIntelligenceEntry hero = Assert.Single(catalogue.ElementTypes, e => e.Alias == "heroBlock");
        Assert.Single(hero.Placement);
        Assert.Equal(gridA, hero.Placement[0].DataTypeKey);
        Assert.DoesNotContain(hero.Placement, p => p.DataTypeKey == gridB);

        ComponentIntelligenceEntry promo = Assert.Single(catalogue.ElementTypes, e => e.Alias == "promoBlock");
        Assert.Equal(gridB, Assert.Single(promo.Placement).DataTypeKey);
    }

    [Fact]
    public void Placement_OpenAllowance_AllowsAllowInAreas_UnknownDoesNotSilentlyProhibit()
    {
        Guid childKey = Guid.Parse("66666666-6666-6666-6666-666666666666");
        Guid parentKey = Guid.Parse("77777777-7777-7777-7777-777777777777");
        Guid areaKey = Guid.Parse("88888888-8888-8888-8888-888888888888");
        Guid unknownAreaKey = Guid.Parse("99999999-9999-9999-9999-999999999999");

        SchemaSnapshot snapshot = new()
        {
            Fingerprint = "fp-allowance",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Cultures = ["en"],
            DocumentTypes = [],
            ElementTypes =
            [
                new ContentTypeProfile
                {
                    Key = parentKey,
                    Alias = "section",
                    Name = "Section",
                    IsElement = true,
                    Properties = [Prop("title", PropertyEditorKind.ShortText)],
                },
                new ContentTypeProfile
                {
                    Key = childKey,
                    Alias = "tile",
                    Name = "Tile",
                    IsElement = true,
                    Properties = [Prop("title", PropertyEditorKind.ShortText)],
                },
            ],
            BlockEditors =
            [
                new BlockEditorProfile
                {
                    DataTypeKey = Guid.NewGuid(),
                    DataTypeName = "Grid",
                    PropertyEditorAlias = "Umbraco.BlockGrid",
                    Kind = PropertyEditorKind.BlockGrid,
                    Blocks =
                    [
                        new BlockTypeCapability
                        {
                            ContentElementTypeKey = parentKey,
                            ContentElementTypeAlias = "section",
                            AllowAtRoot = true,
                            Areas =
                            [
                                new BlockAreaCapability
                                {
                                    Key = areaKey,
                                    Alias = "openArea",
                                    AllowanceKind = AreaAllowanceKind.Open,
                                    AllowedElementTypeKeys = [],
                                    AllowedElementTypeAliases = [],
                                },
                                new BlockAreaCapability
                                {
                                    Key = unknownAreaKey,
                                    Alias = "unknownArea",
                                    AllowanceKind = AreaAllowanceKind.Unknown,
                                    AllowedElementTypeKeys = [],
                                    AllowedElementTypeAliases = [],
                                },
                            ],
                        },
                        new BlockTypeCapability
                        {
                            ContentElementTypeKey = childKey,
                            ContentElementTypeAlias = "tile",
                            AllowAtRoot = false,
                            AllowInAreas = true,
                            Areas = [],
                        },
                    ],
                },
            ],
            Coverage = new CapabilityCoverage
            {
                PropertyCount = 2,
                SupportedCount = 2,
                UnsupportedCount = 0,
                UnknownCount = 0,
            },
        };

        ComponentIntelligenceEntry tile = Assert.Single(
            ComponentIntelligenceService.Build(snapshot).ElementTypes,
            e => e.Alias == "tile");
        ComponentPlacementConstraint placement = Assert.Single(tile.Placement);
        Assert.Contains(placement.AcceptedAreas, a =>
            a.AreaKey == areaKey && a.Acceptance == AreaAcceptanceKind.Allowed);
        Assert.Contains(placement.AcceptedAreas, a =>
            a.AreaKey == unknownAreaKey && a.Acceptance == AreaAcceptanceKind.Unknown);
        Assert.Contains(placement.AreaAliases, a => a.Equals("openArea", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(placement.AreaAliases, a => a.Equals("unknownArea", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(GenerationReadiness.NotReady, tile.Readiness.PlacementCompatibility);
        Assert.True(tile.Readiness.BlocksAutomaticComposition);
    }

    [Fact]
    public void Dependencies_TraverseNestedEditors_WithCycleDetection()
    {
        Guid outerKey = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa01");
        Guid innerKey = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa02");
        Guid outerDt = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb01");
        Guid innerDt = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb02");

        var outer = new ContentTypeProfile
        {
            Key = outerKey,
            Alias = "outer",
            Name = "Outer",
            IsElement = true,
            Properties =
            [
                new PropertyCapability
                {
                    Key = Guid.NewGuid(),
                    Alias = "innerGrid",
                    Name = "Inner grid",
                    DataTypeKey = outerDt,
                    PropertyEditorAlias = "Umbraco.BlockGrid",
                    Kind = PropertyEditorKind.BlockGrid,
                    Supported = true,
                },
            ],
        };
        var inner = new ContentTypeProfile
        {
            Key = innerKey,
            Alias = "inner",
            Name = "Inner",
            IsElement = true,
            Properties =
            [
                new PropertyCapability
                {
                    Key = Guid.NewGuid(),
                    Alias = "back",
                    Name = "Back",
                    DataTypeKey = innerDt,
                    PropertyEditorAlias = "Umbraco.BlockGrid",
                    Kind = PropertyEditorKind.BlockGrid,
                    Supported = true,
                },
            ],
        };

        SchemaSnapshot snapshot = new()
        {
            Fingerprint = "fp-deps",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Cultures = ["en"],
            DocumentTypes = [],
            ElementTypes = [outer, inner],
            BlockEditors =
            [
                new BlockEditorProfile
                {
                    DataTypeKey = outerDt,
                    DataTypeName = "Outer DT",
                    PropertyEditorAlias = "Umbraco.BlockGrid",
                    Kind = PropertyEditorKind.BlockGrid,
                    ConfigurationFingerprint = "outer-fp",
                    Blocks =
                    [
                        new BlockTypeCapability
                        {
                            ContentElementTypeKey = innerKey,
                            ContentElementTypeAlias = "inner",
                            Areas = [],
                        },
                    ],
                },
                new BlockEditorProfile
                {
                    DataTypeKey = innerDt,
                    DataTypeName = "Inner DT",
                    PropertyEditorAlias = "Umbraco.BlockGrid",
                    Kind = PropertyEditorKind.BlockGrid,
                    ConfigurationFingerprint = "inner-fp",
                    Blocks =
                    [
                        new BlockTypeCapability
                        {
                            ContentElementTypeKey = outerKey,
                            ContentElementTypeAlias = "outer",
                            Areas = [],
                        },
                    ],
                },
            ],
            Coverage = new CapabilityCoverage
            {
                PropertyCount = 2,
                SupportedCount = 2,
                UnsupportedCount = 0,
                UnknownCount = 0,
            },
        };

        ComponentIntelligenceEntry entry = Assert.Single(
            ComponentIntelligenceService.Build(snapshot).ElementTypes,
            e => e.Alias == "outer");
        // Exact graph for outer→inner→outer:
        // 1) nested-editor edge on outer, 2) content child inner,
        // 3) nested-editor edge on inner, 4) cycle marker back to outer.
        Assert.Equal(4, entry.Dependencies.Count);
        Assert.Contains(
            entry.Dependencies,
            d => d.Alias == "outer" && d.RelationKind == "nested-editor" && !d.CycleDetected && !d.Truncated);
        Assert.Contains(
            entry.Dependencies,
            d => d.Alias == "inner" && d.RelationKind == "content" && !d.CycleDetected);
        Assert.Contains(
            entry.Dependencies,
            d => d.Alias == "inner" && d.RelationKind == "nested-editor" && !d.CycleDetected);
        Assert.Contains(
            entry.Dependencies,
            d => d.Alias == "outer" && d.CycleDetected);
        Assert.DoesNotContain(entry.Dependencies, d => d.Truncated);
        Assert.Equal(ComponentDependencyWalker.MaxNodes, ComponentIntelligenceService.MaxDependencyNodes);
        Assert.Equal(ComponentDependencyWalker.MaxDepth, ComponentIntelligenceService.MaxCatalogueRecursionDepth);
    }

    [Fact]
    public async Task GetScopedCatalogueAsync_RejectsBrowseDeniedWebsiteRoot()
    {
        Guid root = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeee7");
        FakeWebsiteRootValidator roots = new();
        roots.ValidRoots.Add(root);
        FakeAccessService access = new();
        access.DeniedSites.Add(root);

        ComponentIntelligenceService service = CreateScopedService(roots: roots, access: access);
        ComponentIntelligenceForbiddenException ex = await Assert.ThrowsAsync<ComponentIntelligenceForbiddenException>(() =>
            service.GetScopedCatalogueAsync(
                FakeUser.Instance,
                new ScopedComponentIntelligenceRequest { SiteRootKey = root, Culture = "en-US" }));
        Assert.Contains("Browse permission", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetScopedCatalogueAsync_RejectsUserDeniedCulture()
    {
        Guid root = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeee8");
        FakeWebsiteRootValidator roots = new();
        roots.ValidRoots.Add(root);
        FakeCultureCatalog cultures = new();
        cultures.DeniedCultures.Add("da-DK");

        ComponentIntelligenceService service = CreateScopedService(roots: roots, cultures: cultures);
        ComponentIntelligenceForbiddenException ex = await Assert.ThrowsAsync<ComponentIntelligenceForbiddenException>(() =>
            service.GetScopedCatalogueAsync(
                FakeUser.Instance,
                new ScopedComponentIntelligenceRequest { SiteRootKey = root, Culture = "da-DK" }));
        Assert.Contains("Language permission", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PurposeSuggestor_ExposesMatchStrength_NotOnlyConfidence()
    {
        ComponentPurposeSuggestion suggestion = ComponentPurposeSuggestor.Suggest(Element(
            "acmeBannerStrip",
            "Banner strip",
            Prop("headline", PropertyEditorKind.ShortText),
            Prop("image", PropertyEditorKind.MediaPicker),
            Prop("button", PropertyEditorKind.MultiUrlPicker)));
        Assert.False(string.IsNullOrWhiteSpace(suggestion.MatchStrength));
        Assert.Contains(
            suggestion.MatchStrength,
            new[]
            {
                PurposeMatchStrength.StrongMatch,
                PurposeMatchStrength.PossibleMatch,
                PurposeMatchStrength.Ambiguous,
                PurposeMatchStrength.Unclassified,
            });
        Assert.Equal("Strong Match", PurposeMatchStrength.DisplayLabel(PurposeMatchStrength.StrongMatch));
    }

    [Theory]
    [InlineData("headline", PropertyEditorKind.ShortText, false, BlockFieldFiller.Ai)]
    [InlineData("photo", PropertyEditorKind.MediaPicker, false, BlockFieldFiller.Choice)]
    [InlineData("photoAlt", PropertyEditorKind.ShortText, false, BlockFieldFiller.You)]
    [InlineData("linkUrl", PropertyEditorKind.ShortText, false, BlockFieldFiller.You)]
    [InlineData("embedCode", PropertyEditorKind.LongText, true, BlockFieldFiller.You)]
    [InlineData("cta", PropertyEditorKind.MultiUrlPicker, true, BlockFieldFiller.Choice)]
    [InlineData("wide", PropertyEditorKind.Boolean, true, BlockFieldFiller.Default)]
    [InlineData("from", PropertyEditorKind.DateTime, false, BlockFieldFiller.Default)]
    [InlineData("from", PropertyEditorKind.DateTime, true, BlockFieldFiller.You)]
    public void Fields_AreShownAsFilledByWhoeverReallyFillsThem(string alias, string kind, bool mandatory, string expected)
    {
        SchemaSnapshot snapshot = new()
        {
            Fingerprint = "fp-filled", GeneratedUtc = DateTimeOffset.UtcNow, Cultures = ["en"], DocumentTypes = [],
            ElementTypes = [Element("card", "Card", Prop(alias, kind, mandatory))], BlockEditors = [],
            Coverage = new CapabilityCoverage { PropertyCount = 1, SupportedCount = 1, UnsupportedCount = 0, UnknownCount = 0 },
        };
        ComponentIntelligenceEntry entry = Assert.Single(ComponentIntelligenceService.Build(snapshot).ElementTypes);
        Assert.Equal(expected, Assert.Single(entry.Properties).FilledBy);
    }

    [Fact]
    public void Readiness_LayoutBlocksAndRequiredPictures_CanBePlanned()
    {
        ContentTypeProfile columns = Element("columns", "Columns");
        ContentTypeProfile empty = Element("spacer", "Spacer");
        ContentTypeProfile hero = Element(
            "hero", "Hero", Prop("title", PropertyEditorKind.ShortText, mandatory: true), Prop("photo", PropertyEditorKind.MediaPicker, mandatory: true));
        ContentTypeProfile related = Element(
            "related", "Related", Prop("title", PropertyEditorKind.ShortText), Prop("page", PropertyEditorKind.ContentPicker, mandatory: true),
            Prop("link", PropertyEditorKind.MultiUrlPicker, mandatory: true));
        ContentTypeProfile member = Element(
            "member", "Member", Prop("title", PropertyEditorKind.ShortText),
            Prop("person", PropertyEditorKind.ContentPicker, mandatory: true, editor: "Umbraco.MultiNodeTreePicker"));
        ContentTypeProfile video = Element("video", "Video", Prop("embedCode", PropertyEditorKind.LongText, mandatory: true));
        ContentTypeProfile photo = Element("photo", "Photo", Prop("image", PropertyEditorKind.MediaPicker));
        ContentTypeProfile cards = Element("cards", "Cards", Prop("items", PropertyEditorKind.BlockList));
        SchemaSnapshot snapshot = new()
        {
            Fingerprint = "fp-layout",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Cultures = ["en"],
            DocumentTypes = [],
            ElementTypes = [columns, empty, hero, related, member, video, photo, cards],
            BlockEditors =
            [
                new BlockEditorProfile
                {
                    DataTypeKey = Guid.NewGuid(),
                    DataTypeName = "Grid",
                    PropertyEditorAlias = "Umbraco.BlockGrid",
                    Kind = PropertyEditorKind.BlockGrid,
                    Blocks =
                    [
                        new BlockTypeCapability
                        {
                            ContentElementTypeKey = columns.Key,
                            ContentElementTypeAlias = columns.Alias,
                            AllowAtRoot = true,
                            AllowInAreas = false,
                            Areas =
                            [
                                new BlockAreaCapability
                                {
                                    Key = Guid.NewGuid(), Alias = "left", AllowanceKind = AreaAllowanceKind.Open,
                                    AllowedElementTypeKeys = [], AllowedElementTypeAliases = [],
                                },
                            ],
                        },
                        new BlockTypeCapability { ContentElementTypeKey = empty.Key, ContentElementTypeAlias = empty.Alias, AllowAtRoot = true },
                    ],
                },
            ],
            Coverage = new CapabilityCoverage { PropertyCount = 4, SupportedCount = 4, UnsupportedCount = 0, UnknownCount = 0 },
        };
        IReadOnlyList<ComponentIntelligenceEntry> entries = ComponentIntelligenceService.Build(snapshot).ElementTypes;

        ComponentGenerationReadiness layout = entries.Single(e => e.Alias == "columns").Readiness;
        Assert.False(layout.BlocksAutomaticComposition);
        Assert.Equal(GenerationReadiness.Ready, layout.Overall);
        Assert.Contains(layout.Reasons, r => r.Contains("holds other blocks", StringComparison.Ordinal));
        Assert.True(entries.Single(e => e.Alias == "spacer").Readiness.BlocksAutomaticComposition);

        ComponentGenerationReadiness picture = entries.Single(e => e.Alias == "hero").Readiness;
        Assert.False(picture.BlocksAutomaticComposition);
        Assert.Contains(picture.Reasons, r => r.Contains("choose during review", StringComparison.Ordinal));
        Assert.All(new[] { "photo", "cards" }, a => Assert.False(entries.Single(e => e.Alias == a).Readiness.BlocksAutomaticComposition, a));
        Assert.False(entries.Single(e => e.Alias == "related").Readiness.BlocksAutomaticComposition);
        Assert.True(entries.Single(e => e.Alias == "member").Readiness.BlocksAutomaticComposition);
        Assert.Equal(GenerationReadiness.NotApplicable, entries.Single(e => e.Alias == "video").Readiness.TextGeneration);
    }

    [Fact]
    public void Readiness_MandatoryDeterministicWithoutDefault_IsNotFullyReady()
    {
        SchemaSnapshot snapshot = new()
        {
            Fingerprint = "fp-det",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Cultures = ["en"],
            DocumentTypes = [],
            ElementTypes =
            [
                Element(
                    "toggleCard",
                    "Toggle card",
                    Prop("title", PropertyEditorKind.ShortText, mandatory: true),
                    Prop("enabled", PropertyEditorKind.Boolean, mandatory: true)),
            ],
            BlockEditors = [],
            Coverage = new CapabilityCoverage
            {
                PropertyCount = 2,
                SupportedCount = 2,
                UnsupportedCount = 0,
                UnknownCount = 0,
            },
        };

        ComponentIntelligenceEntry entry = Assert.Single(ComponentIntelligenceService.Build(snapshot).ElementTypes);
        Assert.NotEqual(GenerationReadiness.Ready, entry.Readiness.MandatoryProperties);
        Assert.Contains(entry.Readiness.Reasons, r => r.Contains("deterministic", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(entry.Properties, p => p.DataTypeKey != Guid.Empty);
    }


    [Fact]
    public async Task GetScopedCatalogueAsync_RejectsNestedSiteRootKey()
    {
        Guid nested = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeee1");
        Guid root = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeee2");
        FakeWebsiteRootValidator roots = new();
        roots.ValidRoots.Add(root);
        roots.InvalidRoots.Add(nested);

        ComponentIntelligenceService service = CreateScopedService(roots: roots);
        ComponentIntelligenceValidationException ex = await Assert.ThrowsAsync<ComponentIntelligenceValidationException>(() =>
            service.GetScopedCatalogueAsync(
                FakeUser.Instance,
                new ScopedComponentIntelligenceRequest { SiteRootKey = nested, Culture = "en-US" }));
        Assert.Contains("website root", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetScopedCatalogueAsync_RejectsUnauthorizedCultureForSite()
    {
        Guid root = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeee3");
        FakeWebsiteRootValidator roots = new();
        roots.ValidRoots.Add(root);
        FakeCultureCatalog cultures = new();
        cultures.SiteCultures[root] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "en-US" };

        ComponentIntelligenceService service = CreateScopedService(roots: roots, cultures: cultures);
        ComponentIntelligenceValidationException ex = await Assert.ThrowsAsync<ComponentIntelligenceValidationException>(() =>
            service.GetScopedCatalogueAsync(
                FakeUser.Instance,
                new ScopedComponentIntelligenceRequest { SiteRootKey = root, Culture = "da-DK" }));
        Assert.Contains("not configured for the selected website root", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetScopedCatalogueAsync_RejectsParentOutsideWebsiteRoot()
    {
        Guid root = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeee4");
        Guid parent = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeee5");
        FakeWebsiteRootValidator roots = new();
        roots.ValidRoots.Add(root);
        FakeKnowledgeContentValidator scope = new();
        scope.Existing.Add(parent);
        scope.ContentToSiteRoot[parent] = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeee6");

        ComponentIntelligenceService service = CreateScopedService(roots: roots, contentScope: scope);
        ComponentIntelligenceForbiddenException ex = await Assert.ThrowsAsync<ComponentIntelligenceForbiddenException>(() =>
            service.GetScopedCatalogueAsync(
                FakeUser.Instance,
                new ScopedComponentIntelligenceRequest
                {
                    SiteRootKey = root,
                    Culture = "en-US",
                    ParentDocumentKey = parent,
                }));
        Assert.Contains("website root", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Catalogue_RegistrationReadiness_DiffersByDataTypeSettings()
    {
        Guid tileKey = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa10");
        Guid softSettingsKey = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa11");
        Guid hardSettingsKey = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa12");
        Guid gridReady = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb10");
        Guid gridBlocked = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb11");

        var tile = new ContentTypeProfile
        {
            Key = tileKey,
            Alias = "sharedTile",
            Name = "Shared Tile",
            IsElement = true,
            Properties = [Prop("heading", PropertyEditorKind.ShortText, mandatory: true)],
        };
        var softSettings = new ContentTypeProfile
        {
            Key = softSettingsKey,
            Alias = "softSettings",
            Name = "Soft Settings",
            IsElement = true,
            Properties = [Prop("theme", PropertyEditorKind.ShortText, mandatory: false)],
        };
        var hardSettings = new ContentTypeProfile
        {
            Key = hardSettingsKey,
            Alias = "hardSettings",
            Name = "Hard Settings",
            IsElement = true,
            Properties =
            [
                new PropertyCapability
                {
                    Key = Guid.NewGuid(),
                    Alias = "legacyWidget",
                    Name = "Legacy widget",
                    DataTypeKey = Guid.NewGuid(),
                    PropertyEditorAlias = "Acme.Widget",
                    Kind = PropertyEditorKind.Unknown,
                    Supported = false,
                    UnsupportedReason = "Custom",
                    Mandatory = true,
                },
            ],
        };

        SchemaSnapshot snapshot = new()
        {
            Fingerprint = "fp-registration-readiness",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Cultures = ["en"],
            DocumentTypes = [],
            ElementTypes = [tile, softSettings, hardSettings],
            BlockEditors =
            [
                new BlockEditorProfile
                {
                    DataTypeKey = gridReady,
                    DataTypeName = "Ready Grid",
                    PropertyEditorAlias = "Umbraco.BlockGrid",
                    Kind = PropertyEditorKind.BlockGrid,
                    ConfigurationFingerprint = "fp-ready",
                    Blocks =
                    [
                        new BlockTypeCapability
                        {
                            ContentElementTypeKey = tileKey,
                            ContentElementTypeAlias = "sharedTile",
                            SettingsElementTypeKey = softSettingsKey,
                            SettingsElementTypeAlias = "softSettings",
                            AllowAtRoot = true,
                            Areas = [],
                        },
                    ],
                },
                new BlockEditorProfile
                {
                    DataTypeKey = gridBlocked,
                    DataTypeName = "Blocked Grid",
                    PropertyEditorAlias = "Umbraco.BlockGrid",
                    Kind = PropertyEditorKind.BlockGrid,
                    ConfigurationFingerprint = "fp-blocked",
                    Blocks =
                    [
                        new BlockTypeCapability
                        {
                            ContentElementTypeKey = tileKey,
                            ContentElementTypeAlias = "sharedTile",
                            SettingsElementTypeKey = hardSettingsKey,
                            SettingsElementTypeAlias = "hardSettings",
                            AllowAtRoot = true,
                            Areas = [],
                        },
                    ],
                },
            ],
            Coverage = new CapabilityCoverage
            {
                PropertyCount = 3,
                SupportedCount = 2,
                UnsupportedCount = 1,
                UnknownCount = 0,
            },
        };

        ComponentIntelligenceCatalogue catalogue = ComponentIntelligenceService.Build(snapshot);
        ComponentIntelligenceEntry entry = Assert.Single(catalogue.ElementTypes, e => e.Alias == "sharedTile");
        Assert.Equal(2, entry.Placement.Count);
        ComponentPlacementConstraint readyPlacement = Assert.Single(entry.Placement, p => p.DataTypeKey == gridReady);
        ComponentPlacementConstraint blockedPlacement = Assert.Single(entry.Placement, p => p.DataTypeKey == gridBlocked);
        Assert.NotNull(readyPlacement.Readiness);
        Assert.NotNull(blockedPlacement.Readiness);
        Assert.NotEqual(GenerationReadiness.NotReady, readyPlacement.Readiness!.Overall);
        Assert.Equal(GenerationReadiness.NotReady, blockedPlacement.Readiness!.Overall);
        Assert.Equal(GenerationReadiness.NotReady, blockedPlacement.Readiness.Settings);
        Assert.Equal(GenerationReadiness.NotReady, entry.GenerationReadiness);

        BlockTypeIntelligence readyBlock = Assert.Single(
            Assert.Single(catalogue.BlockEditors, e => e.DataTypeKey == gridReady).Blocks);
        BlockTypeIntelligence blockedBlock = Assert.Single(
            Assert.Single(catalogue.BlockEditors, e => e.DataTypeKey == gridBlocked).Blocks);
        Assert.Equal(readyPlacement.Readiness.Overall, readyBlock.Readiness?.Overall);
        Assert.Equal(GenerationReadiness.NotReady, blockedBlock.Readiness?.Overall);
    }

    [Fact]
    public void Dependencies_HighFanOut_HonorsSharedMaxNodesBudget()
    {
        Guid rootKey = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccc01");
        var children = new List<ContentTypeProfile>();
        var blocks = new List<BlockTypeCapability>();
        for (int i = 0; i < ComponentDependencyWalker.MaxNodes + 40; i++)
        {
            Guid childKey = Guid.Parse($"dddddddd-dddd-dddd-dddd-{i:D12}");
            children.Add(new ContentTypeProfile
            {
                Key = childKey,
                Alias = $"leaf{i}",
                Name = $"Leaf {i}",
                IsElement = true,
                Properties = [Prop("t", PropertyEditorKind.ShortText)],
            });
            blocks.Add(new BlockTypeCapability
            {
                ContentElementTypeKey = childKey,
                ContentElementTypeAlias = $"leaf{i}",
                Areas = [],
            });
        }

        Guid dt = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        var root = new ContentTypeProfile
        {
            Key = rootKey,
            Alias = "fanOutRoot",
            Name = "Fan out",
            IsElement = true,
            Properties =
            [
                new PropertyCapability
                {
                    Key = Guid.NewGuid(),
                    Alias = "grid",
                    Name = "Grid",
                    DataTypeKey = dt,
                    PropertyEditorAlias = "Umbraco.BlockGrid",
                    Kind = PropertyEditorKind.BlockGrid,
                    Supported = true,
                },
            ],
        };

        SchemaSnapshot snapshot = new()
        {
            Fingerprint = "fp-fanout",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Cultures = ["en"],
            DocumentTypes = [],
            ElementTypes = [root, .. children],
            BlockEditors =
            [
                new BlockEditorProfile
                {
                    DataTypeKey = dt,
                    DataTypeName = "Fan Grid",
                    PropertyEditorAlias = "Umbraco.BlockGrid",
                    Kind = PropertyEditorKind.BlockGrid,
                    ConfigurationFingerprint = "fp-fan",
                    Blocks = blocks,
                },
            ],
            Coverage = new CapabilityCoverage
            {
                PropertyCount = 1 + children.Count,
                SupportedCount = 1 + children.Count,
                UnsupportedCount = 0,
                UnknownCount = 0,
            },
        };

        ComponentIntelligenceEntry entry = Assert.Single(
            ComponentIntelligenceService.Build(snapshot).ElementTypes,
            e => e.Alias == "fanOutRoot");
        Assert.True(entry.Dependencies.Count <= ComponentDependencyWalker.MaxNodes);
        Assert.Equal(ComponentDependencyWalker.MaxNodes, entry.Dependencies.Count);
        Assert.Contains(entry.Dependencies, d => d.Truncated);
    }

    [Fact]
    public async Task GetScopedCatalogueAsync_RejectsTargetPropertyWithoutDocumentType()
    {
        Guid root = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee19");
        FakeWebsiteRootValidator roots = new();
        roots.ValidRoots.Add(root);
        ComponentIntelligenceService service = CreateScopedService(roots: roots);
        ComponentIntelligenceValidationException ex = await Assert.ThrowsAsync<ComponentIntelligenceValidationException>(() =>
            service.GetScopedCatalogueAsync(
                FakeUser.Instance,
                new ScopedComponentIntelligenceRequest
                {
                    SiteRootKey = root,
                    Culture = "en-US",
                    TargetPropertyTypeKey = Guid.Parse("ffffffff-ffff-ffff-ffff-fffffffffffe"),
                }));
        Assert.Contains("Target document type is required", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetScopedCatalogueAsync_RejectsUnknownTargetDocumentType()
    {
        Guid root = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee20");
        FakeWebsiteRootValidator roots = new();
        roots.ValidRoots.Add(root);
        ComponentIntelligenceService service = CreateScopedService(
            roots: roots,
            schema: new SnapshotSchemaDiscovery(MinimalSnapshot("fp-unknown-target")));
        ComponentIntelligenceValidationException ex = await Assert.ThrowsAsync<ComponentIntelligenceValidationException>(() =>
            service.GetScopedCatalogueAsync(
                FakeUser.Instance,
                new ScopedComponentIntelligenceRequest
                {
                    SiteRootKey = root,
                    Culture = "en-US",
                    TargetDocumentTypeKey = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"),
                }));
        Assert.Contains("Target document type was not found", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetScopedCatalogueAsync_UsesRegistrationReadinessForScopedDataType()
    {
        Guid root = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee21");
        Guid pageKey = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee22");
        Guid tileKey = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee23");
        Guid softSettings = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee24");
        Guid hardSettings = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee25");
        Guid gridA = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee26");
        Guid gridB = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee27");
        Guid propA = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee28");
        Guid propB = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee29");

        SchemaSnapshot snapshot = new()
        {
            Fingerprint = "fp-scoped-reg",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Cultures = ["en"],
            DocumentTypes =
            [
                new ContentTypeProfile
                {
                    Key = pageKey,
                    Alias = "landing",
                    Name = "Landing",
                    IsElement = false,
                    Properties =
                    [
                        new PropertyCapability
                        {
                            Key = propA,
                            Alias = "mainGrid",
                            Name = "Main",
                            DataTypeKey = gridA,
                            PropertyEditorAlias = "Umbraco.BlockGrid",
                            Kind = PropertyEditorKind.BlockGrid,
                            Supported = true,
                        },
                        new PropertyCapability
                        {
                            Key = propB,
                            Alias = "promoGrid",
                            Name = "Promo",
                            DataTypeKey = gridB,
                            PropertyEditorAlias = "Umbraco.BlockGrid",
                            Kind = PropertyEditorKind.BlockGrid,
                            Supported = true,
                        },
                    ],
                },
            ],
            ElementTypes =
            [
                new ContentTypeProfile
                {
                    Key = tileKey,
                    Alias = "sharedTile",
                    Name = "Shared Tile",
                    IsElement = true,
                    Properties = [Prop("heading", PropertyEditorKind.ShortText, mandatory: true)],
                },
                new ContentTypeProfile
                {
                    Key = softSettings,
                    Alias = "softSettings",
                    Name = "Soft",
                    IsElement = true,
                    Properties = [Prop("theme", PropertyEditorKind.ShortText)],
                },
                new ContentTypeProfile
                {
                    Key = hardSettings,
                    Alias = "hardSettings",
                    Name = "Hard",
                    IsElement = true,
                    Properties =
                    [
                        new PropertyCapability
                        {
                            Key = Guid.NewGuid(),
                            Alias = "legacyWidget",
                            Name = "Legacy",
                            DataTypeKey = Guid.NewGuid(),
                            PropertyEditorAlias = "Acme.Widget",
                            Kind = PropertyEditorKind.Unknown,
                            Supported = false,
                            UnsupportedReason = "Custom",
                            Mandatory = true,
                        },
                    ],
                },
            ],
            BlockEditors =
            [
                new BlockEditorProfile
                {
                    DataTypeKey = gridA,
                    DataTypeName = "A",
                    PropertyEditorAlias = "Umbraco.BlockGrid",
                    Kind = PropertyEditorKind.BlockGrid,
                    ConfigurationFingerprint = "a",
                    Blocks =
                    [
                        new BlockTypeCapability
                        {
                            ContentElementTypeKey = tileKey,
                            ContentElementTypeAlias = "sharedTile",
                            SettingsElementTypeKey = softSettings,
                            AllowAtRoot = true,
                            Areas = [],
                        },
                    ],
                },
                new BlockEditorProfile
                {
                    DataTypeKey = gridB,
                    DataTypeName = "B",
                    PropertyEditorAlias = "Umbraco.BlockGrid",
                    Kind = PropertyEditorKind.BlockGrid,
                    ConfigurationFingerprint = "b",
                    Blocks =
                    [
                        new BlockTypeCapability
                        {
                            ContentElementTypeKey = tileKey,
                            ContentElementTypeAlias = "sharedTile",
                            SettingsElementTypeKey = hardSettings,
                            AllowAtRoot = true,
                            Areas = [],
                        },
                    ],
                },
            ],
            Coverage = new CapabilityCoverage
            {
                PropertyCount = 5,
                SupportedCount = 4,
                UnsupportedCount = 1,
                UnknownCount = 0,
            },
        };

        FakeWebsiteRootValidator roots = new();
        roots.ValidRoots.Add(root);
        ComponentIntelligenceService service = CreateScopedService(
            roots: roots,
            schema: new SnapshotSchemaDiscovery(snapshot));

        ScopedComponentIntelligenceCatalogue scopedA = await service.GetScopedCatalogueAsync(
            FakeUser.Instance,
            new ScopedComponentIntelligenceRequest
            {
                SiteRootKey = root,
                Culture = "en-US",
                TargetDocumentTypeKey = pageKey,
                TargetPropertyTypeKey = propA,
            });
        ComponentIntelligenceEntry tileA = Assert.Single(scopedA.AllowedComponents);
        Assert.NotEqual(GenerationReadiness.NotReady, tileA.GenerationReadiness);

        ScopedComponentIntelligenceCatalogue scopedB = await service.GetScopedCatalogueAsync(
            FakeUser.Instance,
            new ScopedComponentIntelligenceRequest
            {
                SiteRootKey = root,
                Culture = "en-US",
                TargetDocumentTypeKey = pageKey,
                TargetPropertyTypeKey = propB,
            });
        ComponentIntelligenceEntry tileB = Assert.Single(scopedB.AllowedComponents);
        Assert.Equal(GenerationReadiness.NotReady, tileB.GenerationReadiness);
        Assert.Equal(GenerationReadiness.NotReady, tileB.Readiness.Settings);
    }

    [Theory]
    [InlineData("Nothing", "Nothing", true)]
    [InlineData("Nothing", "Culture", false)]
    [InlineData("Nothing", "Segment", false)]
    [InlineData("Culture", "CultureAndSegment", false)]
    [InlineData("Culture", "Culture", true)]
    [InlineData("Culture", "Nothing", true)]
    public async Task GetScopedCatalogueAsync_RefusesABlockEditorUmbracoCannotEdit(string page, string block, bool allowed)
    {
        Guid root = Guid.NewGuid(), pageKey = Guid.NewGuid(), blockKey = Guid.NewGuid(), grid = Guid.NewGuid();
        SchemaSnapshot snapshot = new()
        {
            Fingerprint = "fp-variation",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Cultures = ["en"],
            DocumentTypes =
            [
                new ContentTypeProfile
                {
                    Key = pageKey, Alias = "landing", Name = "Landing", IsElement = false, Variations = page,
                    Properties =
                    [
                        new PropertyCapability
                        {
                            Key = Guid.NewGuid(), Alias = "mainGrid", Name = "Main", DataTypeKey = grid,
                            PropertyEditorAlias = "Umbraco.BlockGrid", Kind = PropertyEditorKind.BlockGrid, Supported = true,
                        },
                    ],
                },
            ],
            ElementTypes =
            [
                new ContentTypeProfile
                {
                    Key = blockKey, Alias = "tile", Name = "Promo tile", IsElement = true, Variations = block,
                    Properties = [Prop("heading", PropertyEditorKind.ShortText, mandatory: true)],
                },
            ],
            BlockEditors =
            [
                new BlockEditorProfile
                {
                    DataTypeKey = grid, DataTypeName = "Grid", PropertyEditorAlias = "Umbraco.BlockGrid",
                    Kind = PropertyEditorKind.BlockGrid, ConfigurationFingerprint = "a",
                    Blocks = [new BlockTypeCapability { ContentElementTypeKey = blockKey, ContentElementTypeAlias = "tile", AllowAtRoot = true, Areas = [] }],
                },
            ],
            Coverage = new CapabilityCoverage { PropertyCount = 2, SupportedCount = 2, UnsupportedCount = 0, UnknownCount = 0 },
        };
        FakeWebsiteRootValidator roots = new();
        roots.ValidRoots.Add(root);
        ComponentIntelligenceService service = CreateScopedService(roots: roots, schema: new SnapshotSchemaDiscovery(snapshot));
        var request = new ScopedComponentIntelligenceRequest { SiteRootKey = root, Culture = "en-US", TargetDocumentTypeKey = pageKey };

        if (allowed)
        {
            Assert.Single((await service.GetScopedCatalogueAsync(FakeUser.Instance, request)).AllowedComponents);
            return;
        }

        var refused = await Assert.ThrowsAsync<ComponentIntelligenceValidationException>(() => service.GetScopedCatalogueAsync(FakeUser.Instance, request));
        Assert.Contains("Promo tile", refused.Message);
    }

    [Fact]
    public async Task GetScopedCatalogueAsync_RejectsTargetDocumentTypeNotAllowedUnderParent()
    {
        Guid root = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee30");
        Guid parentDoc = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee31");
        Guid parentTypeKey = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee32");
        Guid allowedChildKey = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee33");
        Guid prohibitedChildKey = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee34");

        SchemaSnapshot snapshot = new()
        {
            Fingerprint = "fp-parent-child-reject",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Cultures = ["en"],
            DocumentTypes =
            [
                new ContentTypeProfile
                {
                    Key = parentTypeKey,
                    Alias = "folder",
                    Name = "Folder",
                    IsElement = false,
                    AllowedChildAliases = ["landing"],
                    Properties = [],
                },
                new ContentTypeProfile
                {
                    Key = allowedChildKey,
                    Alias = "landing",
                    Name = "Landing",
                    IsElement = false,
                    Properties = [],
                },
                new ContentTypeProfile
                {
                    Key = prohibitedChildKey,
                    Alias = "blogPost",
                    Name = "Blog Post",
                    IsElement = false,
                    Properties = [],
                },
            ],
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

        FakeWebsiteRootValidator roots = new();
        roots.ValidRoots.Add(root);
        FakeKnowledgeContentValidator scope = new();
        scope.Existing.Add(parentDoc);
        scope.ContentToSiteRoot[parentDoc] = root;

        ComponentIntelligenceService service = CreateScopedService(
            roots: roots,
            contentScope: scope,
            schema: new SnapshotSchemaDiscovery(snapshot),
            content: ContentGraph.Create(parentDoc, parentTypeKey),
            idKeys: ContentGraph.IdMap(parentDoc, id: 42));

        ComponentIntelligenceValidationException ex = await Assert.ThrowsAsync<ComponentIntelligenceValidationException>(() =>
            service.GetScopedCatalogueAsync(
                FakeUser.Instance,
                new ScopedComponentIntelligenceRequest
                {
                    SiteRootKey = root,
                    Culture = "en-US",
                    ParentDocumentKey = parentDoc,
                    TargetDocumentTypeKey = prohibitedChildKey,
                }));
        Assert.Contains("not an allowed child", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetScopedCatalogueAsync_AcceptsAllowedParentChildTargetDocumentType()
    {
        Guid root = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee40");
        Guid parentDoc = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee41");
        Guid parentTypeKey = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee42");
        Guid childTypeKey = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee43");
        Guid gridKey = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee44");
        Guid propKey = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee45");
        Guid tileKey = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeee46");

        SchemaSnapshot snapshot = new()
        {
            Fingerprint = "fp-parent-child-ok",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Cultures = ["en"],
            DocumentTypes =
            [
                new ContentTypeProfile
                {
                    Key = parentTypeKey,
                    Alias = "folder",
                    Name = "Folder",
                    IsElement = false,
                    AllowedChildAliases = ["landing"],
                    Properties = [],
                },
                new ContentTypeProfile
                {
                    Key = childTypeKey,
                    Alias = "landing",
                    Name = "Landing",
                    IsElement = false,
                    Properties =
                    [
                        new PropertyCapability
                        {
                            Key = propKey,
                            Alias = "mainGrid",
                            Name = "Main",
                            DataTypeKey = gridKey,
                            PropertyEditorAlias = "Umbraco.BlockGrid",
                            Kind = PropertyEditorKind.BlockGrid,
                            Supported = true,
                        },
                    ],
                },
            ],
            ElementTypes =
            [
                new ContentTypeProfile
                {
                    Key = tileKey,
                    Alias = "tile",
                    Name = "Tile",
                    IsElement = true,
                    Properties = [Prop("heading", PropertyEditorKind.ShortText, mandatory: true)],
                },
            ],
            BlockEditors =
            [
                new BlockEditorProfile
                {
                    DataTypeKey = gridKey,
                    DataTypeName = "Main",
                    PropertyEditorAlias = "Umbraco.BlockGrid",
                    Kind = PropertyEditorKind.BlockGrid,
                    ConfigurationFingerprint = "grid",
                    Blocks =
                    [
                        new BlockTypeCapability
                        {
                            ContentElementTypeKey = tileKey,
                            ContentElementTypeAlias = "tile",
                            AllowAtRoot = true,
                            Areas = [],
                        },
                    ],
                },
            ],
            Coverage = new CapabilityCoverage
            {
                PropertyCount = 2,
                SupportedCount = 2,
                UnsupportedCount = 0,
                UnknownCount = 0,
            },
        };

        FakeWebsiteRootValidator roots = new();
        roots.ValidRoots.Add(root);
        FakeKnowledgeContentValidator scope = new();
        scope.Existing.Add(parentDoc);
        scope.ContentToSiteRoot[parentDoc] = root;

        ComponentIntelligenceService service = CreateScopedService(
            roots: roots,
            contentScope: scope,
            schema: new SnapshotSchemaDiscovery(snapshot),
            content: ContentGraph.Create(parentDoc, parentTypeKey),
            idKeys: ContentGraph.IdMap(parentDoc, id: 7));

        ScopedComponentIntelligenceCatalogue scoped = await service.GetScopedCatalogueAsync(
            FakeUser.Instance,
            new ScopedComponentIntelligenceRequest
            {
                SiteRootKey = root,
                Culture = "en-US",
                ParentDocumentKey = parentDoc,
                TargetDocumentTypeKey = childTypeKey,
                TargetPropertyTypeKey = propKey,
            });

        Assert.Equal(childTypeKey, scoped.TargetDocumentTypeKey);
        Assert.Contains(scoped.AllowedChildDocumentTypes, c => c.Key == childTypeKey);
        Assert.DoesNotContain(scoped.AllowedChildDocumentTypes, c => c.Alias == "blogPost");
        Assert.Single(scoped.AllowedComponents, c => c.Alias == "tile");
        Assert.Single(scoped.CompositionProperties);
    }

    private static ComponentIntelligenceService CreateScopedService(
        FakeWebsiteRootValidator? roots = null,
        FakeCultureCatalog? cultures = null,
        FakeKnowledgeContentValidator? contentScope = null,
        FakeAccessService? access = null,
        ISchemaDiscoveryService? schema = null,
        IContentService? content = null,
        IIdKeyMap? idKeys = null)
    {
        return new ComponentIntelligenceService(
            schema ?? new EmptySchemaDiscovery(),
            new ComponentIntelligenceCatalogueCache(),
            access ?? new FakeAccessService(),
            cultures ?? new FakeCultureCatalog(),
            roots ?? CreateDefaultRoots(),
            contentScope ?? new FakeKnowledgeContentValidator(),
            content ?? Unused.Create<IContentService>(),
            idKeys ?? Unused.Create<IIdKeyMap>(),
            new InMemoryBlockSettingsStore());
    }

    private static FakeWebsiteRootValidator CreateDefaultRoots()
    {
        FakeWebsiteRootValidator roots = new();
        roots.ValidRoots.Add(Guid.NewGuid());
        return roots;
    }

    private sealed class EmptySchemaDiscovery : ISchemaDiscoveryService
    {
        public Task<SchemaSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(MinimalSnapshot("fp-scoped-auth"));
    }

    private sealed class SnapshotSchemaDiscovery(SchemaSnapshot snapshot) : ISchemaDiscoveryService
    {
        public Task<SchemaSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(snapshot);
    }

    /// <summary>Dispatch proxy that fails if an unused dependency is accidentally invoked.</summary>
    private class Unused : DispatchProxy
    {
        public static T Create<T>() where T : class =>
            Create<T, Unused>() ?? throw new InvalidOperationException($"Unable to proxy {typeof(T).Name}.");

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException($"Unexpected call to {targetMethod?.DeclaringType?.Name}.{targetMethod?.Name} in scoped-auth unit test.");
    }

    /// <summary>Minimal content graph for parent → document-type eligibility tests.</summary>
    private static class ContentGraph
    {
        public static IIdKeyMap IdMap(Guid key, int id)
        {
            IdKeyMapProxy proxy = (IdKeyMapProxy)(object)(DispatchProxy.Create<IIdKeyMap, IdKeyMapProxy>()
                ?? throw new InvalidOperationException("Unable to proxy IIdKeyMap."));
            proxy.Key = key;
            proxy.Id = id;
            return (IIdKeyMap)(object)proxy;
        }

        public static IContentService Create(Guid parentKey, Guid contentTypeKey)
        {
            ContentServiceProxy proxy = (ContentServiceProxy)(object)(DispatchProxy.Create<IContentService, ContentServiceProxy>()
                ?? throw new InvalidOperationException("Unable to proxy IContentService."));
            proxy.ParentKey = parentKey;
            proxy.ContentTypeKey = contentTypeKey;
            return (IContentService)(object)proxy;
        }

        private class IdKeyMapProxy : DispatchProxy
        {
            public Guid Key { get; set; }
            public int Id { get; set; }

            protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            {
                if (targetMethod?.Name == nameof(IIdKeyMap.GetIdForKey)
                    && args is { Length: 2 }
                    && args[0] is Guid key
                    && key == Key)
                {
                    return Attempt<int>.Succeed(Id);
                }

                return Attempt<int>.Fail();
            }
        }

        private class ContentServiceProxy : DispatchProxy
        {
            public Guid ParentKey { get; set; }
            public Guid ContentTypeKey { get; set; }

            protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            {
                if (targetMethod?.Name == nameof(IContentService.GetById)
                    && args is { Length: 1 }
                    && args[0] is int)
                {
                    ContentProxy content = (ContentProxy)(object)(DispatchProxy.Create<IContent, ContentProxy>()
                        ?? throw new InvalidOperationException("Unable to proxy IContent."));
                    content.TypeKey = ContentTypeKey;
                    return (IContent)(object)content;
                }

                throw new InvalidOperationException($"Unexpected IContentService call {targetMethod?.Name}.");
            }
        }

        private class ContentProxy : DispatchProxy
        {
            public Guid TypeKey { get; set; }

            protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            {
                if (targetMethod?.Name == "get_ContentType")
                {
                    SimpleTypeProxy type = (SimpleTypeProxy)(object)(DispatchProxy.Create<ISimpleContentType, SimpleTypeProxy>()
                        ?? throw new InvalidOperationException("Unable to proxy ISimpleContentType."));
                    type.TypeKey = TypeKey;
                    return (ISimpleContentType)(object)type;
                }

                throw new InvalidOperationException($"Unexpected IContent call {targetMethod?.Name}.");
            }
        }

        private class SimpleTypeProxy : DispatchProxy
        {
            public Guid TypeKey { get; set; }

            protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            {
                if (targetMethod?.Name == "get_Key")
                    return TypeKey;

                throw new InvalidOperationException($"Unexpected ISimpleContentType call {targetMethod?.Name}.");
            }
        }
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

    private static PropertyCapability Prop(string alias, string kind, bool mandatory = false, string? editor = null) =>
        new()
        {
            Key = Guid.NewGuid(),
            Alias = alias,
            Name = alias,
            DataTypeKey = Guid.NewGuid(),
            PropertyEditorAlias = editor ?? kind switch
            {
                PropertyEditorKind.ShortText => "Umbraco.TextBox",
                PropertyEditorKind.ContentPicker => "Umbraco.ContentPicker",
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
