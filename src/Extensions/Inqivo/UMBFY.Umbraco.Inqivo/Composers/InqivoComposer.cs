using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;

namespace UMBFY.Umbraco.Inqivo.Composers;

/// <summary>Registers the Inqivo foundation on Umbraco 17 and 18.</summary>
public sealed class InqivoComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddInqivoFoundation();
    }
}
