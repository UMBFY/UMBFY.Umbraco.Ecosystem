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
    private static readonly ConcurrentDictionary<(Type, string), PropertyInfo?> Properties = new();

    /// <summary>The comma separated id path, e.g. <c>-1,1060,1075</c> (read by name: its interface moved in 18).</summary>
    public static string Path(IPublishedContent content) =>
        Properties.GetOrAdd(
                (content.GetType(), "Path"),
                static key => key.Item1.GetProperty(key.Item2, BindingFlags.Public | BindingFlags.Instance))
            ?.GetValue(content) as string ?? string.Empty;

    /// <summary>The published name of a document (read by name: the member's interface differs between versions).</summary>
    public static string? PublishName(global::Umbraco.Cms.Core.Models.IContent content) =>
        Properties.GetOrAdd(
                (content.GetType(), "PublishName"),
                static key => key.Item1.GetProperty(key.Item2, BindingFlags.Public | BindingFlags.Instance))
            ?.GetValue(content) as string;

    /// <summary>
    /// The cultures the content is published in (empty for invariant content). Read by name: the member's
    /// interface differs between Umbraco versions.
    /// </summary>
    public static IReadOnlyList<string> Cultures(IPublishedContent content)
    {
        object? value = Properties.GetOrAdd(
                (content.GetType(), "Cultures"),
                static key => key.Item1.GetProperty(key.Item2, BindingFlags.Public | BindingFlags.Instance))
            ?.GetValue(content);
        return value is System.Collections.IDictionary map
            ? map.Keys.OfType<string>().Where(c => c.Length > 0).ToArray()
            : value is IEnumerable<string> keys ? keys.ToArray()
            : value is System.Collections.IEnumerable pairs
                ? pairs.Cast<object>().Select(p => p.GetType().GetProperty("Key")?.GetValue(p) as string).OfType<string>().Where(c => c.Length > 0).ToArray()
                : [];
    }

    /// <summary>Integer id (on <c>IPublishedContent</c> in 17, <c>IPublishedElement</c> in 18).</summary>
    public static int Id(IPublishedContent content) => Read<int>(content, "Id");

    /// <summary>The template assigned to the document, or null (read by name: the member's interface differs between versions).</summary>
    public static int? TemplateId(IPublishedContent content) =>
        Properties.GetOrAdd(
                (content.GetType(), "TemplateId"),
                static key => key.Item1.GetProperty(key.Item2, BindingFlags.Public | BindingFlags.Instance))
            ?.GetValue(content) as int?;

    /// <summary>Creation date, or null when unknown (read by name: it moved to a base interface in 18).</summary>
    public static DateTime? CreateDate(IPublishedContent content) =>
        Properties.GetOrAdd(
                (content.GetType(), "CreateDate"),
                static key => key.Item1.GetProperty(key.Item2, BindingFlags.Public | BindingFlags.Instance))
            ?.GetValue(content) is DateTime value && value.Year > 1 ? value : null;

    /// <summary><c>IContent.Published</c> (moved to a base interface in 18).</summary>
    public static bool IsPublished(global::Umbraco.Cms.Core.Models.IContent content) => Read<bool>(content, "Published");

    /// <summary><c>IContent.Edited</c>: the draft differs from the published version (moved in 18).</summary>
    public static bool HasDraftChanges(global::Umbraco.Cms.Core.Models.IContent content) => Read<bool>(content, "Edited");

    private static T Read<T>(object instance, string name)
        where T : struct
    {
        PropertyInfo? property = Properties.GetOrAdd(
            (instance.GetType(), name),
            static key => key.Item1.GetProperty(key.Item2, BindingFlags.Public | BindingFlags.Instance));
        return property?.GetValue(instance) is T value
            ? value
            : throw new InvalidOperationException($"{instance.GetType().Name}.{name} is not available.");
    }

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
