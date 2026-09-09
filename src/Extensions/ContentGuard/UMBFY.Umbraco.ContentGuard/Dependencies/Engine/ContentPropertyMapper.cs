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
        var values = new List<DependencyScanValue>();

        foreach (var v in property.Values)
        {
            var raw = CoalesceRaw(v.EditedValue, v.PublishedValue);
            // Some document-store loads expose culture rows before values are hydrated.
            if (!IsMeaningful(raw))
            {
                raw = variesByCulture && !string.IsNullOrWhiteSpace(v.Culture)
                    ? property.GetValue(v.Culture)
                    : property.GetValue();
            }

            if (IsMeaningful(raw))
                values.Add(new DependencyScanValue(v.Culture, raw));
        }

        if (values.Count == 0)
        {
            var fallback = property.GetValue();
            if (IsMeaningful(fallback))
                values.Add(new DependencyScanValue(null, fallback));
        }

        return new DependencyScanProperty(
            property.Alias,
            property.PropertyType.PropertyEditorAlias,
            values,
            variesByCulture);
    }

    /// <summary>
    /// Prefer a non-empty edited value, otherwise published. Empty strings must not
    /// mask a populated published value during rebuild enumeration.
    /// </summary>
    internal static object? CoalesceRaw(object? edited, object? published)
    {
        if (IsMeaningful(edited))
            return edited;
        if (IsMeaningful(published))
            return published;
        return null;
    }

    internal static bool IsMeaningful(object? value) =>
        value is not null && (value is not string s || !string.IsNullOrWhiteSpace(s));
}
