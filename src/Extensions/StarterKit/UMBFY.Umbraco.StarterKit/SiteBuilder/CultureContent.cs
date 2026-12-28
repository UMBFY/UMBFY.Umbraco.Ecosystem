using Umbraco.Cms.Core.Models;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder;

/// <summary>
/// Writes names and values the same way whether or not the website's pages vary by culture (ADR-0023). On a type
/// that varies, a value with no culture is refused and a page with no culture name cannot be saved, so everything the
/// package writes for a new page goes to the default language.
/// </summary>
internal static class CultureContent
{
    /// <summary>Sets the page's name, and its name in <paramref name="culture"/> when its type varies by culture.</summary>
    public static void SetName(IContent content, string name, string? culture)
    {
        content.Name = name;
        if (culture is not null && content.ContentType.VariesByCulture())
        {
            content.SetCultureName(name, culture);
        }
    }

    /// <summary>Sets a value, in <paramref name="culture"/> when that property varies by culture.</summary>
    public static void SetValue(IContent content, string alias, object? value, string? culture)
    {
        bool varies = content.Properties.TryGetValue(alias, out IProperty? property) && property!.PropertyType.VariesByCulture();
        content.SetValue(alias, value, varies ? culture : null);
    }

    /// <summary>Renames the page in every language it has a name in.</summary>
    public static void Rename(IContent content, Func<string?, string?> rename)
    {
        content.Name = rename(content.Name);
        if (!content.ContentType.VariesByCulture())
        {
            return;
        }

        foreach (string culture in content.AvailableCultures.ToArray())
        {
            if (rename(content.GetCultureName(culture)) is { Length: > 0 } name)
            {
                content.SetCultureName(name, culture);
            }
        }
    }
}
