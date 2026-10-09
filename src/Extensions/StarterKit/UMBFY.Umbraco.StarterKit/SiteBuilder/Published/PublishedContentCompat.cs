using System.Collections.Concurrent;
using System.Reflection;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Published;

/// <summary>
/// Version-safe access to published content members. Umbraco 18 moved <c>Id</c>, <c>Name</c>,
/// <c>CreateDate</c> etc. from <see cref="IPublishedContent"/> to <see cref="IPublishedElement"/>,
/// so a package compiled against 17 must not call them directly (MissingMethodException on 18).
/// Only members/extensions with identical signatures in 17 and 18 are used here.
/// </summary>
public static class PublishedContentCompat
{
    /// <summary>Display name in the current culture.</summary>
    public static string DisplayName(IPublishedContent content) =>
        FriendlyPublishedContentExtensions.Name(content, null) ?? string.Empty;

    /// <summary>Identity comparison via <see cref="IPublishedElement.Key"/> (stable across versions).</summary>
    public static bool SameAs(IPublishedContent a, IPublishedContent b) => a.Key == b.Key;

    private static readonly ConcurrentDictionary<Type, PropertyInfo?> UpdateDateProperties = new();

    /// <summary>
    /// Last update date, read from the runtime type (the member lives on a different interface in
    /// 17 and 18, so it is looked up by name instead of being bound at compile time).
    /// </summary>
    public static DateTime? UpdateDate(IPublishedContent content)
    {
        PropertyInfo? property = UpdateDateProperties.GetOrAdd(
            content.GetType(),
            static type => type.GetProperty("UpdateDate", BindingFlags.Public | BindingFlags.Instance));
        try
        {
            return property?.GetValue(content) is DateTime value && value.Year > 1 ? value : null;
        }
        catch (Exception ex) when (ex is TargetInvocationException or InvalidOperationException)
        {
            return null;
        }
    }
}
