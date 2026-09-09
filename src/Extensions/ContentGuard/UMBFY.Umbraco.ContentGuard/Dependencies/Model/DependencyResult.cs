using System.Collections.Immutable;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Model;

public sealed class DependencyResult
{
    public DependencyResult(
        Guid contentKey,
        ImmutableArray<ContentDependency> dependencies,
        ImmutableArray<ScannerDiagnostic> diagnostics,
        bool truncated)
    {
        ContentKey = contentKey;
        Dependencies = dependencies;
        Diagnostics = diagnostics;
        Truncated = truncated;
    }

    public Guid ContentKey { get; }

    public ImmutableArray<ContentDependency> Dependencies { get; }

    public ImmutableArray<ScannerDiagnostic> Diagnostics { get; }

    public bool Truncated { get; }
}
