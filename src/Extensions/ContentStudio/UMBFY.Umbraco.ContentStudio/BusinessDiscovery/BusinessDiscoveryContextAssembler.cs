using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public sealed class BusinessDiscoveryContextBundle
{
    public required IReadOnlyList<BusinessDiscoveryEvidenceBlock> EvidenceBlocks { get; init; }
    public required int TotalChars { get; init; }
    public required IReadOnlySet<Guid> TransmittedSourceIds { get; init; }
    public required IReadOnlySet<Guid> TransmittedItemIds { get; init; }
    public required IReadOnlyDictionary<Guid, Guid> ItemToSourceMap { get; init; }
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
        var transmittedSourceIds = new HashSet<Guid>();
        var transmittedItemIds = new HashSet<Guid>();
        var itemToSource = new Dictionary<Guid, Guid>();

        foreach (KnowledgeItemDto item in items.OrderBy(i => i.ExtractedUtc))
        {
            if (remaining <= 0)
                break;
            if (!sourceById.ContainsKey(item.SourceId))
                continue;
            if (string.Equals(item.ExtractionStatus, KnowledgeItemExtractionStatus.Failed, StringComparison.Ordinal)
                || string.Equals(item.ExtractionStatus, KnowledgeItemExtractionStatus.Truncated, StringComparison.Ordinal))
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
            transmittedSourceIds.Add(item.SourceId);
            transmittedItemIds.Add(item.Id);
            itemToSource[item.Id] = item.SourceId;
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
            transmittedSourceIds.Add(source.Id);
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
            TransmittedSourceIds = transmittedSourceIds,
            TransmittedItemIds = transmittedItemIds,
            ItemToSourceMap = itemToSource,
        };
    }

    private static string BuildDocumentSnippet(
        BusinessDocument? business,
        BrandDocument? brand,
        IReadOnlyList<string> scopes,
        int maxChars)
    {
        if (business is null && brand is null)
            return string.Empty;

        IReadOnlySet<string> paths = BusinessDiscoveryFieldCatalog.FieldPathsForScopes(scopes);
        if (paths.Count == 0)
            return string.Empty;

        business ??= new BusinessDocument();
        brand ??= new BrandDocument();
        var lines = new List<string>(paths.Count);
        foreach (string path in paths.OrderBy(p => p, StringComparer.Ordinal))
        {
            if (!BusinessDiscoveryFieldPathApplier.TryGetCurrentValue(business, brand, path, out string? value))
                continue;
            if (string.IsNullOrWhiteSpace(value))
                continue;
            lines.Add($"{path}: {value}");
        }

        if (lines.Count == 0)
            return string.Empty;

        string text = string.Join('\n', lines);
        return Truncate(text, maxChars);
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];
}

public static class KnowledgeItemExtractionStatus
{
    public const string Failed = "Failed";
    public const string Truncated = "Truncated";
}