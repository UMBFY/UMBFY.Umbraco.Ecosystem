using Microsoft.AspNetCore.Mvc.ViewComponents;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;

/// <summary>Optional MVC integration contract; never references the Inqivo implementation assembly.</summary>
internal static class InqivoFormIntegration
{
    internal const string ComponentName = "InqivoForm";
    internal const string PickerUiAlias = "UMBFY.Inqivo.PropertyEditorUi.FormPicker";
    internal const string Stylesheet = "/App_Plugins/UMBFY.Inqivo/public-form.css";
    internal const string SchemaStamp = "|inqivo-form-v1";

    internal static bool IsAvailable(IViewComponentDescriptorCollectionProvider? provider) =>
        provider?.ViewComponents.Items.Count(component => component.ShortName == ComponentName) == 1;

    internal static string Instance(Guid blockKey) => "sk-" + blockKey.ToString("N");
}
