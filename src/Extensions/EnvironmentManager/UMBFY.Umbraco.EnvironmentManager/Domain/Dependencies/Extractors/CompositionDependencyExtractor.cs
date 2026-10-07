using System.Text.Json;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies.Extractors;

/// <summary>
/// Composition snapshot items are edge artifacts (owner ← composition).
/// They contribute a Composition dependency from owner to the composition content type.
/// Nested property dependencies are extracted from the composition's own Document/Element type item.
/// </summary>
public sealed class CompositionDependencyExtractor : IDependencyExtractor
{
    public IReadOnlySet<SnapshotItemKind> SupportedKinds { get; } =
        new HashSet<SnapshotItemKind> { SnapshotItemKind.Composition };

    public IReadOnlyList<DependencyReference> Extract(SnapshotItem item)
    {
        if (item.Kind != SnapshotItemKind.Composition)
        {
            return Array.Empty<DependencyReference>();
        }

        if (string.IsNullOrWhiteSpace(item.ParentIdentity))
        {
            return
            [
                new DependencyReference(
                    item.StableKey,
                    item.Kind,
                    DependencyType.Composition,
                    DependencyRequirement.Required,
                    "parentIdentity",
                    isInvalid: true,
                    detail: "Composition item lacks parentIdentity (owner)."),
            ];
        }

        if (!SnapshotCanonicalReader.TryParse(item, out JsonElement root))
        {
            return
            [
                new DependencyReference(
                    item.ParentIdentity,
                    SnapshotItemKind.DocumentType,
                    DependencyType.Composition,
                    DependencyRequirement.Required,
                    "canonicalData",
                    isInvalid: true,
                    detail: "Composition CanonicalData is invalid."),
            ];
        }

        Guid? compositionKey = SnapshotCanonicalReader.GetGuid(root, "compositionKey");
        string? compositionAlias = SnapshotCanonicalReader.GetString(root, "compositionAlias");
        SnapshotItemKind ownerKind = item.ParentIdentity.StartsWith("elementtype:", StringComparison.Ordinal)
            ? SnapshotItemKind.ElementType
            : SnapshotItemKind.DocumentType;

        if (compositionKey is null && string.IsNullOrWhiteSpace(compositionAlias))
        {
            return
            [
                new DependencyReference(
                    item.ParentIdentity,
                    ownerKind,
                    DependencyType.Composition,
                    DependencyRequirement.Required,
                    "compositionKey",
                    isInvalid: true,
                    detail: "Composition reference lacks key and alias."),
            ];
        }

        // Emit from owner → composition target (duplicates DocumentType extractor; resolver dedupes).
        return
        [
            new DependencyReference(
                item.ParentIdentity,
                ownerKind,
                DependencyType.Composition,
                DependencyRequirement.Required,
                $"compositions[{compositionAlias ?? compositionKey?.ToString("D")}]",
                targetKey: compositionKey,
                targetLogicalAlias: compositionAlias),
        ];
    }
}
