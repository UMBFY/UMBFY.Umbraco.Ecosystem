namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

public interface IContentGuardReferenceProviderRegistry
{
    IReadOnlyList<IContentGuardReferenceProvider> Providers { get; }
    ReferenceExtractionResult Extract(PropertyReferenceContext context);
}

public sealed class ReferenceExtractionResult
{
    public required IReadOnlyList<ReferenceCandidate> Candidates { get; init; }
    public required ReferenceExtractionDiagnostics Diagnostics { get; init; }
}
