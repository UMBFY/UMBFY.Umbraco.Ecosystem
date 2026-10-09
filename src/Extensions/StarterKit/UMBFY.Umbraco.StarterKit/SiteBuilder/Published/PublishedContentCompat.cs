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
}
