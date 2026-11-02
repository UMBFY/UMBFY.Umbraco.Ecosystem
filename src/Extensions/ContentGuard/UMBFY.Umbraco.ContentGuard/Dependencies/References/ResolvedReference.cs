using UMBFY.Umbraco.ContentGuard.Dependencies.Model;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

public sealed record ResolvedReference(
    Guid TargetKey,
    DependencyTargetKind TargetKind,
    DependencyType DependencyType,
    ReferenceCandidate Candidate);
