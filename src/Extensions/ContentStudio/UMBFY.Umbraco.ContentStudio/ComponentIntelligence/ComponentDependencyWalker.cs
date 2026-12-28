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

        var results = new List<ComponentDependencyNode>(Math.Min(MaxNodes, 32));
        var stack = new HashSet<Guid>();
        bool budgetExhausted = false;
        Visit(
            root,
            typesByKey,
            editorsByDataTypeKey,
            depth: 0,
            stack,
            results,
            ref budgetExhausted,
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
        ref bool budgetExhausted,
        Guid? viaPropertyTypeKey,
        string? viaPropertyAlias,
        Guid? viaDataTypeKey,
        string relationKind)
    {
        // Shared budget: every parent loop checks this flag and stops expanding.
        if (budgetExhausted)
            return;

        if (!stack.Add(type.Key))
        {
            TryAdd(
                results,
                ref budgetExhausted,
                new ComponentDependencyNode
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
                if (!TryAdd(
                        results,
                        ref budgetExhausted,
                        new ComponentDependencyNode
                        {
                            ContentTypeKey = type.Key,
                            Alias = type.Alias,
                            Name = type.Name,
                            RelationKind = relationKind,
                            ViaPropertyTypeKey = viaPropertyTypeKey,
                            ViaPropertyAlias = viaPropertyAlias,
                            ViaDataTypeKey = viaDataTypeKey,
                            Depth = depth,
                        }))
                {
                    return;
                }
            }

            if (budgetExhausted)
                return;

            if (depth >= MaxDepth)
            {
                TryAdd(
                    results,
                    ref budgetExhausted,
                    new ComponentDependencyNode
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
                if (budgetExhausted)
                    break;

                if (property.Kind is not (PropertyEditorKind.BlockGrid or PropertyEditorKind.BlockList))
                    continue;

                if (!editorsByDataTypeKey.TryGetValue(property.DataTypeKey, out BlockEditorProfile? editor))
                    continue;

                if (!TryAdd(
                        results,
                        ref budgetExhausted,
                        new ComponentDependencyNode
                        {
                            ContentTypeKey = type.Key,
                            Alias = type.Alias,
                            Name = type.Name,
                            RelationKind = "nested-editor",
                            ViaPropertyTypeKey = property.Key,
                            ViaPropertyAlias = property.Alias,
                            ViaDataTypeKey = property.DataTypeKey,
                            Depth = depth + 1,
                        }))
                {
                    break;
                }

                foreach (BlockTypeCapability block in editor.Blocks)
                {
                    if (budgetExhausted)
                        break;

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
                            ref budgetExhausted,
                            property.Key,
                            property.Alias,
                            property.DataTypeKey,
                            "content");
                    }

                    if (budgetExhausted)
                        break;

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
                            ref budgetExhausted,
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

    /// <summary>
    /// Enforces a genuine shared <see cref="MaxNodes"/> budget. When exhausted, sets
    /// <paramref name="budgetExhausted"/> so all parent loops stop. Output never exceeds MaxNodes,
    /// including truncation markers — the final accepted node is marked <c>Truncated</c>.
    /// </summary>
    private static bool TryAdd(
        List<ComponentDependencyNode> results,
        ref bool budgetExhausted,
        ComponentDependencyNode node)
    {
        if (budgetExhausted)
            return false;

        if (results.Count >= MaxNodes)
        {
            budgetExhausted = true;
            return false;
        }

        if (results.Count == MaxNodes - 1)
        {
            // Last available slot: emit truncation marker instead of a silent hard stop.
            results.Add(new ComponentDependencyNode
            {
                ContentTypeKey = node.ContentTypeKey,
                Alias = node.Alias,
                Name = node.Name,
                RelationKind = node.RelationKind,
                ViaPropertyTypeKey = node.ViaPropertyTypeKey,
                ViaPropertyAlias = node.ViaPropertyAlias,
                ViaDataTypeKey = node.ViaDataTypeKey,
                Depth = node.Depth,
                CycleDetected = node.CycleDetected,
                Truncated = true,
            });
            budgetExhausted = true;
            return false;
        }

        results.Add(node);
        return true;
    }
}
