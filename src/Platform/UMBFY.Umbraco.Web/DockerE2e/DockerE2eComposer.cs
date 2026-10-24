using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.Web.DockerE2e;

public sealed class DockerE2eComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services.AddScoped<DockerE2eSchemaService>();
        builder.AddNotificationAsyncHandler<UmbracoApplicationStartedNotification, DockerE2eStartupHandler>();
        builder.AddNotificationAsyncHandler<UnattendedInstallNotification, DockerE2eStartupHandler>();
    }
}
