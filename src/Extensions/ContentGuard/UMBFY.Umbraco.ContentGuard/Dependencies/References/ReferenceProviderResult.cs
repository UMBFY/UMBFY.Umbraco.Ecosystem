namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

public sealed class ReferenceProviderResult
{
    private ReferenceProviderResult(ReferenceProviderHandling handling, IReadOnlyList<ReferenceCandidate> candidates)
    {
        Handling = handling;
        Candidates = candidates;
    }

    public ReferenceProviderHandling Handling { get; }
    public IReadOnlyList<ReferenceCandidate> Candidates { get; }

    public static ReferenceProviderResult NotHandled { get; } =
        new(ReferenceProviderHandling.NotHandled, Array.Empty<ReferenceCandidate>());

    public static ReferenceProviderResult Supplemental(IReadOnlyList<ReferenceCandidate> candidates) =>
        new(ReferenceProviderHandling.Supplemental, candidates);

    public static ReferenceProviderResult Complete(IReadOnlyList<ReferenceCandidate> candidates) =>
        new(ReferenceProviderHandling.Complete, candidates);
}
