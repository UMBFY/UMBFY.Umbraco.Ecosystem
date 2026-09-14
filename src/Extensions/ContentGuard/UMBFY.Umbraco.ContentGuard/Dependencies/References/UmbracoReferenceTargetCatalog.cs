using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

public sealed class UmbracoReferenceTargetCatalog : IReferenceTargetCatalog
{
    private readonly IContentService _contentService;
    private readonly IMediaService _mediaService;

    public UmbracoReferenceTargetCatalog(IContentService contentService, IMediaService mediaService)
    {
        _contentService = contentService;
        _mediaService = mediaService;
    }

    public bool ContentExists(Guid key) => _contentService.GetById(key) is not null;
    public bool MediaExists(Guid key) => _mediaService.GetById(key) is not null;
}
