using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Site;
using UMBFY.Umbraco.StarterKit.Components.Tracking;

namespace UMBFY.Umbraco.StarterKit.Components.Global;

public sealed record ResolvedSocialLink(
    string PlatformId,
    UmbfyLink Link,
    string AccessibleLabel,
    string? Icon,
    ComponentTrackingMetadata Tracking)
{
    public bool CanRender => Link.CanRender;
}

public interface ISocialLinkResolver
{
    IReadOnlyList<ResolvedSocialLink> Resolve(IEnumerable<SocialLinkItem>? items);
}

public sealed class SocialLinkResolver : ISocialLinkResolver
{
    private static readonly HashSet<string> KnownPlatforms = new(StringComparer.OrdinalIgnoreCase)
    {
        "github", "linkedin", "twitter", "x", "facebook", "instagram", "youtube", "mastodon", "bluesky", "custom",
    };

    private readonly IUmbfyLinkResolver _links;

    public SocialLinkResolver(IUmbfyLinkResolver links)
    {
        _links = links;
    }

    public IReadOnlyList<ResolvedSocialLink> Resolve(IEnumerable<SocialLinkItem>? items)
    {
        if (items is null)
        {
            return Array.Empty<ResolvedSocialLink>();
        }

        List<ResolvedSocialLink> result = [];
        foreach (SocialLinkItem item in items.OrderBy(i => i.SortOrder))
        {
            string platform = string.IsNullOrWhiteSpace(item.PlatformId) ? "custom" : Sanitize(item.PlatformId);
            if (!KnownPlatforms.Contains(platform) && platform != "custom")
            {
                platform = "custom";
            }

            UmbfyLink link = _links.Resolve(item.Link);
            if (!link.CanRender)
            {
                continue;
            }

            // External social links always get noopener when opening new tab.
            if (link.Target is null && link.Kind == UmbfyLinkKind.External)
            {
                link = link with { Target = "_blank", Rel = "noopener noreferrer" };
            }

            string label = string.IsNullOrWhiteSpace(item.AccessibleLabel)
                ? (string.IsNullOrWhiteSpace(link.Label) ? platform : link.Label)
                : item.AccessibleLabel.Trim();

            result.Add(new ResolvedSocialLink(
                platform,
                link,
                label,
                string.IsNullOrWhiteSpace(item.Icon) ? platform : Sanitize(item.Icon!),
                ComponentTrackingMetadata.Disabled));
        }

        return result;
    }

    private static string Sanitize(string value)
    {
        char[] buffer = new char[value.Length];
        int n = 0;
        foreach (char c in value.Trim().ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
            {
                buffer[n++] = c;
            }
        }

        return n == 0 ? "custom" : new string(buffer, 0, n);
    }
}
