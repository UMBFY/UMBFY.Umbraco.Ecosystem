namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

/// <summary>
/// Populated by the active registry extraction path and completed by the pipeline after resolve.
/// </summary>
/// <remarks>
/// Field ownership on the live scan path (<see cref="ContentGuardReferencePipeline.LastDiagnostics"/>):
/// <list type="bullet">
/// <item><description><see cref="PropertyEditorAlias"/> / <see cref="ProviderUsed"/> / <see cref="HandlingMode"/> / <see cref="CandidatesFound"/> — registry Extract*.</description></item>
/// <item><description><see cref="MalformedValues"/> — sum of provider-reported local malformations plus isolated unexpected provider exceptions.</description></item>
/// <item><description><see cref="SkippedValues"/> — registry candidate deduplication skips.</description></item>
/// <item><description><see cref="SafetyLimitReached"/> — any participating provider reported a walk/candidate ceiling.</description></item>
/// <item><description><see cref="CandidatesResolved"/> / <see cref="CandidatesRejected"/> — pipeline resolve pass.</description></item>
/// </list>
/// </remarks>
public sealed record ReferenceExtractionDiagnostics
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
