namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

/// <summary>Discovered identity awaiting resolver verification before indexing.</summary>
public sealed record ReferenceCandidate(
    string RawIdentity,
    ReferenceIdentityKind IdentityKind,
    ReferenceTargetHint TargetHint,
    string Path,
    ReferenceConfidence Confidence,
    string ProviderAlias,
    Guid? KnownTargetKey = null,
    ReferenceTargetHint? KnownTargetKind = null);
