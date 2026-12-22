using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services.OperationStatus;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// SK-08.3 Theme Designer schema: Theme nodes (under a site's settings or Global Defaults), the site's
/// Theme picker and a per-page Theme override on the Layout tab.
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    /// <summary>The Theme node picker (also used on the Layout tab). Created before the site configuration composition.</summary>
    private Task<IDataType> EnsureThemePickerAsync(List<string> created, List<string> skipped, CancellationToken cancellationToken) =>
        SettingsNodePickerAsync(
            SiteBuilderAliases.ThemePickerDataTypeKey, "UMBFY - Theme Picker", SiteBuilderAliases.ThemeDocumentTypeKey, created, skipped, cancellationToken);

    private async Task EnsureThemeTypesAsync(
        StarterKitDataTypeSet dts,
        IContentType siteConfiguration,
        IContentType designsFolder,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        IDataType designer = await _siteDataTypes.EnsureConfiguredEditorAsync(
                SiteBuilderAliases.ThemeDesignerDataTypeKey,
                "UMBFY - Theme Designer",
                Constants.PropertyEditors.Aliases.PlainJson,
                PropertyEditorCatalog.ThemeDesigner,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Ntext,
                new Dictionary<string, object>(),
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType snapshotEditor = await _siteDataTypes.EnsureConfiguredEditorAsync(
                SiteBuilderAliases.ThemeDesignSnapshotDataTypeKey,
                "UMBFY - Theme Design Snapshot",
                Constants.PropertyEditors.Aliases.PlainJson,
                PropertyEditorCatalog.DesignSnapshot,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Ntext,
                new Dictionary<string, object>(),
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        // ADR-0020: the native tabs are the editing surface; `design` stays as the derived snapshot the
        // projection writes, bound to the read-only editor above so there is no second editable copy of the
        // design, and moved to Advanced below. The Theme Designer data type is still ensured so its stored JSON
        // stays readable and a package rollback still works.
        IDataType presetEditor = await _siteDataTypes.EnsureConfiguredEditorAsync(
                SiteBuilderAliases.ThemePresetDataTypeKey,
                "UMBFY - Theme Preset",
                Constants.PropertyEditors.Aliases.PlainString,
                PropertyEditorCatalog.ThemePresetPicker,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Nvarchar,
                new Dictionary<string, object>(),
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        SchemaPropertyDefinition[] nativeProperties =
            await BuildNativeThemePropertiesAsync(dts, presetEditor, created, skipped, cancellationToken)
                .ConfigureAwait(false);

        IContentType theme = await EnsureElementAsync(
                SiteBuilderAliases.ThemeDocumentTypeKey, SiteBuilderAliases.ThemeDocumentType, "Theme",
                "Colours, fonts, buttons and spacing of a website, designed visually. Choose it on Settings › Design, or on a page's Layout tab for that page and the pages below it.",
                "icon-brush", SchemaFolderCatalog.DocSiteSettingsKey,
                [
                    // The snapshot comes last: ApplyProperties orders the tabs by first appearance, so listing
                    // Advanced first would put it before General.
                    .. nativeProperties,
                    Prop(SiteBuilderAliases.ThemeDesign, SnapshotName, snapshotEditor, NativeThemeProperties.AdvancedTab,
                            AdvancedTabName, SnapshotSortOrder, SnapshotDescription)
                        with { LabelOnTop = true },
                ],
                created, skipped, cancellationToken, isElement: false).ConfigureAwait(false);

        await EnsureDesignerFullWidthAsync(theme, cancellationToken).ConfigureAwait(false);
        await MoveRecipeSnapshotToAdvancedAsync(cancellationToken).ConfigureAwait(false);

        // An upgraded site still has `design` on the Theme Designer: re-point it at the read-only editor. The
        // stored JSON is untouched (both are Plain.Json over Ntext), so no theme loses its design.
        await RepointPropertyAsync(
                SiteBuilderAliases.ThemeDocumentTypeKey,
                SiteBuilderAliases.ThemeDesign,
                snapshotEditor,
                [SiteBuilderAliases.ThemeDesignerDataTypeKey],
                created,
                cancellationToken)
            .ConfigureAwait(false);
        // 0.105: the palette field moves to text storage so it can keep the theme's own palettes. Only the id of
        // the palette last applied was stored before, and the colour fields themselves keep every colour.
        await RepointPropertyAsync(
                SiteBuilderAliases.ThemeDocumentTypeKey,
                "colorPalette",
                nativeProperties.First(p => p.Alias == "colorPalette").DataType,
                [SiteBuilderAliases.ColourPaletteDataTypeKey],
                created,
                cancellationToken)
            .ConfigureAwait(false);
        // "Based on" shipped as a plain text box in 0.103: re-point it at the preset picker. Both store text,
        // so a theme keeps the preset id it already has.
        await RepointPropertyAsync(
                SiteBuilderAliases.ThemeDocumentTypeKey,
                "basedOn",
                presetEditor,
                [dts.TextBox.Key],
                created,
                cancellationToken)
            .ConfigureAwait(false);
        // The font fields described the id an editor had to type; they are a picker now (V1 issue #434), so an
        // upgraded site gets the label and description that match what it sees.
        foreach (NativeThemeProperty font in NativeThemeProperties.All
                     .Where(p => p.Kind is NativeThemeValueKind.Font or NativeThemeValueKind.MediaFiles))
        {
            await RelabelPropertyAsync(theme, font.Alias, font.Label, font.Description, created, cancellationToken)
                .ConfigureAwait(false);
        }

        // 0.105: the Colours tab holds only the palettes now (each opens in a sidebar); its one field is "Palettes".
        NativeThemeProperty palettes = NativeThemeProperties.All.First(p => p.Alias == "colorPalette");
        await RelabelPropertyAsync(theme, palettes.Alias, palettes.Label, palettes.Description, created, cancellationToken)
            .ConfigureAwait(false);

        // 0.105: the gradient angle was a number box an editor had to picture; it is a dial that draws the
        // direction now. Both store the same whole number over Umbraco.Integer, so a site that already has an
        // angle keeps it and only the control changes.
        IDataType gradientAngle = await EnsureGradientAngleDataTypeAsync(created, skipped, cancellationToken)
            .ConfigureAwait(false);
        foreach ((Guid element, string alias) in new[]
                 {
                     (SiteBuilderAliases.ThemeButtonStyleKey, SiteBuilderAliases.ButtonStyleGradientAngle),
                     (SiteBuilderAliases.ThemeSectionStyleKey, SiteBuilderAliases.SectionStyleGradientAngle),
                     (SiteBuilderAliases.ThemeDocumentTypeKey, SiteBuilderAliases.SectionBaseGradientAngle),
                 })
        {
            await RepointPropertyAsync(
                    element,
                    alias,
                    gradientAngle,
                    [StarterKitDataTypeCatalog.IntegerKey],
                    created,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        await EnsureNativeThemeTabOrderAsync(cancellationToken).ConfigureAwait(false);
        await ArrangeThemeGroupsAsync(cancellationToken).ConfigureAwait(false);
        await EnsureDocumentStructureAsync(designsFolder, [], [theme], created, cancellationToken).ConfigureAwait(false);

        // Before 0.15 the built-in theme selector was the only "Theme" field; it is now the fallback.
        await RelabelPropertyAsync(
                siteConfiguration,
                SiteBuilderAliases.Theme,
                BuiltInThemeName,
                BuiltInThemeDescription,
                created,
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>The designer needs the full width (label above, not beside it).</summary>
    private async Task EnsureDesignerFullWidthAsync(IContentType theme, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IContentType current = _contentTypes.Get(theme.Key) ?? theme;
        if (current.PropertyTypes.FirstOrDefault(p => p.Alias == SiteBuilderAliases.ThemeDesign) is not { LabelOnTop: false } design)
        {
            return;
        }

        design.LabelOnTop = true;
        Attempt<ContentTypeOperationStatus> update =
            await _contentTypes.UpdateAsync(current, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (!update.Success)
        {
            _logger.LogWarning("Could not show the Theme Designer full width: {Status}", update.Result);
        }
    }

    private static SchemaPropertyDefinition SiteThemeDefinition(IDataType themePicker) =>
        Prop(SiteBuilderAliases.SiteTheme, "Theme", themePicker, "design", "Design", 0, SiteThemeDescription);

    private static SchemaPropertyDefinition PageThemeDefinition(IDataType themePicker) =>
        Prop(SiteBuilderAliases.PageTheme, "Theme", themePicker, "layout", "Layout", 3,
            "Use another Theme on this page and the pages below it (e.g. for a campaign). Leave empty for the site's theme.");

    private async Task RelabelPropertyAsync(
        IContentType contentType,
        string alias,
        string name,
        string description,
        List<string> created,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IContentType current = _contentTypes.Get(contentType.Key) ?? contentType;
        IPropertyType? property = current.PropertyTypes.FirstOrDefault(p => p.Alias == alias);
        if (property is null || (property.Name == name && property.Description == description))
        {
            return;
        }

        property.Name = name;
        property.Description = description;
        Attempt<ContentTypeOperationStatus> update =
            await _contentTypes.UpdateAsync(current, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (update.Success)
        {
            created.Add(current.Alias + ":" + alias + ":relabelled");
        }
        else
        {
            _logger.LogWarning("Could not relabel {Alias}.{Property}: {Status}", current.Alias, alias, update.Result);
        }
    }
}
