using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>
/// Extracts dependency references from sanitized snapshot items.
/// Must not call Umbraco, HTTP, or persistence.
/// </summary>
public interface IDependencyExtractor
{
    /// <summary>Kinds this extractor handles.</summary>
    IReadOnlySet<SnapshotItemKind> SupportedKinds { get; }

    IReadOnlyList<DependencyReference> Extract(SnapshotItem item);
}
