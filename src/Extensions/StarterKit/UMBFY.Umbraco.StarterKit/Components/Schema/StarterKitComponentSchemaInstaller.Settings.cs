using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Website configuration document types (SK-08): a "Website Settings" root next to the sites, with one
/// Site Settings node per website and one Global Defaults node for the whole installation.
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    private async Task<IDataType> EnsureSiteSettingsPickerAsync(List<string> created, List<string> skipped, CancellationToken cancellationToken) =>
        await _siteDataTypes.EnsureConfiguredEditorAsync(
                SiteBuilderAliases.SiteSettingsPickerDataTypeKey,
                "UMBFY - Website Settings Picker",
                Constants.PropertyEditors.Aliases.MultiNodeTreePicker,
                StarterKitDataTypeCatalog.ContentPickerUiAlias,
                SchemaFolderCatalog.DtContentKey,
                ValueStorageType.Ntext,
                new Dictionary<string, object>
                {
                    ["startNode"] = new Dictionary<string, object>
                    {
                        ["type"] = "content",
                        ["id"] = SiteBuilderAliases.SettingsRootContentKey.ToString(),
                    },
                    ["filter"] = SiteBuilderAliases.SiteSettingsDocumentTypeKey.ToString(),
                    ["minNumber"] = 0,
                    ["maxNumber"] = 1,
                    ["ignoreUserStartNodes"] = false,
                },
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

    private async Task<(IContentType SiteSettings, IContentType GlobalDefaults)> EnsureWebsiteSettingsTypesAsync(
        IContentType siteConfiguration,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        IContentType siteSettings = await EnsureElementAsync(
                SiteBuilderAliases.SiteSettingsDocumentTypeKey, SiteBuilderAliases.SiteSettingsDocumentType, "Site Settings",
                "Logo, contact details, domains, header, footer, theme and analytics of one website.",
                "icon-settings-alt", SchemaFolderCatalog.DocSiteSettingsKey,
                [],
                created, skipped, cancellationToken, isElement: false).ConfigureAwait(false);

        IContentType globalDefaults = await EnsureElementAsync(
                SiteBuilderAliases.GlobalSettingsDocumentTypeKey, SiteBuilderAliases.GlobalSettingsDocumentType, "Global Defaults",
                "Fallback values for every website: anything a site's own settings leave empty is taken from here.",
                "icon-globe", SchemaFolderCatalog.DocSiteSettingsKey,
                [],
                created, skipped, cancellationToken, isElement: false).ConfigureAwait(false);

        IContentType root = await EnsureElementAsync(
                SiteBuilderAliases.SettingsRootDocumentTypeKey, SiteBuilderAliases.SettingsRootDocumentType, GlobalConfigurationName,
                "Settings, navigation and designs of every website, plus the global defaults. Not a page: it has no address.",
                "icon-settings", SchemaFolderCatalog.DocSiteSettingsKey,
                [],
                created, skipped, cancellationToken, isElement: false, allowedAsRoot: true).ConfigureAwait(false);

        await EnsureDocumentStructureAsync(siteSettings, [siteConfiguration], [], created, cancellationToken).ConfigureAwait(false);
        await EnsureDocumentStructureAsync(globalDefaults, [siteConfiguration], [], created, cancellationToken).ConfigureAwait(false);
        await EnsureDocumentStructureAsync(root, [], [siteSettings, globalDefaults], created, cancellationToken).ConfigureAwait(false);
        return (siteSettings, globalDefaults);
    }
}
