using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// ADR-0020: the native properties of the Theme document type, which are the authoritative persisted theme
/// values. The single <c>design</c> property stays as the derived snapshot that
/// <see cref="ThemeRecipeProjection"/> writes, and moves to the Advanced tab so it is no longer the editing
/// surface.
/// <para>
/// Additive and idempotent, per ADR-0011: properties are ensured and never removed, data types carry fixed
/// keys, and re-running changes nothing.
/// </para>
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    private const int SnapshotSortOrder = 1000;

    private const string SnapshotName = "Stored design (read-only)";

    private const string SnapshotDescription =
        "The compiled design of this theme, written automatically whenever the theme is saved. " +
        "Design the theme on the tabs above; anything changed here is replaced on the next save.";

    /// <summary>
    /// Ensures the data types the native theme tabs need and returns the property definitions for them, in
    /// catalogue order.
    /// </summary>
    private async Task<SchemaPropertyDefinition[]> BuildNativeThemePropertiesAsync(
        StarterKitDataTypeSet dts,
        IDataType preset,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The core eye-dropper picker: a visual colour control without a custom property editor. #434 revisits
        // the theme colour UX with the other shared visual controls.
        IDataType color = await _siteDataTypes.EnsureConfiguredEditorAsync(
                ThemeChoiceSets.ColorKey,
                ThemeChoiceSets.ColorName,
                ThemeChoiceSets.ColorEditorAlias,
                ThemeChoiceSets.ColorEditorUiAlias,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Nvarchar,
                new Dictionary<string, object>(),
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        Dictionary<string, IDataType> choices = new(StringComparer.Ordinal);
        foreach (ThemeChoiceSet set in ThemeChoiceSets.All)
        {
            // reconcile: the item list is package-owned, so an upgrade that adds a value updates the data type.
            choices[set.Id] = await _siteDataTypes.EnsureDropdownAsync(
                    set.Key,
                    set.Name,
                    SchemaFolderCatalog.DtThemeAppearanceKey,
                    set.Values,
                    StarterKitDataTypeCatalog.DropdownUiAlias,
                    reconcile: true,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        Dictionary<string, string> tabNames = NativeThemeProperties.Tabs
            .ToDictionary(t => t.Alias, t => t.Name, StringComparer.Ordinal);
        Dictionary<string, int> tabOrder = NativeThemeProperties.Tabs
            .ToDictionary(t => t.Alias, t => t.SortOrder, StringComparer.Ordinal);

        // ApplyProperties orders the tabs by the first appearance of their alias, so the declared tab order has
        // to drive the order of the definitions: sorting here is what makes Tabs' SortOrder mean anything.
        return NativeThemeProperties.All
            .OrderBy(p => tabOrder[p.Tab])
            .ThenBy(p => p.SortOrder)
            .Select(p => Prop(
                p.Alias,
                p.Label,
                DataTypeFor(p, dts, color, choices, preset),
                p.Tab,
                tabNames[p.Tab],
                p.SortOrder,
                p.Description) with
            {
                // Custom CSS and JavaScript need the full panel width.
                LabelOnTop = IsLongText(p),
            })
            .ToArray();
    }

    /// <summary>Display name of the Advanced tab, where the derived snapshot lives.</summary>
    private static string AdvancedTabName =>
        NativeThemeProperties.Tabs.First(t => t.Alias == NativeThemeProperties.AdvancedTab).Name;

    private static bool IsLongText(NativeThemeProperty property) =>
        property.Kind == NativeThemeValueKind.Text && property.RecipePath is "CustomCss" or "CustomJs";

    private static IDataType DataTypeFor(
        NativeThemeProperty property,
        StarterKitDataTypeSet dts,
        IDataType color,
        IReadOnlyDictionary<string, IDataType> choices,
        IDataType preset) =>
        property.Kind switch
        {
            NativeThemeValueKind.Preset => preset,
            NativeThemeValueKind.Color => color,
            NativeThemeValueKind.Integer => dts.Integer,
            NativeThemeValueKind.Boolean => dts.TrueFalse,
            NativeThemeValueKind.Choice => choices[
                property.ChoiceSetId
                ?? throw new InvalidOperationException($"'{property.Alias}' is a choice without a choice set.")],
            NativeThemeValueKind.Text => IsLongText(property) ? dts.TextArea : dts.TextBox,
            _ => throw new InvalidOperationException($"Unsupported value kind for '{property.Alias}'."),
        };

    /// <summary>
    /// Moves the derived recipe snapshot out of its own "Design" tab onto Advanced, after the native properties.
    /// The property, its alias, its data type and its stored JSON are untouched, so every reader and theme
    /// import/export keep working, and a package rollback still finds data the previous editor understands.
    /// Idempotent: once the snapshot sits on Advanced in its place, this does nothing.
    /// </summary>
    private async Task MoveRecipeSnapshotToAdvancedAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_contentTypes.Get(SiteBuilderAliases.ThemeDocumentTypeKey) is not { } theme)
        {
            return;
        }

        if (theme.PropertyTypes.FirstOrDefault(p => p.Alias == SiteBuilderAliases.ThemeDesign) is not { } snapshot)
        {
            return;
        }

        string advancedTab = NativeThemeProperties.AdvancedTab;
        PropertyGroup? advanced = theme.PropertyGroups
            .FirstOrDefault(g => string.Equals(g.Alias, advancedTab, StringComparison.OrdinalIgnoreCase));
        if (advanced is null)
        {
            // The native tabs are not installed yet; nothing to move onto.
            return;
        }

        bool alreadyOnAdvanced = advanced.PropertyTypes?.Any(p => p.Alias == snapshot.Alias) == true;
        if (alreadyOnAdvanced && snapshot.SortOrder == SnapshotSortOrder && snapshot.Name == SnapshotName)
        {
            return;
        }

        if (alreadyOnAdvanced)
        {
            snapshot.Name = SnapshotName;
            snapshot.Description = SnapshotDescription;
            snapshot.SortOrder = SnapshotSortOrder;
        }
        else
        {
            var moved = (PropertyType)snapshot.DeepClone();
            moved.Name = SnapshotName;
            moved.Description = SnapshotDescription;
            moved.SortOrder = SnapshotSortOrder;

            theme.RemovePropertyType(snapshot.Alias);
            theme.AddPropertyType(moved, advancedTab, advanced.Name ?? "Advanced");
        }

        await _contentTypes.UpdateAsync(theme, Constants.Security.SuperUserKey).ConfigureAwait(false);
    }
}
