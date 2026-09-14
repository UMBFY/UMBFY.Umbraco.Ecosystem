using Microsoft.Extensions.Logging;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

public sealed class ContentGuardReferenceProviderRegistry : IContentGuardReferenceProviderRegistry
{
    private readonly IReadOnlyList<IContentGuardReferenceProvider> _providers;
    private readonly ILogger<ContentGuardReferenceProviderRegistry> _logger;

    public ContentGuardReferenceProviderRegistry(
        IEnumerable<IContentGuardReferenceProvider> providers,
        ILogger<ContentGuardReferenceProviderRegistry> logger)
    {
        _providers = providers
            .OrderByDescending(p => p.Priority)
            .ThenBy(p => p.Alias, StringComparer.Ordinal)
            .ToList();
        _logger = logger;
    }

    public IReadOnlyList<IContentGuardReferenceProvider> Providers => _providers;

    public ReferenceExtractionResult Extract(PropertyReferenceContext context)
    {
        var collected = new List<ReferenceCandidate>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var handling = ReferenceProviderHandling.NotHandled;
        string? providerUsed = null;
        var malformed = 0;
        var skipped = 0;

        foreach (var provider in _providers)
        {
            if (!provider.CanHandle(context))
                continue;

            ReferenceProviderResult result;
            try
            {
                result = provider.Extract(context);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
            {
                _logger.LogWarning(
                    ex,
                    "Content Guard reference provider {ProviderAlias} failed on property {PropertyAlias}",
                    provider.Alias,
                    context.PropertyAlias);
                malformed++;
                continue;
            }

            if (result.Handling == ReferenceProviderHandling.NotHandled)
                continue;

            providerUsed ??= provider.Alias;
            handling = result.Handling;

            foreach (var candidate in result.Candidates)
            {
                var key = string.Join('|',
                    candidate.IdentityKind,
                    candidate.RawIdentity,
                    candidate.TargetHint,
                    candidate.Path,
                    context.Culture ?? "",
                    context.Segment ?? "");
                if (!seen.Add(key))
                {
                    skipped++;
                    continue;
                }

                collected.Add(candidate);
            }

            if (result.Handling == ReferenceProviderHandling.Complete)
                break;
        }

        return new ReferenceExtractionResult
        {
            Candidates = collected,
            Diagnostics = new ReferenceExtractionDiagnostics
            {
                PropertyEditorAlias = context.PropertyEditorAlias,
                ProviderUsed = providerUsed,
                HandlingMode = handling,
                CandidatesFound = collected.Count,
                MalformedValues = malformed,
                SkippedValues = skipped,
            },
        };
    }
}
