using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

/// <summary>
/// Bridges scan contexts to registry extraction + resolver verification.
/// Provider orchestration lives exclusively in <see cref="IContentGuardReferenceProviderRegistry"/>.
/// </summary>
public sealed class ContentGuardReferencePipeline : IContentGuardReferencePipeline
{
    private readonly IContentGuardReferenceProviderRegistry _registry;
    private readonly IContentGuardReferenceResolver _resolver;

    public ContentGuardReferencePipeline(
        IContentGuardReferenceProviderRegistry registry,
        IContentGuardReferenceResolver resolver)
    {
        _registry = registry;
        _resolver = resolver;
    }

    /// <summary>Diagnostics from the most recent exclusive/fallback extraction+resolve pass.</summary>
    public ReferenceExtractionDiagnostics? LastDiagnostics { get; private set; }

    public IReadOnlyList<ContentDependency>? TryExtractExclusive(PropertyScanContext context)
    {
        var propertyContext = PropertyReferenceContext.From(context);
        var extraction = _registry.ExtractExclusive(propertyContext);
        if (extraction.Diagnostics.HandlingMode != ReferenceProviderHandling.Complete)
        {
            LastDiagnostics = extraction.Diagnostics;
            return null;
        }

        return ResolveAll(propertyContext, extraction, context);
    }

    public IReadOnlyList<ContentDependency> ExtractFallback(PropertyScanContext context)
    {
        var propertyContext = PropertyReferenceContext.From(context);
        var extraction = _registry.ExtractFallback(propertyContext);
        return ResolveAll(propertyContext, extraction, context);
    }

    private List<ContentDependency> ResolveAll(
        PropertyReferenceContext propertyContext,
        ReferenceExtractionResult extraction,
        PropertyScanContext scanContext)
    {
        var deps = new List<ContentDependency>();
        var seen = new HashSet<(Guid, DependencyTargetKind, string)>();
        var resolved = 0;
        var rejected = 0;

        foreach (var candidate in extraction.Candidates)
        {
            var resolvedRef = _resolver.Resolve(candidate, propertyContext);
            if (resolvedRef is null)
            {
                rejected++;
                continue;
            }

            if (!seen.Add((resolvedRef.TargetKey, resolvedRef.TargetKind, candidate.Path)))
            {
                rejected++;
                continue;
            }

            resolved++;

            var path = scanContext.CurrentPath;
            if (!string.IsNullOrWhiteSpace(candidate.Path) && candidate.Path is not ("$" or ""))
                path = path.Append(new DependencyPathSegment(candidate.Path));

            deps.Add(new ContentDependency(
                new DependencySource(scanContext.ContentKey, scanContext.PropertyAlias, scanContext.Culture, scanContext.Segment),
                new DependencyTarget(resolvedRef.TargetKey, resolvedRef.TargetKind),
                resolvedRef.DependencyType,
                path,
                candidate.ProviderAlias));
        }

        LastDiagnostics = extraction.Diagnostics with
        {
            CandidatesResolved = resolved,
            CandidatesRejected = rejected,
        };

        return deps;
    }
}
