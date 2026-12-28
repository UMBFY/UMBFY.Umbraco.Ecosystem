using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
using UMBFY.Umbraco.ContentStudio.Semantics;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>PR A: representative custom-site fixtures (no Starter Kit dependency).</summary>
public sealed class RepresentativeWebsiteFixtureTests
{
    private static readonly string[] StarterKitForbidden =
    [
        "umbHomePage",
        "umbTextPage",
        "umbBlogPost",
        "umbContactPage",
        "starterKit",
        "UMBFY.Umbraco.StarterKit",
    ];

    [Fact]
    public void Schema_CoversRequiredPageShapes_WithoutStarterKitAliases()
    {
        IReadOnlyList<ContentTypeProfile> types = RepresentativeWebsiteFixture.LoadDocumentTypes();
        string[] aliases = types.Select(t => t.Alias).ToArray();

        Assert.Contains("umbfySvcHome", aliases);
        Assert.Contains("umbfySvcListing", aliases);
        Assert.Contains("umbfySvcDetail", aliases);
        Assert.Contains("umbfySvcArticle", aliases);
        Assert.Contains("umbfySvcContact", aliases);
        Assert.Contains(types, t => t.IsElement && t.Alias == "umbfySvcCard");

        ContentTypeProfile home = types.Single(t => t.Alias == "umbfySvcHome");
        Assert.Contains(home.Properties, p => p.Kind == PropertyEditorKind.RichText && p.Alias == "mainBody");
        Assert.Contains(home.Properties, p => p.Kind == PropertyEditorKind.BlockGrid);
        Assert.Contains(home.Properties, p => !p.Supported && p.Alias == "legacyWidget");

        string serialized = JsonSerializer.Serialize(types);
        foreach (string forbidden in StarterKitForbidden)
            Assert.DoesNotContain(forbidden, serialized, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MappingExport_IncludesGenerationReadyRoles_AndExplicitNoneForCanonical()
    {
        SemanticMappingExportDocument export = RepresentativeWebsiteFixture.LoadMappingExport();
        Assert.Equal(SemanticMappingService.ExportSchemaVersion, export.SchemaVersion);
        Assert.Equal(RepresentativeWebsiteFixture.SiteRootKey, export.Mappings[0].SiteRootKey);

        foreach (string role in RepresentativeWebsiteFixture.GenerationReadyRoles)
            Assert.Contains(export.Mappings, m => m.Role == role && m.Disposition == SemanticMappingDisposition.Property);

        Assert.Contains(
            export.Mappings,
            m => m.Role == SemanticRole.CanonicalUrl && m.Disposition == SemanticMappingDisposition.None);

        Assert.NotEmpty(export.Guidance);
        Assert.All(export.Guidance, g => Assert.False(string.IsNullOrWhiteSpace(g.GuidanceText)));
    }

    [Fact]
    public async Task MappingImport_AppliesAgainstFixtureSchema_AndResolvesCultureSpecificRoles()
    {
        IReadOnlyList<ContentTypeProfile> types = RepresentativeWebsiteFixture.LoadDocumentTypes();
        var store = new InMemorySemanticMappingStore();
        var service = new SemanticMappingService(store, new FixedSchema(types.ToArray()), new SemanticPropertyResolver(store));

        SemanticMappingExportDocument export = RepresentativeWebsiteFixture.LoadMappingExport();
        SemanticImportPreviewResult preview = await service.PreviewImportAsync(export, CancellationToken.None);
        Assert.Empty(preview.Issues);
        Assert.True(preview.AcceptedCount > 0);

        SemanticImportApplyResult applied = await service.ApplyImportAsync(export, AiTestContext.Actor, CancellationToken.None);
        Assert.Empty(applied.Issues);
        Assert.True(applied.CreatedMappings > 0);

        ContentTypeProfile detail = types.Single(t => t.Alias == "umbfySvcDetail");
        var resolver = new SemanticPropertyResolver(store);
        SemanticPropertyMapping enHeading = resolver.Resolve(
            detail, SemanticRole.PageHeading, RepresentativeWebsiteFixture.SiteRootKey, "en");
        SemanticPropertyMapping daHeading = resolver.Resolve(
            detail, SemanticRole.PageHeading, RepresentativeWebsiteFixture.SiteRootKey, "da");

        Assert.Equal(SemanticMappingConfidence.Explicit, enHeading.Confidence);
        Assert.Equal("pageTitle", enHeading.PropertyAlias);
        Assert.Equal("pageTitle", daHeading.PropertyAlias);
    }

    [Fact]
    public void PageValues_CoverEnglishAndDanish_WithoutSecretsOrProductionHosts()
    {
        RepresentativeWebsiteFixture.PageValuesFile en = RepresentativeWebsiteFixture.LoadPageValues("en");
        RepresentativeWebsiteFixture.PageValuesFile da = RepresentativeWebsiteFixture.LoadPageValues("da");

        Assert.Equal("en", en.Culture);
        Assert.Equal("da", da.Culture);
        Assert.Contains(en.Pages, p => p.DocumentTypeAlias == "umbfySvcHome");
        Assert.Contains(en.Pages, p => p.DocumentTypeAlias == "umbfySvcArticle");
        Assert.Contains(da.Pages, p => p.DocumentTypeAlias == "umbfySvcDetail");

        string blob = JsonSerializer.Serialize(new { en, da });
        Assert.DoesNotContain("sk-", blob, StringComparison.Ordinal);
        Assert.DoesNotContain("api.openai.com", blob, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("v18.umbfy.com", blob, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password", blob, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void InitialGenerationScope_SkipsLinksMediaAndBlockGridWriting()
    {
        IReadOnlyList<ContentTypeProfile> types = RepresentativeWebsiteFixture.LoadDocumentTypes();
        ContentTypeProfile home = types.Single(t => t.Alias == "umbfySvcHome");

        string[] supportedTextKinds =
        [
            PropertyEditorKind.ShortText,
            PropertyEditorKind.LongText,
            PropertyEditorKind.RichText,
        ];

        Assert.Contains(home.Properties, p => supportedTextKinds.Contains(p.Kind) && p.Supported);
        Assert.Contains(home.Properties, p => p.Kind == PropertyEditorKind.BlockGrid);
        Assert.All(RepresentativeWebsiteFixture.InitialSkippedRoles, role => Assert.Contains(role, SemanticRole.All));
    }

    private sealed class FixedSchema(params ContentTypeProfile[] types) : ISchemaDiscoveryService
    {
        public Task<SchemaSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
        {
            ContentTypeProfile[] documents = types.Where(t => !t.IsElement).ToArray();
            ContentTypeProfile[] elements = types.Where(t => t.IsElement).ToArray();
            return Task.FromResult(new SchemaSnapshot
            {
                Fingerprint = "fixture-representative-website-v1",
                GeneratedUtc = DateTimeOffset.UtcNow,
                DocumentTypes = documents,
                ElementTypes = elements,
                Cultures = ["en", "da"],
                Coverage = new CapabilityCoverage
                {
                    PropertyCount = types.Sum(t => t.Properties.Count),
                    SupportedCount = types.Sum(t => t.Properties.Count(p => p.Supported)),
                    UnsupportedCount = types.Sum(t => t.Properties.Count(p => !p.Supported)),
                    UnknownCount = 0,
                },
            });
        }
    }
}
