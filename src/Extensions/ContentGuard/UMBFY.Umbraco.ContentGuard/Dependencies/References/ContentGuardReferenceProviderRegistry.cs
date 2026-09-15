using Microsoft.Extensions.Logging;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

/// <summary>
/// Authoritative provider orchestration. Callers must not re-implement provider loops.
/// </summary>
/// <remarks>
/// Provider exception isolation: unexpected exceptions from a single provider are logged and
/// counted as malformed, then skipped so one third-party provider cannot abort an entire rebuild.
/// First-party providers must still handle expected CMS malformations (JsonException, wrong
/// JsonValueKind, null, bad GUIDs/UDIs) locally — this boundary is not a substitute for that.
/// </remarks>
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

    public ReferenceExtractionResult Extract(PropertyReferenceContext context) =>
        ExtractCore(context, minPriority: null, maxPriority: null, skipBuiltIn: false, requireComplete: false);

    public ReferenceExtractionResult ExtractExclusive(PropertyReferenceContext context) =>
        ExtractCore(
            context,
            minPriority: ContentGuardReferencePriorities.Custom,
            maxPriority: null,
            skipBuiltIn: false,
            requireComplete: true);

    public ReferenceExtractionResult ExtractFallback(PropertyReferenceContext context) =>
        ExtractCore(context, minPriority: null, maxPriority: null, skipBuiltIn: true, requireComplete: false);

    private ReferenceExtractionResult ExtractCore(
        PropertyReferenceContext context,
        int? minPriority,
        int? maxPriority,
        bool skipBuiltIn,
        bool requireComplete)
    {
        var collected = new List<ReferenceCandidate>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var handling = ReferenceProviderHandling.NotHandled;
        string? providerUsed = null;
        var malformed = 0;
        var skipped = 0;
        var safetyLimitReached = false;
        var sawComplete = false;

        foreach (var provider in _providers)
        {
            if (minPriority is int min && provider.Priority < min)
                continue;
            if (maxPriority is int max && provider.Priority > max)
                continue;
            if (skipBuiltIn && provider.Priority == ContentGuardReferencePriorities.BuiltIn)
                continue;

            if (!provider.CanHandle(context))
                continue;

            ReferenceProviderResult result;
            try
            {
                result = provider.Extract(context);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
            {
                // Outer extension isolation only — see type remarks.
                _logger.LogWarning(
                    ex,
                    "Content Guard reference provider {ProviderAlias} failed on property {PropertyAlias} (editor {PropertyEditorAlias})",
                    provider.Alias,
                    context.PropertyAlias,
                    context.PropertyEditorAlias);
                malformed++;
                continue;
            }

            if (result.Handling == ReferenceProviderHandling.NotHandled)
                continue;

            providerUsed ??= provider.Alias;
            handling = result.Handling;
            malformed += result.MalformedValues;
            if (result.SafetyLimitReached)
                safetyLimitReached = true;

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
            {
                sawComplete = true;
                break;
            }
        }

        if (requireComplete && !sawComplete)
        {
            return new ReferenceExtractionResult
            {
                Candidates = Array.Empty<ReferenceCandidate>(),
                Diagnostics = new ReferenceExtractionDiagnostics
                {
                    PropertyEditorAlias = context.PropertyEditorAlias,
                    ProviderUsed = null,
                    HandlingMode = ReferenceProviderHandling.NotHandled,
                    CandidatesFound = 0,
                    MalformedValues = malformed,
                    SkippedValues = skipped,
                    SafetyLimitReached = safetyLimitReached,
                },
            };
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
                SafetyLimitReached = safetyLimitReached,
            },
        };
    }
}
