using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Registration;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;

namespace UMBFY.Umbraco.ContentStudio.AI.OpenAICompatible;

/// <summary>Registers the compatible provider with Content Studio via DI (no assembly scanning).</summary>
public sealed class CompatibleComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddContentStudioAiProvider<CompatibleContentStudioAiProvider>();
    }
}
