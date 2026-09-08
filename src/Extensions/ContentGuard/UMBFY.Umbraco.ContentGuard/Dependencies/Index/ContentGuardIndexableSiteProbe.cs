using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

/// <summary>
/// Lightweight probe for whether the Umbraco site has content/media that should be indexed.
/// Used to detect "empty Ready" false positives after install on existing sites.
/// </summary>
public interface IContentGuardIndexableSiteProbe
{
    bool HasIndexableSources();
}

public sealed class UmbracoContentGuardIndexableSiteProbe : IContentGuardIndexableSiteProbe
{
    private readonly IContentService _contentService;
    private readonly IMediaService _mediaService;

    public UmbracoContentGuardIndexableSiteProbe(IContentService contentService, IMediaService mediaService)
    {
        _contentService = contentService;
        _mediaService = mediaService;
    }

    public bool HasIndexableSources()
    {
        // Root presence is enough — cheap and avoids a full tree walk on every startup.
        if (_contentService.GetRootContent().Any())
            return true;
        if (_mediaService.GetRootMedia().Any())
            return true;
        return false;
    }
}
