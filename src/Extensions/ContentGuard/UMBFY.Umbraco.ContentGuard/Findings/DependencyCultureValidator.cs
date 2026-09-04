using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.WhereUsed;

namespace UMBFY.Umbraco.ContentGuard.Findings;

public enum CultureDependencyState
{
    NotApplicable = 0,
    ValidExact = 1,
    ValidViaFallback = 2,
    TargetCultureMissing = 3,
    TargetCultureUnpublished = 4,
    CultureFallbackUnavailable = 5,
    CultureStateUnresolvable = 6,
}

public sealed record DependencyCultureValidationResult(
    CultureDependencyState State,
    ContentGuardFindingCode? FindingCode,
    string? EffectiveCulture,
    string? EdgeCulture,
    string? EdgeSegment);

public interface IDependencyCultureValidator
{
    DependencyCultureValidationResult Validate(
        IndexedDependencyEdge edge,
        WhereUsedSourceMetadata? targetMetadata,
        IReadOnlyDictionary<string, string?> languageFallbackByIsoCode,
        bool respectLanguageFallback);
}

/// <summary>
/// Exact-match culture validation with optional Umbraco language FallbackIsoCode chain.
/// Does not scan content repositories; consumes pre-resolved target culture sets.
/// </summary>
public sealed class DependencyCultureValidator : IDependencyCultureValidator
{
    public DependencyCultureValidationResult Validate(
        IndexedDependencyEdge edge,
        WhereUsedSourceMetadata? targetMetadata,
        IReadOnlyDictionary<string, string?> languageFallbackByIsoCode,
        bool respectLanguageFallback)
    {
        var edgeCulture = string.IsNullOrWhiteSpace(edge.Culture) ? null : edge.Culture;
        var edgeSegment = edge.Segment;

        // Invariant edge / property: no culture-specific integrity requirement.
        if (edgeCulture is null)
        {
            return new(
                CultureDependencyState.NotApplicable,
                null,
                EffectiveCulture: null,
                edgeCulture,
                edgeSegment);
        }

        if (edge.TargetKind == DependencyTargetKind.Media
            || targetMetadata?.Kind == WhereUsedSourceKind.Media)
        {
            return new(
                CultureDependencyState.NotApplicable,
                null,
                null,
                edgeCulture,
                edgeSegment);
        }

        if (!DependencyFindingEvaluator.RequiresPublishedContentTarget(edge.DependencyType))
        {
            return new(
                CultureDependencyState.NotApplicable,
                null,
                null,
                edgeCulture,
                edgeSegment);
        }

        if (targetMetadata is null
            || targetMetadata.State is WhereUsedSourceState.Missing or WhereUsedSourceState.Trashed)
        {
            // Base finding evaluator owns missing/trashed classification.
            return new(
                CultureDependencyState.NotApplicable,
                null,
                null,
                edgeCulture,
                edgeSegment);
        }

        // Invariant target content type: overall published/draft already handled by base rules.
        if (!targetMetadata.VariesByCulture)
        {
            return new(
                CultureDependencyState.NotApplicable,
                null,
                EffectiveCulture: null,
                edgeCulture,
                edgeSegment);
        }

        var published = targetMetadata.PublishedCultures;
        var available = targetMetadata.AvailableCultures;

        if (published is null || available is null)
        {
            return new(
                CultureDependencyState.CultureStateUnresolvable,
                ContentGuardFindingCode.CultureStateUnresolvable,
                null,
                edgeCulture,
                edgeSegment);
        }

        if (ContainsCulture(published, edgeCulture))
        {
            return new(
                CultureDependencyState.ValidExact,
                null,
                edgeCulture,
                edgeCulture,
                edgeSegment);
        }

        if (ContainsCulture(available, edgeCulture))
        {
            // Variant exists but is not published — do not silently fall back past an unpublished variant.
            return new(
                CultureDependencyState.TargetCultureUnpublished,
                ContentGuardFindingCode.TargetCultureUnpublished,
                null,
                edgeCulture,
                edgeSegment);
        }

        if (respectLanguageFallback
            && languageFallbackByIsoCode.TryGetValue(edgeCulture, out var configuredFallback)
            && !string.IsNullOrWhiteSpace(configuredFallback))
        {
            var fallbackResult = TryResolveFallback(
                edgeCulture,
                published,
                available,
                languageFallbackByIsoCode);
            if (fallbackResult is not null)
                return fallbackResult with { EdgeCulture = edgeCulture, EdgeSegment = edgeSegment };
        }

        return new(
            CultureDependencyState.TargetCultureMissing,
            ContentGuardFindingCode.TargetCultureMissing,
            null,
            edgeCulture,
            edgeSegment);
    }

    private static DependencyCultureValidationResult? TryResolveFallback(
        string edgeCulture,
        IReadOnlySet<string> published,
        IReadOnlySet<string> available,
        IReadOnlyDictionary<string, string?> languageFallbackByIsoCode)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { edgeCulture };
        var current = edgeCulture;

        while (true)
        {
            if (!languageFallbackByIsoCode.TryGetValue(current, out var fallback)
                || string.IsNullOrWhiteSpace(fallback))
            {
                return new(
                    CultureDependencyState.CultureFallbackUnavailable,
                    ContentGuardFindingCode.CultureFallbackUnavailable,
                    EffectiveCulture: null,
                    edgeCulture,
                    EdgeSegment: null);
            }

            if (!seen.Add(fallback))
            {
                // Cyclic FallbackIsoCode configuration — fail safe.
                return new(
                    CultureDependencyState.CultureFallbackUnavailable,
                    ContentGuardFindingCode.CultureFallbackUnavailable,
                    null,
                    edgeCulture,
                    null);
            }

            if (ContainsCulture(published, fallback))
            {
                return new(
                    CultureDependencyState.ValidViaFallback,
                    null,
                    EffectiveCulture: fallback,
                    edgeCulture,
                    null);
            }

            if (ContainsCulture(available, fallback))
            {
                return new(
                    CultureDependencyState.CultureFallbackUnavailable,
                    ContentGuardFindingCode.CultureFallbackUnavailable,
                    EffectiveCulture: fallback,
                    edgeCulture,
                    null);
            }

            current = fallback;
        }
    }

    private static bool ContainsCulture(IReadOnlySet<string> cultures, string culture) =>
        cultures.Contains(culture)
        || cultures.Any(c => string.Equals(c, culture, StringComparison.OrdinalIgnoreCase));
}
