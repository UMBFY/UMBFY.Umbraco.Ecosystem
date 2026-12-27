using System.Text.Json;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies.Extractors;

/// <summary>Shared DocumentType / ElementType dependency extraction from canonical schema JSON.</summary>
public abstract class ContentTypeDependencyExtractorBase : IDependencyExtractor
{
    public abstract IReadOnlySet<SnapshotItemKind> SupportedKinds { get; }

    public IReadOnlyList<DependencyReference> Extract(SnapshotItem item)
    {
        if (!SupportedKinds.Contains(item.Kind))
        {
            return Array.Empty<DependencyReference>();
        }

        if (!SnapshotCanonicalReader.TryParse(item, out JsonElement root))
        {
            return
            [
                new DependencyReference(
                    item.StableKey,
                    item.Kind,
                    DependencyType.ConfigurationReference,
                    DependencyRequirement.Required,
                    "canonicalData",
                    isInvalid: true,
                    detail: "CanonicalData is missing or not a JSON object."),
            ];
        }

        var refs = new List<DependencyReference>();
        ExtractCompositions(item, root, refs);
        ExtractTemplates(item, root, refs);
        ExtractProperties(item, root, "propertyGroups", refs);
        ExtractOrphanProperties(item, root, refs);
        if (SnapshotCanonicalReader.GetGuid(root, "listView") is Guid listView)
        {
            refs.Add(new DependencyReference(
                item.StableKey,
                item.Kind,
                DependencyType.DataType,
                DependencyRequirement.Optional,
                "listView",
                targetKey: listView,
                expectedTargetKind: SnapshotItemKind.DataType,
                targetStableKeyHint: SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DataType, listView)));
        }

        return refs;
    }

    private static void ExtractCompositions(SnapshotItem item, JsonElement root, List<DependencyReference> refs)
    {
        int index = 0;
        foreach (JsonElement composition in SnapshotCanonicalReader.EnumerateArray(root, "compositions"))
        {
            string path = $"compositions[{index}]";
            Guid? key = SnapshotCanonicalReader.GetGuid(composition, "key");
            string? alias = SnapshotCanonicalReader.GetString(composition, "alias");
            if (key is null && string.IsNullOrWhiteSpace(alias))
            {
                refs.Add(new DependencyReference(
                    item.StableKey,
                    item.Kind,
                    DependencyType.Composition,
                    DependencyRequirement.Required,
                    path,
                    isInvalid: true,
                    detail: "Composition reference lacks key and alias."));
            }
            else
            {
                refs.Add(new DependencyReference(
                    item.StableKey,
                    item.Kind,
                    DependencyType.Composition,
                    DependencyRequirement.Required,
                    string.IsNullOrWhiteSpace(alias) ? path : $"{path}.{alias}",
                    targetKey: key,
                    targetLogicalAlias: alias,
                    expectedTargetKind: null)); // may be DocumentType or ElementType
            }

            index++;
        }
    }

    private static void ExtractTemplates(SnapshotItem item, JsonElement root, List<DependencyReference> refs)
    {
        if (item.Kind != SnapshotItemKind.DocumentType)
        {
            return;
        }

        int index = 0;
        foreach (JsonElement template in SnapshotCanonicalReader.EnumerateArray(root, "allowedTemplates"))
        {
            string path = $"allowedTemplates[{index}]";
            Guid? key = SnapshotCanonicalReader.GetGuid(template, "key");
            string? alias = SnapshotCanonicalReader.GetString(template, "alias");
            if (key is null && string.IsNullOrWhiteSpace(alias))
            {
                refs.Add(new DependencyReference(
                    item.StableKey,
                    item.Kind,
                    DependencyType.Template,
                    DependencyRequirement.Optional,
                    path,
                    isInvalid: true,
                    detail: "Template reference lacks key and alias."));
            }
            else
            {
                refs.Add(new DependencyReference(
                    item.StableKey,
                    item.Kind,
                    DependencyType.Template,
                    DependencyRequirement.Optional,
                    string.IsNullOrWhiteSpace(alias) ? path : $"{path}.{alias}",
                    targetKey: key,
                    targetLogicalAlias: alias,
                    expectedTargetKind: SnapshotItemKind.Template));
            }

            index++;
        }

        string? defaultAlias = SnapshotCanonicalReader.GetString(root, "defaultTemplateAlias");
        if (!string.IsNullOrWhiteSpace(defaultAlias))
        {
            refs.Add(new DependencyReference(
                item.StableKey,
                item.Kind,
                DependencyType.Template,
                DependencyRequirement.Optional,
                "defaultTemplateAlias",
                targetLogicalAlias: defaultAlias,
                expectedTargetKind: SnapshotItemKind.Template));
        }
    }

    private static void ExtractProperties(
        SnapshotItem item,
        JsonElement root,
        string groupsProperty,
        List<DependencyReference> refs)
    {
        int groupIndex = 0;
        foreach (JsonElement group in SnapshotCanonicalReader.EnumerateArray(root, groupsProperty))
        {
            string? groupAlias = SnapshotCanonicalReader.GetString(group, "alias") ?? groupIndex.ToString();
            int propIndex = 0;
            foreach (JsonElement property in SnapshotCanonicalReader.EnumerateArray(group, "properties"))
            {
                AddDataTypeRef(
                    item,
                    property,
                    $"propertyGroups[{groupAlias}].properties[{SnapshotCanonicalReader.GetString(property, "alias") ?? propIndex.ToString()}].dataTypeKey",
                    refs);
                propIndex++;
            }

            groupIndex++;
        }
    }

    private static void ExtractOrphanProperties(SnapshotItem item, JsonElement root, List<DependencyReference> refs)
    {
        int propIndex = 0;
        foreach (JsonElement property in SnapshotCanonicalReader.EnumerateArray(root, "orphanProperties"))
        {
            string? alias = SnapshotCanonicalReader.GetString(property, "alias") ?? propIndex.ToString();
            AddDataTypeRef(item, property, $"orphanProperties[{alias}].dataTypeKey", refs);
            propIndex++;
        }
    }

    private static void AddDataTypeRef(
        SnapshotItem item,
        JsonElement property,
        string evidencePath,
        List<DependencyReference> refs)
    {
        Guid? dataTypeKey = SnapshotCanonicalReader.GetGuid(property, "dataTypeKey");
        if (dataTypeKey is null)
        {
            refs.Add(new DependencyReference(
                item.StableKey,
                item.Kind,
                DependencyType.DataType,
                DependencyRequirement.Required,
                evidencePath,
                isInvalid: true,
                detail: "Property dataTypeKey is missing or invalid."));
            return;
        }

        refs.Add(new DependencyReference(
            item.StableKey,
            item.Kind,
            DependencyType.DataType,
            DependencyRequirement.Required,
            evidencePath,
            targetKey: dataTypeKey,
            expectedTargetKind: SnapshotItemKind.DataType,
            targetStableKeyHint: SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DataType, dataTypeKey.Value)));
    }
}
