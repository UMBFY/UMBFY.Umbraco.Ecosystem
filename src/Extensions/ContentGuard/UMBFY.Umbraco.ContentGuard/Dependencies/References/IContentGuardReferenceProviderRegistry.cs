namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

/// <summary>
/// Single authority for provider ordering, execution, isolation, Complete/Supplemental
/// handling, candidate deduplication, and extraction diagnostics.
/// </summary>
public interface IContentGuardReferenceProviderRegistry
{
    /// <summary>Ordered providers (diagnostic/inspection only). Do not invoke from callers.</summary>
    IReadOnlyList<IContentGuardReferenceProvider> Providers { get; }

    /// <summary>Full registry extraction across all eligible providers.</summary>
    ReferenceExtractionResult Extract(PropertyReferenceContext context);

    /// <summary>
    /// Runs only custom-priority providers (>= <see cref="ContentGuardReferencePriorities.Custom"/>).
    /// Returns a Complete result when a custom provider fully owns the property; otherwise NotHandled.
    /// </summary>
    ReferenceExtractionResult ExtractExclusive(PropertyReferenceContext context);

    /// <summary>
    /// Fallback extraction for unknown editors. Skips built-in scanner adapters
    /// (those remain executed by <c>DependencyEngine</c> for nested traversal).
    /// </summary>
    ReferenceExtractionResult ExtractFallback(PropertyReferenceContext context);
}

public sealed class ReferenceExtractionResult
{
    public required IReadOnlyList<ReferenceCandidate> Candidates { get; init; }
    public required ReferenceExtractionDiagnostics Diagnostics { get; init; }
}
