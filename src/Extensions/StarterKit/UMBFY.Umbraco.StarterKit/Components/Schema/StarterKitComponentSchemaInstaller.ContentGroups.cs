using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services.OperationStatus;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// 0.105: a section's Content tab in three groups — Intro (show intro, heading, the text under it), Content (what
/// the block is about: items, columns, media, buttons) and Outro (show outro and the closing block). The backoffice
/// draws a tab's loose fields before its groups, so every Content field of a section is in one of the three, or
/// the Intro would sit under the body.
///
/// Groups merge by alias across compositions, so the Heading, Intro, Intro Text, Outro and Actions compositions
/// and the section's own fields all land in the same three groups. Only fields in the package's Content tab
/// (or already in one of its groups) move; fields in a site's own tabs stay where they are, and moving a field
/// between groups keeps its key and every value (ADR-0011).
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    internal const string ContentTab = "content";
    internal const string IntroGroup = "content/intro";
    internal const string MainGroup = "content/main";
    internal const string OutroGroup = "content/outro";

    /// <summary>The three groups, in the order the Content tab shows them.</summary>
    internal static readonly (string Alias, string Name, int SortOrder)[] ContentGroups =
    [
        (IntroGroup, "Intro", 0),
        (MainGroup, "Content", 1),
        (OutroGroup, "Outro", 2),
    ];

    /// <summary>The fields that belong to the intro or the outro, with their order there; everything else is Content.</summary>
    internal static readonly IReadOnlyDictionary<string, (string Group, int SortOrder)> ContentGroupOf =
        new Dictionary<string, (string, int)>(StringComparer.OrdinalIgnoreCase)
        {
            [ComponentSchemaAliases.ShowIntroAlias] = (IntroGroup, 0),
            ["heading"] = (IntroGroup, 1),
            ["description"] = (IntroGroup, 2),
            ["introduction"] = (IntroGroup, 2),
            [ComponentSchemaAliases.ShowOutroAlias] = (OutroGroup, 0),
            [ComponentSchemaAliases.OutroHeadingAlias] = (OutroGroup, 1),
            [ComponentSchemaAliases.OutroDescriptionAlias] = (OutroGroup, 2),
            [ComponentSchemaAliases.OutroButtonsAlias] = (OutroGroup, 3),
        };

    /// <summary>The compositions that bring fields into a section's Content tab.</summary>
    internal static readonly Guid[] ContentGroupCompositions =
    [
        ComponentSchemaAliases.BlockHeadingCompositionKey,
        ComponentSchemaAliases.BlockIntroCompositionKey,
        ComponentSchemaAliases.BlockIntroTextCompositionKey,
        ComponentSchemaAliases.BlockOutroCompositionKey,
        ComponentSchemaAliases.BlockActionsCompositionKey,
    ];

    /// <summary>Every section with a heading: the intro/outro sections, plus the Hero and the CTA Banner.</summary>
    internal static IEnumerable<Guid> ContentGroupSections => HeadingCompositionTargets;

    private async Task ArrangeContentGroupsAsync(List<string> created, CancellationToken cancellationToken)
    {
        foreach (Guid key in ContentGroupCompositions.Concat(ContentGroupSections))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_contentTypes.Get(key) is not { } contentType || !ArrangeContentGroups(contentType))
            {
                continue;
            }

            Attempt<ContentTypeOperationStatus> update =
                await _contentTypes.UpdateAsync(contentType, Constants.Security.SuperUserKey).ConfigureAwait(false);
            if (update.Success)
            {
                created.Add(contentType.Alias + ":content-groups");
            }
            else
            {
                _logger.LogWarning("Could not group the Content tab of {Alias}: {Status}", contentType.Alias, update.Result);
            }
        }
    }

    /// <summary>Puts each of the type's own Content fields in its group. True when anything changed.</summary>
    internal static bool ArrangeContentGroups(IContentType contentType)
    {
        if (!contentType.PropertyGroups.Any(g => string.Equals(g.Alias, ContentTab, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        bool dirty = false;
        foreach (IPropertyType property in contentType.PropertyTypes.ToArray())
        {
            PropertyGroup? current = contentType.PropertyGroups.FirstOrDefault(g =>
                g.PropertyTypes?.Any(p => string.Equals(p.Alias, property.Alias, StringComparison.OrdinalIgnoreCase)) == true);
            if (current is null || !IsPackageContentGroup(current.Alias))
            {
                continue;
            }

            (string target, int? sortOrder) = ContentGroupOf.TryGetValue(property.Alias, out (string Group, int SortOrder) known)
                ? (known.Group, known.SortOrder)
                : (MainGroup, (int?)null);

            PropertyGroup group = EnsureContentGroup(contentType, target, ref dirty);
            if (!string.Equals(current.Alias, group.Alias, StringComparison.OrdinalIgnoreCase)
                && contentType.MovePropertyType(property.Alias, group.Alias))
            {
                dirty = true;
            }

            if (sortOrder is { } order && property.SortOrder != order)
            {
                property.SortOrder = order;
                dirty = true;
            }
        }

        return dirty;
    }

    /// <summary>The package's Content tab or one of the three groups in it.</summary>
    internal static bool IsPackageContentGroup(string? alias) =>
        string.Equals(alias, ContentTab, StringComparison.OrdinalIgnoreCase)
        || ContentGroups.Any(g => string.Equals(g.Alias, alias, StringComparison.OrdinalIgnoreCase));

    private static PropertyGroup EnsureContentGroup(IContentType contentType, string alias, ref bool dirty)
    {
        (string _, string name, int sortOrder) = ContentGroups.First(g => g.Alias == alias);
        PropertyGroup? group = contentType.PropertyGroups.FirstOrDefault(g => string.Equals(g.Alias, alias, StringComparison.OrdinalIgnoreCase));
        if (group is null)
        {
            contentType.AddPropertyGroup(alias, name);
            group = contentType.PropertyGroups.First(g => string.Equals(g.Alias, alias, StringComparison.OrdinalIgnoreCase));
            dirty = true;
        }

        if (group.Type != PropertyGroupType.Group || group.Name != name || group.SortOrder != sortOrder)
        {
            group.Type = PropertyGroupType.Group;
            group.Name = name;
            group.SortOrder = sortOrder;
            dirty = true;
        }

        return group;
    }
}
