using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.PageContent;

public static class PageLinkKinds
{
    /// <summary>A link with its own words, to a page or to a web address.</summary>
    public const string Link = "link";

    /// <summary>A reference to a page of this site.</summary>
    public const string Page = "page";
}

/// <summary>A link or page picker in a block that a reviewer can fill. See <see cref="PageLinkKinds"/>.</summary>
public sealed record PageContentLink(
    string Alias,
    string Name,
    bool Mandatory,
    bool VariesByCulture,
    Guid DataTypeKey,
    string EditorAlias,
    string Kind);

/// <summary>Where the reviewer wants one link to go: a page of this site, or a web address.</summary>
public sealed record PageContentLinkChoice
{
    public const int MaxTextLength = 200;
    public const int MaxUrlLength = 2_000;

    public string SectionId { get; init; } = string.Empty;
    public string Slot { get; init; } = string.Empty;
    public Guid? DocumentKey { get; init; }
    public string? Url { get; init; }

    /// <summary>The words visitors click. Empty means the name of the page.</summary>
    public string? Text { get; init; }
}

/// <summary>One place for a link in the written page, with what could go there. Slots are named as in <see cref="PagePictures"/>.</summary>
public sealed record PageLinkSlot
{
    public required string SectionId { get; init; }
    public required string Slot { get; init; }
    public required string Name { get; init; }
    public required bool Mandatory { get; init; }
    public required string Kind { get; init; }

    /// <summary>The words the AI proposes for the link.</summary>
    public required string Text { get; init; }

    public IReadOnlyList<PageLinkSuggestion> Suggestions { get; init; } = [];
}

public sealed record PageLinkSuggestion(Guid DocumentKey, string Name);

/// <summary>A checked choice. Exactly one of <see cref="DocumentKey"/> and <see cref="Url"/> is set.</summary>
public sealed record PageLinkValue(Guid? DocumentKey, string? Url, string Text);

public static class PageLinks
{
    /// <summary>
    /// The kind of link this field takes, or null when it is not one a reviewer can fill here, for example a picker for
    /// members.
    /// </summary>
    public static string? KindOf(ComponentPropertyIntelligence property)
    {
        ArgumentNullException.ThrowIfNull(property);
        return property switch
        {
            { Supported: false } => null,
            { Kind: PropertyEditorKind.MultiUrlPicker } => PageLinkKinds.Link,
            { PropertyEditorAlias: global::Umbraco.Cms.Core.Constants.PropertyEditors.Aliases.ContentPicker } => PageLinkKinds.Page,
            { PropertyEditorAlias: global::Umbraco.Cms.Core.Constants.PropertyEditors.Aliases.MultiNodeTreePicker, Constraints.PicksPages: true } =>
                PageLinkKinds.Page,
            _ => null,
        };
    }

    /// <summary>Every place for a link in a section, and the text next to each one.</summary>
    public static IEnumerable<(string Slot, PageContentLink Link, IReadOnlyList<PageContentValue> Text)> Slots(
        PageContentFieldPlan plan,
        IReadOnlyList<PageContentValue> values)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return PagePictures.Places(plan.Fields, values, plan.Links, f => f.ItemLinks, l => l.Alias);
    }

    /// <summary>
    /// The address as it will be stored, or null when a visitor could not follow it or it could run script: only web, mail and
    /// phone addresses, and places on this site.
    /// </summary>
    public static string? SafeUrl(string? url)
    {
        string address = url?.Trim() ?? string.Empty;
        if (address.Length is 0 or > PageContentLinkChoice.MaxUrlLength || address.Any(c => char.IsControl(c) || char.IsWhiteSpace(c) || c == '\\'))
            return null;
        if (address[0] == '#' || (address[0] == '/' && !address.StartsWith("//", StringComparison.Ordinal)))
            return address;
        return Uri.TryCreate(address, UriKind.Absolute, out Uri? uri) && uri.Scheme is ("http" or "https" or "mailto" or "tel")
            ? address
            : null;
    }
}
