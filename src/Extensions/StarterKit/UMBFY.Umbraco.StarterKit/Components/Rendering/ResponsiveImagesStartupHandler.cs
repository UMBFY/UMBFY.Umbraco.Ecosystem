using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Media;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.StarterKit.Components.Rendering;

/// <summary>
/// Points <see cref="ResponsiveImages"/> at Umbraco's image URL generator, so <c>srcset</c> widths are signed when the
/// site uses an imaging HMAC key (otherwise ImageSharp answers 400 and browsers show a broken image).
/// </summary>
public sealed class ResponsiveImagesStartupHandler : INotificationHandler<UmbracoApplicationStartingNotification>
{
    private readonly IImageUrlGenerator _generator;

    public ResponsiveImagesStartupHandler(IImageUrlGenerator generator) => _generator = generator;

    public void Handle(UmbracoApplicationStartingNotification notification) =>
        ResponsiveImages.UseUrlGenerator((url, width) => _generator.GetImageUrl(new ImageUrlGenerationOptions(url) { Width = width }));
}
