using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Registration;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;

namespace UMBFY.Umbraco.ContentStudio.AI.OpenAI;

/// <summary>Registers the OpenAI provider with Content Studio via DI (no assembly scanning).</summary>
public sealed class OpenAiComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddContentStudioAiProvider<OpenAiContentStudioAiProvider>();
        builder.Services.AddContentStudioAiProviderHost(OpenAiProviderConstants.OfficialHost);
    }
}
