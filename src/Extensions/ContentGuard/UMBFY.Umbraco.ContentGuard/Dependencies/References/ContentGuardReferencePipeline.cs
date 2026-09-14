using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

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

    public IReadOnlyList<ContentDependency>? TryExtractExclusive(PropertyScanContext context)
    {
        var propertyContext = PropertyReferenceContext.From(context);
        foreach (var provider in _registry.Providers.Where(p => p.Priority >= ContentGuardReferencePriorities.Custom))
        {
            if (!provider.CanHandle(propertyContext))
                continue;

            var result = provider.Extract(propertyContext);
            if (result.Handling != ReferenceProviderHandling.Complete)
                continue;

            return ResolveAll(propertyContext, result.Candidates, context);
        }

        return null;
    }

    public IReadOnlyList<ContentDependency> ExtractFallback(PropertyScanContext context)
    {
        var propertyContext = PropertyReferenceContext.From(context);
        var collected = new List<ReferenceCandidate>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var provider in _registry.Providers)
        {
            // Built-in scanner adapters are executed by DependencyEngine directly.
            if (provider.Priority == ContentGuardReferencePriorities.BuiltIn)
                continue;

            if (!provider.CanHandle(propertyContext))
                continue;

            var result = provider.Extract(propertyContext);
            if (result.Handling == ReferenceProviderHandling.NotHandled)
                continue;

            foreach (var candidate in result.Candidates)
            {
                var key = $"{candidate.IdentityKind}|{candidate.RawIdentity}|{candidate.TargetHint}|{candidate.Path}";
                if (seen.Add(key))
                    collected.Add(candidate);
            }

            if (result.Handling == ReferenceProviderHandling.Complete)
                break;
        }

        return ResolveAll(propertyContext, collected, context);
    }

    private List<ContentDependency> ResolveAll(
        PropertyReferenceContext propertyContext,
        IReadOnlyList<ReferenceCandidate> candidates,
        PropertyScanContext scanContext)
    {
        var deps = new List<ContentDependency>();
        var seen = new HashSet<(Guid, DependencyTargetKind, string)>();

        foreach (var candidate in candidates)
        {
            var resolved = _resolver.Resolve(candidate, propertyContext);
            if (resolved is null)
                continue;

            if (!seen.Add((resolved.TargetKey, resolved.TargetKind, candidate.Path)))
                continue;

            var path = scanContext.CurrentPath;
            if (!string.IsNullOrWhiteSpace(candidate.Path) && candidate.Path is not ("$" or ""))
                path = path.Append(new DependencyPathSegment(candidate.Path));

            deps.Add(new ContentDependency(
                new DependencySource(scanContext.ContentKey, scanContext.PropertyAlias, scanContext.Culture, scanContext.Segment),
                new DependencyTarget(resolved.TargetKey, resolved.TargetKind),
                resolved.DependencyType,
                path,
                candidate.ProviderAlias));
        }

        return deps;
    }
}
