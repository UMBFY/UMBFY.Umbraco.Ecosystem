using UMBFY.Umbraco.Collaboration;
using UMBFY.Umbraco.ContentGuard;
using UMBFY.Umbraco.Core;
using UMBFY.Umbraco.MediaOrder;
using UMBFY.Umbraco.Shared;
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
        IMediaOrderModule mediaOrder,
        ICollaborationModule collaboration,
        IContentGuardModule contentGuard)
    {
        HostName = Ensure.NotEmpty(ecosystem.Name, nameof(ecosystem.Name));
        MediaOrderPackageId = Ensure.NotEmpty(mediaOrder.PackageId, nameof(mediaOrder.PackageId));
        CollaborationPackageId = Ensure.NotEmpty(collaboration.PackageId, nameof(collaboration.PackageId));
        ContentGuardPackageId = Ensure.NotEmpty(contentGuard.PackageId, nameof(contentGuard.PackageId));
    }

    public string HostName { get; }

    public string MediaOrderPackageId { get; }

    public string CollaborationPackageId { get; }

    public string ContentGuardPackageId { get; }
}
