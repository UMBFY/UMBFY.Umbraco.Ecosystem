using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.Knowledge;

/// <summary>
/// Deterministic property-value → plain-text knowledge fragments. Unknown editors are skipped, never guessed.
/// </summary>
public interface IKnowledgePropertyExtractor
{
    /// <summary>Editor kinds this extractor handles (e.g. <see cref="PropertyEditorKind.ShortText"/>).</summary>
    IReadOnlySet<string> SupportedKinds { get; }

    IReadOnlyList<KnowledgeExtractedFragment> Extract(KnowledgePropertyExtractionContext context);
}

public sealed class KnowledgePropertyExtractionContext
{
    public required Guid ContentKey { get; init; }
    public required Guid ContentTypeKey { get; init; }
    public required string PropertyAlias { get; init; }
    public required string EditorKind { get; init; }
    public required string? RawValue { get; init; }
    public required string Culture { get; init; }

    /// <summary>
    /// Optional segment for extraction isolation. Null/empty means the default (unsegmented) value only.
    /// </summary>
    public string? Segment { get; init; }

    public required string SourceRevision { get; init; }
    public required string? SemanticRole { get; init; }
    public required int MaxTextLength { get; init; }
    public required int MaxBlockNestingDepth { get; init; }
    public required int MaxBlockItemsPerProperty { get; init; }

    /// <summary>
    /// Resolves nested element-type property kinds for block extraction.
    /// Returns null when the element type or property is unknown.
    /// </summary>
    public required Func<Guid, string, PropertyCapability?> ResolveElementProperty { get; init; }
}

public sealed class KnowledgeExtractedFragment
{
    public required string PropertyAlias { get; init; }
    public Guid BlockElementKey { get; init; }
    public string? SemanticRole { get; init; }
    public required string Text { get; init; }
    public required string Status { get; init; }
    public string? SkipReason { get; init; }
}

/// <summary>Routes a property value to the matching extractor; unsupported kinds report skipped.</summary>
public interface IKnowledgePropertyExtractionRouter
{
    IReadOnlyList<KnowledgeExtractedFragment> Extract(KnowledgePropertyExtractionContext context);
}

public sealed class KnowledgePropertyExtractionRouter : IKnowledgePropertyExtractionRouter
{
    private readonly Dictionary<string, IKnowledgePropertyExtractor> _byKind;

    public KnowledgePropertyExtractionRouter(IEnumerable<IKnowledgePropertyExtractor> extractors)
    {
        ArgumentNullException.ThrowIfNull(extractors);
        _byKind = new Dictionary<string, IKnowledgePropertyExtractor>(StringComparer.Ordinal);
        foreach (IKnowledgePropertyExtractor extractor in extractors)
        {
            foreach (string kind in extractor.SupportedKinds)
                _byKind[kind] = extractor;
        }
    }

    public IReadOnlyList<KnowledgeExtractedFragment> Extract(KnowledgePropertyExtractionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_byKind.TryGetValue(context.EditorKind, out IKnowledgePropertyExtractor? extractor))
            return extractor.Extract(context);

        return
        [
            new KnowledgeExtractedFragment
            {
                PropertyAlias = context.PropertyAlias,
                SemanticRole = context.SemanticRole,
                Text = string.Empty,
                Status = KnowledgeItemExtractionStatus.SkippedUnsupported,
                SkipReason = $"Editor kind '{context.EditorKind}' is not supported for knowledge extraction.",
            },
        ];
    }
}
