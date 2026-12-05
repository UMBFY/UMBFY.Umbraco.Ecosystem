using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public sealed class BusinessDiscoveryContextBundle
{
    public required IReadOnlyList<BusinessDiscoveryEvidenceBlock> EvidenceBlocks { get; init; }
    public required int TotalChars { get; init; }
}

public static class BusinessDiscoveryContextAssembler
{
    public const int MaxContextChars = 24_000;

    public static BusinessDiscoveryContextBundle Assemble(
        IReadOnlyList<KnowledgeSourceDto> sources,
        IReadOnlyList<KnowledgeItemDto> items,
        IReadOnlyDictionary<Guid, string> manualNotesBySourceId,
        BusinessDocument? business,
        BrandDocument? brand,
        IReadOnlyList<string> scopes,
        bool includeCurrentDocuments)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(manualNotesBySourceId);
        ArgumentNullException.ThrowIfNull(scopes);

        int remaining = MaxContextChars;
        var blocks = new List<BusinessDiscoveryEvidenceBlock>();
        var sourceById = sources.ToDictionary(s => s.Id);

        foreach (KnowledgeItemDto item in items.OrderBy(i => i.ExtractedUtc))
        {
            if (remaining <= 0)
                break;
            if (!sourceById.ContainsKey(item.SourceId))
                continue;
            if (string.Equals(item.ExtractionStatus, KnowledgeItemExtractionStatus.Failed, StringComparison.Ordinal))
                continue;

            string text = item.ExtractedText ?? string.Empty;
            if (text.Length == 0)
                continue;
            text = Truncate(text, Math.Min(remaining, 4_000));
            remaining -= text.Length;
            blocks.Add(new BusinessDiscoveryEvidenceBlock
            {
                SourceId = item.SourceId,
                ItemId = item.Id,
                Kind = "knowledge-item",
                Text = text,
            });
        }

        foreach (KeyValuePair<Guid, string> manual in manualNotesBySourceId)
        {
            if (remaining <= 0)
                break;
            if (!sourceById.TryGetValue(manual.Key, out KnowledgeSourceDto? source))
                continue;
            string text = Truncate(manual.Value, Math.Min(remaining, 2_000));
            if (text.Length == 0)
                continue;
            remaining -= text.Length;
            blocks.Add(new BusinessDiscoveryEvidenceBlock
            {
                SourceId = source.Id,
                ItemId = Guid.Empty,
                Kind = "manual-note",
                Text = text,
            });
        }

        if (includeCurrentDocuments && remaining > 0)
        {
            string snippet = BuildDocumentSnippet(business, brand, scopes, remaining);
            if (snippet.Length > 0)
            {
                remaining -= snippet.Length;
                blocks.Add(new BusinessDiscoveryEvidenceBlock
                {
                    SourceId = Guid.Empty,
                    ItemId = Guid.Empty,
                    Kind = "current-profile",
                    Text = snippet,
                });
            }
        }

        return new BusinessDiscoveryContextBundle
        {
            EvidenceBlocks = blocks,
            TotalChars = MaxContextChars - Math.Max(0, remaining),
        };
    }

    private static string BuildDocumentSnippet(
        BusinessDocument? business,
        BrandDocument? brand,
        IReadOnlyList<string> scopes,
        int maxChars)
    {
        IReadOnlySet<string> paths = BusinessDiscoveryFieldCatalog.FieldPathsForScopes(scopes);
        if (paths.Count == 0)
            return string.Empty;

        var payload = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (business is not null)
            payload["business"] = business;
        if (brand is not null)
            payload["brand"] = brand;

        string json = JsonSerializer.Serialize(payload);
        return Truncate(json, maxChars);
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];
}

public static class KnowledgeItemExtractionStatus
{
    public const string Failed = "Failed";
    public const string Truncated = "Truncated";
}