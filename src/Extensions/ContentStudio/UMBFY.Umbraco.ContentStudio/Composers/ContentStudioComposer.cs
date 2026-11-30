using Microsoft.Extensions.DependencyInjection.Extensions;
using UMBFY.Umbraco.ContentStudio.HubDiagnostics;
using UMBFY.Umbraco.ContentStudio.HubRegistration;
using UMBFY.Umbraco.Shared.DependencyInjection;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;

namespace UMBFY.Umbraco.ContentStudio.Composers;

public sealed class ContentStudioComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton<IContentStudioModule, ContentStudioModule>();
        builder.Services.AddUmbfyPackage<ContentStudioUmbfyPackage>();
        builder.Services.AddUmbfyPackageDiagnosticsProvider<ContentStudioDiagnosticsProvider>();
    }
}
