namespace UMBFY.Umbraco.ContentStudio.Generation;

/// <summary>
/// Loads the minimum authored content needed to build a generation plan and context. Implementations must not write
/// content and must honour exclusion rules before returning property values.
/// </summary>
public interface IGenerationContentReader
{
    Task<GenerationContentSnapshot?> GetAsync(
        Guid contentKey,
        string? culture,
        CancellationToken cancellationToken = default);
}

public sealed class GenerationContentSnapshot
{
    public required Guid ContentKey { get; init; }
    public required Guid ContentTypeKey { get; init; }

    /// <summary>The page's name, for people. Never sent to AI from here.</summary>
    public string? Name { get; init; }
    public required string ContentTypeAlias { get; init; }
    public required string ContentVersionId { get; init; }
    public DateTime? UpdateUtc { get; init; }
    public required bool IsExcluded { get; init; }
    public string? ExclusionReason { get; init; }
    /// <summary>
    /// True when the underlying document is published (culture-aware where Umbraco exposes it).
    /// Knowledge extraction defaults to published-only unless the job explicitly authorizes drafts.
    /// </summary>
    public bool IsPublished { get; init; } = true;
    public required IReadOnlyDictionary<string, string?> PropertyValues { get; init; }
}
