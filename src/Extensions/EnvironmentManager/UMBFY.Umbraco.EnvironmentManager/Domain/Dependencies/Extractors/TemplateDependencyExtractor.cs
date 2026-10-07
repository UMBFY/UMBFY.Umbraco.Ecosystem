using System.Text.Json;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies.Extractors;

public sealed class TemplateDependencyExtractor : IDependencyExtractor
{
    public IReadOnlySet<SnapshotItemKind> SupportedKinds { get; } =
        new HashSet<SnapshotItemKind> { SnapshotItemKind.Template };

    public IReadOnlyList<DependencyReference> Extract(SnapshotItem item)
    {
        if (item.Kind != SnapshotItemKind.Template)
        {
            return Array.Empty<DependencyReference>();
        }

        if (!SnapshotCanonicalReader.TryParse(item, out JsonElement root))
        {
            return Array.Empty<DependencyReference>();
        }

        string? masterAlias = SnapshotCanonicalReader.GetString(root, "masterTemplateAlias");
        if (string.IsNullOrWhiteSpace(masterAlias))
        {
            return Array.Empty<DependencyReference>();
        }

        return
        [
            new DependencyReference(
                item.StableKey,
                item.Kind,
                DependencyType.Parent,
                DependencyRequirement.Optional,
                "masterTemplateAlias",
                targetLogicalAlias: masterAlias,
                expectedTargetKind: SnapshotItemKind.Template),
        ];
    }
}
