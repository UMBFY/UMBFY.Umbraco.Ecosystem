using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Engine;

public sealed class UmbracoElementPropertySchema : IElementPropertySchema
{
    private readonly IContentTypeService _contentTypeService;

    public UmbracoElementPropertySchema(IContentTypeService contentTypeService) =>
        _contentTypeService = contentTypeService;

    public string? GetPropertyEditorAlias(string contentTypeAlias, string propertyAlias) =>
        _contentTypeService.Get(contentTypeAlias)?
            .CompositionPropertyTypes
            .FirstOrDefault(p => p.Alias == propertyAlias)?
            .PropertyEditorAlias;
}
