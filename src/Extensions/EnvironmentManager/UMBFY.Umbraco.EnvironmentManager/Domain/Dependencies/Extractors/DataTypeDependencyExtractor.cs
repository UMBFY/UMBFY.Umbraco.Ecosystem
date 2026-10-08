using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies.Extractors;

/// <summary>
/// V1 DataType extractor: does not scan arbitrary configuration JSON for GUID-looking values.
/// Known editor-specific configuration references can be added as explicit extractors later.
/// </summary>
public sealed class DataTypeDependencyExtractor : IDependencyExtractor
{
    public IReadOnlySet<SnapshotItemKind> SupportedKinds { get; } =
        new HashSet<SnapshotItemKind> { SnapshotItemKind.DataType };

    public IReadOnlyList<DependencyReference> Extract(SnapshotItem item)
    {
        // No deterministic outbound entity references without editor-specific knowledge.
        return Array.Empty<DependencyReference>();
    }
}
