namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

public sealed class ReferenceExtractionDiagnostics
{
    public string? PropertyEditorAlias { get; init; }
    public string? ProviderUsed { get; init; }
    public ReferenceProviderHandling HandlingMode { get; init; }
    public int CandidatesFound { get; init; }
    public int CandidatesResolved { get; init; }
    public int CandidatesRejected { get; init; }
    public int MalformedValues { get; init; }
    public int SkippedValues { get; init; }
    public bool SafetyLimitReached { get; init; }
}
