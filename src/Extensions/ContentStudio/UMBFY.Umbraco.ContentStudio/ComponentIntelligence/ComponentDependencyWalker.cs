using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

/// <summary>
/// Bounded traversal of nested Block Grid/List properties and associated settings element types.
/// Declared max constants alone are not proof of traversal — <see cref="Walk"/> performs the walk.
/// </summary>
internal static class ComponentDependencyWalker
{
    public const int MaxDepth = BlockEditorIntrospector.MaxAreaNestingDepth;
    public const int MaxNodes = 200;

    public static IReadOnlyList<ComponentDependencyNode> Walk(
        ContentTypeProfile root,
        IReadOnlyDictionary<Guid, ContentTypeProfile> typesByKey,
        IReadOnlyDictionary<Guid, BlockEditorProfile> editorsByDataTypeKey)
    {
        ArgumentNullException.ThrowIfNull(root);

        var results = new List<ComponentDependencyNode>();
        var stack = new HashSet<Guid>();
        Visit(
            root,
            typesByKey,
            editorsByDataTypeKey,
            depth: 0,
            stack,
            results,
            viaPropertyTypeKey: null,
            viaPropertyAlias: null,
            viaDataTypeKey: null,
            relationKind: "content");
        return results;
    }

    private static void Visit(
        ContentTypeProfile type,
        IReadOnlyDictionary<Guid, ContentTypeProfile> typesByKey,
        IReadOnlyDictionary<Guid, BlockEditorProfile> editorsByDataTypeKey,
        int depth,
        HashSet<Guid> stack,
        List<ComponentDependencyNode> results,
        Guid? viaPropertyTypeKey,
        string? viaPropertyAlias,
        Guid? viaDataTypeKey,
        string relationKind)
    {
        if (results.Count >= MaxNodes)
        {
            results.Add(new ComponentDependencyNode
            {
                ContentTypeKey = type.Key,
                Alias = type.Alias,
                Name = type.Name,
                RelationKind = relationKind,
                ViaPropertyTypeKey = viaPropertyTypeKey,
                ViaPropertyAlias = viaPropertyAlias,
                ViaDataTypeKey = viaDataTypeKey,
                Depth = depth,
                Truncated = true,
            });
            return;
        }

        if (!stack.Add(type.Key))
        {
            results.Add(new ComponentDependencyNode
            {
                ContentTypeKey = type.Key,
                Alias = type.Alias,
                Name = type.Name,
                RelationKind = relationKind,
                ViaPropertyTypeKey = viaPropertyTypeKey,
                ViaPropertyAlias = viaPropertyAlias,
                ViaDataTypeKey = viaDataTypeKey,
                Depth = depth,
                CycleDetected = true,
            });
            return;
        }

        try
        {
            if (depth > 0)
            {
                results.Add(new ComponentDependencyNode
                {
                    ContentTypeKey = type.Key,
                    Alias = type.Alias,
                    Name = type.Name,
                    RelationKind = relationKind,
                    ViaPropertyTypeKey = viaPropertyTypeKey,
                    ViaPropertyAlias = viaPropertyAlias,
                    ViaDataTypeKey = viaDataTypeKey,
                    Depth = depth,
                });
            }

            if (depth >= MaxDepth)
            {
                results.Add(new ComponentDependencyNode
                {
                    ContentTypeKey = type.Key,
                    Alias = type.Alias,
                    Name = type.Name,
                    RelationKind = relationKind,
                    ViaPropertyTypeKey = viaPropertyTypeKey,
                    ViaPropertyAlias = viaPropertyAlias,
                    ViaDataTypeKey = viaDataTypeKey,
                    Depth = depth,
                    Truncated = true,
                });
                return;
            }

            foreach (PropertyCapability property in type.Properties)
            {
                if (property.Kind is not (PropertyEditorKind.BlockGrid or PropertyEditorKind.BlockList))
                    continue;

                if (!editorsByDataTypeKey.TryGetValue(property.DataTypeKey, out BlockEditorProfile? editor))
                    continue;

                results.Add(new ComponentDependencyNode
                {
                    ContentTypeKey = type.Key,
                    Alias = type.Alias,
                    Name = type.Name,
                    RelationKind = "nested-editor",
                    ViaPropertyTypeKey = property.Key,
                    ViaPropertyAlias = property.Alias,
                    ViaDataTypeKey = property.DataTypeKey,
                    Depth = depth + 1,
                });

                foreach (BlockTypeCapability block in editor.Blocks)
                {
                    if (block.ContentElementTypeKey != Guid.Empty
                        && typesByKey.TryGetValue(block.ContentElementTypeKey, out ContentTypeProfile? child))
                    {
                        Visit(
                            child,
                            typesByKey,
                            editorsByDataTypeKey,
                            depth + 1,
                            stack,
                            results,
                            property.Key,
                            property.Alias,
                            property.DataTypeKey,
                            "content");
                    }

                    if (block.SettingsElementTypeKey is Guid settingsKey
                        && typesByKey.TryGetValue(settingsKey, out ContentTypeProfile? settings))
                    {
                        Visit(
                            settings,
                            typesByKey,
                            editorsByDataTypeKey,
                            depth + 1,
                            stack,
                            results,
                            property.Key,
                            property.Alias,
                            property.DataTypeKey,
                            "settings");
                    }
                }
            }
        }
        finally
        {
            stack.Remove(type.Key);
        }
    }
}
