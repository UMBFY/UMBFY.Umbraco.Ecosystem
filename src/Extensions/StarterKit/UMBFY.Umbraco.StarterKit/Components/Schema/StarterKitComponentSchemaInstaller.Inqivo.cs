using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

public sealed partial class StarterKitComponentSchemaInstaller
{
    private async Task EnsureInqivoFormAsync(
        StarterKitDataTypeSet dts,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        IDataType picker = await _siteDataTypes.EnsureStringEditorAsync(
            ComponentSchemaAliases.InqivoFormPickerKey, "UMBFY - Inqivo Form Picker",
            SchemaFolderCatalog.DtContentKey, InqivoFormIntegration.PickerUiAlias,
            created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureSectionPairAsync(
            ComponentSchemaAliases.InqivoFormContentKey, ComponentSchemaAliases.InqivoFormContent,
            "UMBFY Inqivo Form", "Place a published Inqivo form from this website.", "icon-form",
            SchemaFolderCatalog.DocConversionKey,
            ComponentSchemaAliases.InqivoFormSettingsKey, ComponentSchemaAliases.InqivoFormSettings, "UMBFY Inqivo Form Settings",
            [
                FullWidthProp("description", "Description", dts.Description, "content", "Content", 1, "Optional text displayed above the selected form."),
                FullWidthProp(ComponentSchemaAliases.InqivoFormProperty, "Form", picker, "content", "Content", 2,
                    "Select a published form from this website. Form records are managed in Inqivo."),
            ],
            AppearanceProps(dts, ComponentSchemaAliases.InqivoFormSettingsKey, minimal: true),
            dts, created, skipped, cancellationToken).ConfigureAwait(false);
    }
}
