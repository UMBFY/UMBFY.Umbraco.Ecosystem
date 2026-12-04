using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
using UMBFY.Umbraco.ContentStudio.Semantics;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class SemanticImportAtomicityTests
{
    private static readonly Guid Actor = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid Site = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");

    private readonly ContentTypeProfile _article = HealthTestData.DocumentType(
        "article",
        HealthTestData.Property("seoTitle"),
        HealthTestData.Property("metaDescription", PropertyEditorKind.LongText));

    [Fact]
    public async Task ApplyImport_WritesNothing_WhenTheStoreFailsPartWay()
    {
        var store = new InMemorySemanticMappingStore { FailImportAfterRows = 2 };
        SemanticMappingService service = Service(store);

        SemanticMappingConcurrencyException ex = await Assert.ThrowsAsync<SemanticMappingConcurrencyException>(
            () => service.ApplyImportAsync(Document(), Actor));

        Assert.Contains("No rows were written", ex.Message, StringComparison.Ordinal);
        Assert.Empty(await store.ListMappingsAsync());
        Assert.Empty(await store.ListGuidanceAsync());
        Assert.Empty(store.AuditTrail);
    }

    [Fact]
    public async Task ApplyImport_WritesEveryAcceptedRow_WithImportAuditRows()
    {
        var store = new InMemorySemanticMappingStore();
        SemanticMappingService service = Service(store);

        SemanticImportApplyResult result = await service.ApplyImportAsync(Document(), Actor);

        Assert.Equal(2, result.CreatedMappings);
        Assert.Equal(1, result.CreatedGuidance);
        Assert.Empty(result.Issues);
        Assert.All(await store.ListMappingsAsync(), m => Assert.Equal(SemanticMappingSource.Imported, m.Source));
        Assert.Equal(2, store.AuditTrail.Count(a => a.Action == "import"));
        Assert.Equal(1, store.AuditTrail.Count(a => a.Action == "import-guidance"));
    }

    [Fact]
    public async Task PreviewAndApply_ReportDuplicateRowsInTheDocument_AsIssues()
    {
        var store = new InMemorySemanticMappingStore();
        SemanticMappingService service = Service(store);
        SemanticMappingExportDocument document = Document(duplicateFirstMapping: true);

        SemanticImportPreviewResult preview = await service.PreviewImportAsync(document);
        SemanticImportApplyResult applied = await service.ApplyImportAsync(document, Actor);

        Assert.Equal(1, preview.RejectedCount);
        Assert.Equal(preview.Issues, applied.Issues);
        Assert.Equal(2, applied.CreatedMappings);
        Assert.Equal(2, (await store.ListMappingsAsync()).Count);
    }

    [Fact]
    public async Task ApplyImport_ReportsRowsThatConflictWithExistingMappings_InsteadOfFailing()
    {
        var store = new InMemorySemanticMappingStore();
        SemanticMappingService service = Service(store);
        await service.ApplyImportAsync(Document(), Actor);

        SemanticImportApplyResult again = await service.ApplyImportAsync(Document(), Actor);

        Assert.Equal(0, again.CreatedMappings);
        Assert.Equal(0, again.CreatedGuidance);
        Assert.Equal(3, again.Issues.Count);
        Assert.Equal(2, (await store.ListMappingsAsync()).Count);
    }

    private SemanticMappingService Service(InMemorySemanticMappingStore store) =>
        new(store, new FixedSchema(_article), new SemanticPropertyResolver(store));

    private SemanticMappingExportDocument Document(bool duplicateFirstMapping = false)
    {
        SemanticMappingExportRow title = Row(SemanticRole.SeoTitle, "seoTitle");
        List<SemanticMappingExportRow> mappings = [title, Row(SemanticRole.SeoDescription, "metaDescription")];
        if (duplicateFirstMapping)
            mappings.Add(title);

        return new SemanticMappingExportDocument
        {
            SchemaVersion = SemanticMappingService.ExportSchemaVersion,
            ExportedUtc = DateTimeOffset.UtcNow,
            Mappings = mappings,
            Guidance =
            [
                new SemanticGuidanceExportRow
                {
                    SiteRootKey = Site,
                    ScopeKind = SemanticScopeKind.DocumentType,
                    ContentTypeKey = _article.Key,
                    ContentTypeAlias = _article.Alias,
                    Culture = string.Empty,
                    Role = SemanticRole.SeoTitle,
                    GuidanceText = "Lead with the product name.",
                },
            ],
        };
    }

    private SemanticMappingExportRow Row(string role, string propertyAlias) =>
        new()
        {
            SiteRootKey = Site,
            ScopeKind = SemanticScopeKind.DocumentType,
            ContentTypeKey = _article.Key,
            ContentTypeAlias = _article.Alias,
            Culture = string.Empty,
            Role = role,
            Disposition = SemanticMappingDisposition.Property,
            PropertyAlias = propertyAlias,
            Source = SemanticMappingSource.Explicit,
        };

    private sealed class FixedSchema(params ContentTypeProfile[] types) : ISchemaDiscoveryService
    {
        public Task<SchemaSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new SchemaSnapshot
            {
                Fingerprint = "fixed",
                GeneratedUtc = DateTimeOffset.UtcNow,
                DocumentTypes = types,
                Coverage = new CapabilityCoverage
                {
                    PropertyCount = types.Sum(t => t.Properties.Count),
                    SupportedCount = types.Sum(t => t.Properties.Count),
                    UnsupportedCount = 0,
                    UnknownCount = 0,
                },
            });
    }
}
