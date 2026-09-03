using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.ContentGuard.Configuration;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;

namespace UMBFY.Umbraco.ContentGuard.Composers;

public sealed class ContentGuardComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services
            .AddOptions<ContentGuardOptions>()
            .Bind(builder.Config.GetSection(ContentGuardOptions.SectionName))
            .ValidateOnStart();

        builder.Services.AddSingleton<IContentGuardModule, ContentGuardModule>();
    }
}
