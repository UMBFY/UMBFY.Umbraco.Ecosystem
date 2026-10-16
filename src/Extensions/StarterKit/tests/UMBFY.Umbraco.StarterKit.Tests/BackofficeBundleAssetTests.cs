using UMBFY.Umbraco.StarterKit.PropertyEditors;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// Guards against shipping a schema that points data types at custom PE UIs whose
/// JS never made it into App_Plugins (editors then show "property editor UI could not be found").
/// </summary>
public sealed class BackofficeBundleAssetTests
{
    [Fact]
    public void AppPlugins_Bundle_RegistersAnalyticsAndBreadcrumbPickers()
    {
        string root = FindAppPluginsRoot();
        string packageJson = File.ReadAllText(Path.Combine(root, "umbraco-package.json"));
        Assert.Contains("\"version\": \"0.50.0\"", packageJson, StringComparison.Ordinal);

        string bundle = Directory.EnumerateFiles(root, "bundle.manifests*.js").Single();
        string js = File.ReadAllText(bundle);
        Assert.Contains(PropertyEditorCatalog.HeadingEditor, js, StringComparison.Ordinal);
        Assert.Contains(PropertyEditorCatalog.AnalyticsProviderPicker, js, StringComparison.Ordinal);
        Assert.Contains(PropertyEditorCatalog.BreadcrumbStylePicker, js, StringComparison.Ordinal);
        Assert.Contains(PropertyEditorCatalog.BreadcrumbPlacementPicker, js, StringComparison.Ordinal);
        Assert.Contains(PropertyEditorCatalog.PageLayoutPicker, js, StringComparison.Ordinal);
        Assert.Contains("Umbfy.StarterKit.BlockEditorCustomView.VisualEdit", js, StringComparison.Ordinal);
        Assert.Contains("UMBFY.StarterKit.Modal.VisualEditor", js, StringComparison.Ordinal);

        Assert.True(Directory.EnumerateFiles(root, "analytics-provider-picker.element*.js").Any());
        Assert.True(Directory.EnumerateFiles(root, "breadcrumb-style-picker.element*.js").Any());
        Assert.True(Directory.EnumerateFiles(root, "breadcrumb-placement-picker.element*.js").Any());
        Assert.True(Directory.EnumerateFiles(root, "visual-editor.modal.element*.js").Any()
            || Directory.EnumerateFiles(root, "block-visual-view.element*.js").Any());
    }

    private static string FindAppPluginsRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                dir.FullName,
                "UMBFY.Umbraco.StarterKit",
                "wwwroot",
                "App_Plugins",
                "UMBFY.StarterKit");
            if (File.Exists(Path.Combine(candidate, "umbraco-package.json")))
            {
                return candidate;
            }

            // From tests/…/bin/… walk up to the extension project folder.
            candidate = Path.Combine(
                dir.FullName,
                "src",
                "Extensions",
                "StarterKit",
                "UMBFY.Umbraco.StarterKit",
                "wwwroot",
                "App_Plugins",
                "UMBFY.StarterKit");
            if (File.Exists(Path.Combine(candidate, "umbraco-package.json")))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate App_Plugins/UMBFY.StarterKit wwwroot.");
    }
}
