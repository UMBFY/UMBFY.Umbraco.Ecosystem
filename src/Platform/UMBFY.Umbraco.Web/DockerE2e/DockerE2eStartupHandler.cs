using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.Web.DockerE2e;

public sealed class DockerE2eStartupHandler : INotificationAsyncHandler<UmbracoApplicationStartedNotification>, INotificationAsyncHandler<UnattendedInstallNotification>
{
    private readonly DockerE2eSchemaService _schema;

    public DockerE2eStartupHandler(DockerE2eSchemaService schema) => _schema = schema;

    public Task HandleAsync(UmbracoApplicationStartedNotification notification, CancellationToken cancellationToken) =>
        _schema.SeedIfEnabledAsync(cancellationToken);

    public Task HandleAsync(UnattendedInstallNotification notification, CancellationToken cancellationToken) =>
        _schema.SeedIfEnabledAsync(cancellationToken);
}
