using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies.Extractors;

/// <summary>
/// What an item needs on the target before it can be there: its parent, type, template, languages and the element
/// types of its blocks. Links to other pages are not needed: they start working when that page arrives.
/// </summary>
public sealed class ContentDependencyExtractor : IDependencyExtractor
{
    public IReadOnlySet<SnapshotItemKind> SupportedKinds { get; } =
        new HashSet<SnapshotItemKind> { SnapshotItemKind.Content, SnapshotItemKind.Media };

    public IReadOnlyList<DependencyReference> Extract(SnapshotItem item)
    {
        if (!SupportedKinds.Contains(item.Kind))
        {
            return [];
        }

        ContentPayload payload = ContentPayload.Parse(item.CanonicalData);
        var references = new List<DependencyReference>();
        if (payload.ParentKey is Guid parent)
        {
            references.Add(Needs(item, DependencyType.Parent, "parentKey", parent, null, item.Kind));
        }

        // Media types are not part of a snapshot; the target says so when it does not have one.
        if (item.Kind == SnapshotItemKind.Media)
        {
            return references;
        }

        references.Add(Needs(
            item, DependencyType.ConfigurationReference, "typeKey", payload.TypeKey, payload.TypeAlias, SnapshotItemKind.DocumentType));
        if (payload.TemplateKey is Guid template)
        {
            references.Add(Needs(item, DependencyType.Template, "templateKey", template, payload.TemplateAlias, SnapshotItemKind.Template));
        }

        references.AddRange(payload.Cultures.Select(c =>
            Needs(item, DependencyType.Language, $"cultures.{c.Culture}", null, c.Culture, SnapshotItemKind.Language)));
        references.AddRange(payload.Values
            .SelectMany(v => ContentReferences.ElementTypes(v.Value).Select(key => (v.Alias, key)))
            .DistinctBy(e => e.key)
            .Select(e => Needs(
                item, DependencyType.ConfigurationReference, $"values.{e.Alias}", e.key, null, SnapshotItemKind.ElementType)));
        return references;
    }

    private static DependencyReference Needs(
        SnapshotItem item, DependencyType type, string path, Guid? key, string? alias, SnapshotItemKind kind) =>
        new(
            item.StableKey,
            item.Kind,
            type,
            DependencyRequirement.Required,
            path,
            targetKey: key,
            targetLogicalAlias: alias,
            expectedTargetKind: kind);
}
