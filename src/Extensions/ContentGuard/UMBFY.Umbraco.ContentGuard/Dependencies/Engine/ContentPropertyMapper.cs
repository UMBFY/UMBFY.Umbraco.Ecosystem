using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Engine;

internal static class ContentPropertyMapper
{
    public static DependencyScanRequest Map(IContentBase content)
    {
        var properties = content.Properties
            .Select(MapProperty)
            .ToList();

        return new DependencyScanRequest(content.Key, properties);
    }

    private static DependencyScanProperty MapProperty(IProperty property)
    {
        var variesByCulture = property.PropertyType.Variations.HasFlag(ContentVariation.Culture);
        var values = property.Values
            .Select(v => new DependencyScanValue(v.Culture, v.EditedValue ?? v.PublishedValue))
            .ToList();

        if (values.Count == 0)
            values.Add(new DependencyScanValue(null, property.GetValue()));

        return new DependencyScanProperty(
            property.Alias,
            property.PropertyType.PropertyEditorAlias,
            values,
            variesByCulture);
    }
}
