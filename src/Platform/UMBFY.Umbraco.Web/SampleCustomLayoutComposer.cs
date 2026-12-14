using UMBFY.Umbraco.StarterKit.Components;
using Umbraco.Cms.Core.Composing;

namespace UMBFY.Umbraco.Web;

/// <summary>
/// The sample developer host for #438: registers layouts of its own for packaged components, the way a site or a
/// package of its own would. The Razor partials live in this host, under each component's folder in a folder named
/// after the vendor (<c>Views/Partials/Umbfy/Components/Hero/sample/SplitHero.cshtml</c>,
/// <c>.../CardGrid/sample/WideCards.cshtml</c>); the Starter Kit never writes there. Both name the same stylesheet,
/// so a page that renders either links <c>/App_Plugins/Sample/sample-layouts.css</c> exactly once.
/// </summary>
public sealed class SampleCustomLayoutComposer : IComposer
{
    private const string SampleStylesheet = "/App_Plugins/Sample/sample-layouts.css";

    public void Compose(IUmbracoBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddUmbfyComponentVariants(
        [
            new CustomComponentVariant(
                ComponentId: "umbfy.component.hero",
                Id: "sample.split-hero",
                Name: "Split hero (sample)",
                Description: "Shows a layout registered from code rather than overriding a packaged file.",
                Stylesheet: SampleStylesheet),
            new CustomComponentVariant(
                ComponentId: "umbfy.component.card-grid",
                Id: "sample.wide-cards",
                Name: "Wide cards (sample)",
                Description: "A registered layout with a stylesheet of its own, built on the theme's own tokens.",
                Stylesheet: SampleStylesheet),
        ]);
    }
}
