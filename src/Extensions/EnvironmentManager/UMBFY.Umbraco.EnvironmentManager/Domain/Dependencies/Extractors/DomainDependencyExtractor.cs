using System.Text.Json;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies.Extractors;

public sealed class DomainDependencyExtractor : IDependencyExtractor
{
    public IReadOnlySet<SnapshotItemKind> SupportedKinds { get; } =
        new HashSet<SnapshotItemKind> { SnapshotItemKind.Domain };

    public IReadOnlyList<DependencyReference> Extract(SnapshotItem item)
    {
        if (item.Kind != SnapshotItemKind.Domain)
        {
            return Array.Empty<DependencyReference>();
        }

        if (!SnapshotCanonicalReader.TryParse(item, out JsonElement root))
        {
            return Array.Empty<DependencyReference>();
        }

        string? languageIso = SnapshotCanonicalReader.GetString(root, "languageIsoCode");
        if (string.IsNullOrWhiteSpace(languageIso))
        {
            return Array.Empty<DependencyReference>();
        }

        return
        [
            new DependencyReference(
                item.StableKey,
                item.Kind,
                DependencyType.Language,
                DependencyRequirement.Required,
                "languageIsoCode",
                targetLogicalAlias: languageIso,
                expectedTargetKind: SnapshotItemKind.Language),
        ];
    }
}
