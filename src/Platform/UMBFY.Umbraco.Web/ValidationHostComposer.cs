using UMBFY.Umbraco.Collaboration;
using UMBFY.Umbraco.ContentGuard;
using UMBFY.Umbraco.ContentStudio;
using UMBFY.Umbraco.Core;
using UMBFY.Umbraco.EnvironmentManager;
using UMBFY.Umbraco.Hub;
using UMBFY.Umbraco.MediaOrder;
using UMBFY.Umbraco.Shared;
using UMBFY.Umbraco.StarterKit;
using Umbraco.Cms.Core.Composing;

namespace UMBFY.Umbraco.Web;

public sealed class ValidationHostComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services.AddSingleton<ValidationHostMarker>();
    }
}

public sealed class ValidationHostMarker
{
    public ValidationHostMarker(
        EcosystemDescriptor ecosystem,
        IHubModule hub,
        IMediaOrderModule mediaOrder,
        ICollaborationModule collaboration,
        IContentGuardModule contentGuard,
        IEnvironmentManagerModule environmentManager,
        IStarterKitModule starterKit,
        IContentStudioModule contentStudio)
    {
        HostName = Ensure.NotEmpty(ecosystem.Name, nameof(ecosystem.Name));
        HubPackageId = Ensure.NotEmpty(hub.PackageId, nameof(hub.PackageId));
        MediaOrderPackageId = Ensure.NotEmpty(mediaOrder.PackageId, nameof(mediaOrder.PackageId));
        CollaborationPackageId = Ensure.NotEmpty(collaboration.PackageId, nameof(collaboration.PackageId));
        ContentGuardPackageId = Ensure.NotEmpty(contentGuard.PackageId, nameof(contentGuard.PackageId));
        EnvironmentManagerPackageId = Ensure.NotEmpty(environmentManager.PackageId, nameof(environmentManager.PackageId));
        StarterKitPackageId = Ensure.NotEmpty(starterKit.PackageId, nameof(starterKit.PackageId));
        ContentStudioPackageId = Ensure.NotEmpty(contentStudio.PackageId, nameof(contentStudio.PackageId));
    }

    public string HostName { get; }

    public string HubPackageId { get; }

    public string MediaOrderPackageId { get; }

    public string CollaborationPackageId { get; }

    public string ContentGuardPackageId { get; }

    public string EnvironmentManagerPackageId { get; }

    public string StarterKitPackageId { get; }

    public string ContentStudioPackageId { get; }
}
