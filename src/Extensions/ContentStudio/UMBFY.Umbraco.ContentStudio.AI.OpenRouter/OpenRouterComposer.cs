using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Registration;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;

namespace UMBFY.Umbraco.ContentStudio.AI.OpenRouter;

/// <summary>Registers the OpenRouter provider and the fixed address of the service (ADR-0030).</summary>
public sealed class OpenRouterComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddContentStudioAiProvider<OpenRouterContentStudioAiProvider>();
        builder.Services.AddContentStudioAiProviderHost(OpenRouterProviderConstants.Host);
    }
}
