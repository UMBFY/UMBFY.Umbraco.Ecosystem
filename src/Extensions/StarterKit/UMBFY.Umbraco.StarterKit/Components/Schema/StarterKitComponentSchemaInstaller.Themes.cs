using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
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
        IContentType siteConfiguration,
        IContentType siteSettings,
        IContentType globalDefaults,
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

        IContentType theme = await EnsureElementAsync(
                SiteBuilderAliases.ThemeDocumentTypeKey, SiteBuilderAliases.ThemeDocumentType, "Theme",
                "Colours, fonts, buttons and spacing of a website, designed visually. Choose it in Website Settings, or on a page's Layout tab for that page and the pages below it.",
                "icon-brush", SchemaFolderCatalog.DocSiteSettingsKey,
                [Prop(SiteBuilderAliases.ThemeDesign, "Design", designer, "design", "Design", 0) with { LabelOnTop = true }],
                created, skipped, cancellationToken, isElement: false).ConfigureAwait(false);

        await EnsureDesignerFullWidthAsync(theme, cancellationToken).ConfigureAwait(false);
        await EnsureDocumentStructureAsync(siteSettings, [], [theme], created, cancellationToken).ConfigureAwait(false);
        await EnsureDocumentStructureAsync(globalDefaults, [], [theme], created, cancellationToken).ConfigureAwait(false);

        // Before 0.15 the built-in theme selector was the only "Theme" field; it is now the fallback.
        await RelabelPropertyAsync(
                siteConfiguration,
                SiteBuilderAliases.Theme,
                "Built-in Theme",
                "Used when no Theme is chosen above. \"Inherit\" uses the active theme.",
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
        Prop(SiteBuilderAliases.SiteTheme, "Theme", themePicker, "site", "Website", 3,
            "Colours, fonts and style of this website. Create one under this site's Website Settings (Create › Theme), or choose a shared one from Global Defaults.");

    private static SchemaPropertyDefinition PageThemeDefinition(IDataType themePicker) =>
        Prop(SiteBuilderAliases.PageTheme, "Theme", themePicker, "layout", "Layout", 2,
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
        property.SortOrder = 4;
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
