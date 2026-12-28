using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Inventory.Models;

namespace UMBFY.Umbraco.ContentStudio.Api.Models;

public sealed class ContentStudioOverviewResponse
{
    public required string PackageId { get; init; }

    public required string Name { get; init; }

    public required string Version { get; init; }

    public required string SchemaFingerprint { get; init; }

    public required int DocumentTypeCount { get; init; }

    public required int ElementTypeCount { get; init; }

    public required int BlockEditorCount { get; init; }

    public required int InventoryTotal { get; init; }

    public required bool InventoryTruncated { get; init; }

    public required CapabilityCoverage Coverage { get; init; }

    public required IReadOnlyList<string> Cultures { get; init; }

    public ContentHealthSummary? Health { get; init; }
}

public sealed class ContentStudioSchemaResponse
{
    public required string Fingerprint { get; init; }

    public required DateTimeOffset GeneratedUtc { get; init; }

    public required IReadOnlyList<string> Cultures { get; init; }

    public required IReadOnlyList<ContentTypeProfile> DocumentTypes { get; init; }

    public required IReadOnlyList<ContentTypeProfile> ElementTypes { get; init; }

    public required IReadOnlyList<BlockEditorProfile> BlockEditors { get; init; }

    public required CapabilityCoverage Coverage { get; init; }

    public static ContentStudioSchemaResponse From(SchemaSnapshot snapshot) => new()
    {
        Fingerprint = snapshot.Fingerprint,
        GeneratedUtc = snapshot.GeneratedUtc,
        Cultures = snapshot.Cultures,
        DocumentTypes = snapshot.DocumentTypes,
        ElementTypes = snapshot.ElementTypes,
        BlockEditors = snapshot.BlockEditors,
        Coverage = snapshot.Coverage,
    };
}

public sealed class ContentStudioInventoryResponse
{
    public required IReadOnlyList<ContentInventoryItem> Items { get; init; }

    public required int Total { get; init; }

    public required int Skip { get; init; }

    public required int Take { get; init; }

    public required bool Truncated { get; init; }

    public required int Scanned { get; init; }

    public static ContentStudioInventoryResponse From(ContentInventoryPage page) => new()
    {
        Items = page.Items,
        Total = page.Total,
        Skip = page.Skip,
        Take = page.Take,
        Truncated = page.Truncated,
        Scanned = page.Scanned,
    };
}
