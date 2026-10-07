using System.Text.Json;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies.Extractors;

public sealed class LanguageDependencyExtractor : IDependencyExtractor
{
    public IReadOnlySet<SnapshotItemKind> SupportedKinds { get; } =
        new HashSet<SnapshotItemKind> { SnapshotItemKind.Language };

    public IReadOnlyList<DependencyReference> Extract(SnapshotItem item)
    {
        if (item.Kind != SnapshotItemKind.Language)
        {
            return Array.Empty<DependencyReference>();
        }

        if (!SnapshotCanonicalReader.TryParse(item, out JsonElement root))
        {
            return Array.Empty<DependencyReference>();
        }

        string? fallback = SnapshotCanonicalReader.GetString(root, "fallbackIsoCode");
        if (string.IsNullOrWhiteSpace(fallback))
        {
            return Array.Empty<DependencyReference>();
        }

        return
        [
            new DependencyReference(
                item.StableKey,
                item.Kind,
                DependencyType.Language,
                DependencyRequirement.Optional,
                "fallbackIsoCode",
                targetLogicalAlias: fallback,
                expectedTargetKind: SnapshotItemKind.Language),
        ];
    }
}
