using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Website configuration document types (SK-08): a "Global Configuration" root next to the sites, with one
/// Site Settings node per website (complete on its own since SK-08.11).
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

    private async Task<IContentType> EnsureWebsiteSettingsTypesAsync(
        IContentType siteConfiguration,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        IContentType siteSettings = await EnsureElementAsync(
                SiteBuilderAliases.SiteSettingsDocumentTypeKey, SiteBuilderAliases.SiteSettingsDocumentType, "Site Settings",
                "Everything one website uses: company details, theme, header and footer, domains, marketing and analytics.",
                "icon-settings-alt", SchemaFolderCatalog.DocSiteSettingsKey,
                [],
                created, skipped, cancellationToken, isElement: false).ConfigureAwait(false);

        IContentType root = await EnsureElementAsync(
                SiteBuilderAliases.SettingsRootDocumentTypeKey, SiteBuilderAliases.SettingsRootDocumentType, GlobalConfigurationName,
                "Settings, navigation and designs of every website. Not a page: it has no address.",
                "icon-settings", SchemaFolderCatalog.DocSiteSettingsKey,
                [],
                created, skipped, cancellationToken, isElement: false, allowedAsRoot: true).ConfigureAwait(false);

        await EnsureDocumentStructureAsync(siteSettings, [siteConfiguration], [], created, cancellationToken).ConfigureAwait(false);
        await EnsureDocumentStructureAsync(root, [], [siteSettings], created, cancellationToken).ConfigureAwait(false);
        return siteSettings;
    }
}
