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
    public ValidationHostMarker(EcosystemDescriptor ecosystem, IMediaOrderModule mediaOrder)
    {
        HostName = Ensure.NotEmpty(ecosystem.Name, nameof(ecosystem.Name));
        MediaOrderPackageId = Ensure.NotEmpty(mediaOrder.PackageId, nameof(mediaOrder.PackageId));
    }

    public string HostName { get; }

    public string MediaOrderPackageId { get; }
}
