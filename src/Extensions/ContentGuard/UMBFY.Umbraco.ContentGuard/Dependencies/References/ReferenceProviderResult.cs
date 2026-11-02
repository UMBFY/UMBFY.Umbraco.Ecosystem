namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

public sealed class ReferenceProviderResult
{
    private ReferenceProviderResult(
        ReferenceProviderHandling handling,
        IReadOnlyList<ReferenceCandidate> candidates,
        int malformedValues = 0,
        bool safetyLimitReached = false)
    {
        Handling = handling;
        Candidates = candidates;
        MalformedValues = malformedValues;
        SafetyLimitReached = safetyLimitReached;
    }

    public ReferenceProviderHandling Handling { get; }
    public IReadOnlyList<ReferenceCandidate> Candidates { get; }

    /// <summary>Local parse/malformation counts from this provider (expected CMS junk, not unexpected exceptions).</summary>
    public int MalformedValues { get; }

    /// <summary>True when this provider hit a configured walk/candidate safety ceiling.</summary>
    public bool SafetyLimitReached { get; }

    public static ReferenceProviderResult NotHandled { get; } =
        new(ReferenceProviderHandling.NotHandled, Array.Empty<ReferenceCandidate>());

    public static ReferenceProviderResult Supplemental(
        IReadOnlyList<ReferenceCandidate> candidates,
        int malformedValues = 0,
        bool safetyLimitReached = false) =>
        new(ReferenceProviderHandling.Supplemental, candidates, malformedValues, safetyLimitReached);

    public static ReferenceProviderResult Complete(
        IReadOnlyList<ReferenceCandidate> candidates,
        int malformedValues = 0,
        bool safetyLimitReached = false) =>
        new(ReferenceProviderHandling.Complete, candidates, malformedValues, safetyLimitReached);
}
