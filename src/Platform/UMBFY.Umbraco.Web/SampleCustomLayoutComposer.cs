using UMBFY.Umbraco.StarterKit.Components;
using Umbraco.Cms.Core.Composing;

namespace UMBFY.Umbraco.Web;

/// <summary>
/// The sample developer host for #438: registers a layout of its own for a packaged component, the way a site or
/// a package of its own would. The Razor partial lives in this host at
/// <c>Views/Partials/Umbfy/Components/Hero/sample/SplitHero.cshtml</c>; the Starter Kit never writes there.
/// </summary>
public sealed class SampleCustomLayoutComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddUmbfyComponentVariant(new CustomComponentVariant(
            ComponentId: "umbfy.component.hero",
            Id: "sample.split-hero",
            Name: "Split hero (sample)",
            Description: "Shows a layout registered from code rather than overriding a packaged file."));
    }
}
