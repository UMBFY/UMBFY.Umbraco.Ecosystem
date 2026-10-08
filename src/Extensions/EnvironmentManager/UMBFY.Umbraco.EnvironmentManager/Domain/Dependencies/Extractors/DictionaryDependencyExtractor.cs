using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies.Extractors;

public sealed class DictionaryDependencyExtractor : IDependencyExtractor
{
    public IReadOnlySet<SnapshotItemKind> SupportedKinds { get; } =
        new HashSet<SnapshotItemKind> { SnapshotItemKind.DictionaryItem };

    public IReadOnlyList<DependencyReference> Extract(SnapshotItem item)
    {
        if (item.Kind != SnapshotItemKind.DictionaryItem || string.IsNullOrWhiteSpace(item.ParentIdentity))
        {
            return Array.Empty<DependencyReference>();
        }

        return
        [
            new DependencyReference(
                item.StableKey,
                item.Kind,
                DependencyType.Parent,
                DependencyRequirement.Required,
                "parentIdentity",
                expectedTargetKind: SnapshotItemKind.DictionaryItem,
                targetStableKeyHint: item.ParentIdentity),
        ];
    }
}
