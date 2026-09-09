using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;

namespace UMBFY.Umbraco.ContentGuard.Tests.Helpers;

internal sealed class TestElementPropertySchema : IElementPropertySchema
{
    private readonly Dictionary<(string ContentType, string Property), string> _editors = new();

    public TestElementPropertySchema With(string contentTypeAlias, string propertyAlias, string editorAlias)
    {
        _editors[(contentTypeAlias, propertyAlias)] = editorAlias;
        return this;
    }

    public string? GetPropertyEditorAlias(string contentTypeAlias, string propertyAlias) =>
        _editors.TryGetValue((contentTypeAlias, propertyAlias), out var editor) ? editor : null;
}
