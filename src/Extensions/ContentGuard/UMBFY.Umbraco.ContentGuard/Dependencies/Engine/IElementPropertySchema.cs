namespace UMBFY.Umbraco.ContentGuard.Dependencies.Engine;

public interface IElementPropertySchema
{
    string? GetPropertyEditorAlias(string contentTypeAlias, string propertyAlias);
}
