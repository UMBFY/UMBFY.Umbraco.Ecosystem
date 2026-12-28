using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.StarterKit.Components.Links;

/// <summary>
/// Link kinds supported by the reusable link contract.
/// </summary>
public enum UmbfyLinkKind
{
    Internal = 0,
    External = 1,
    Media = 2,
    Anchor = 3,
}

/// <summary>
/// Validated link model for rendering. Never stores arbitrary javascript: URLs.
/// </summary>
public sealed record UmbfyLink(
    UmbfyLinkKind Kind,
    string Label,
    string? Href,
    Guid? ContentKey = null,
    Guid? MediaKey = null,
    string? Anchor = null,
    string? Query = null,
    string? Target = null,
    string? Rel = null,
    string? AriaLabel = null,
    bool IsResolved = true,
    string? FailureReason = null)
{
    public bool CanRender => IsResolved && !string.IsNullOrWhiteSpace(Href);
}

/// <summary>
/// Input DTO prior to resolution (editor / JSON shape).
/// </summary>
public sealed record UmbfyLinkInput(
    string? Label,
    string? Url = null,
    Guid? ContentKey = null,
    Guid? MediaKey = null,
    string? Anchor = null,
    string? Query = null,
    string? Target = null,
    string? AriaLabel = null,
    string? Kind = null);

/// <summary>
/// Resolves and validates links without unsafe schemes.
/// </summary>
public interface IUmbfyLinkResolver
{
    UmbfyLink Resolve(UmbfyLinkInput input);

    IReadOnlyList<UmbfyLink> ResolveMany(IEnumerable<UmbfyLinkInput> inputs);
}

public sealed class UmbfyLinkResolver : IUmbfyLinkResolver
{
    private static readonly HashSet<string> AllowedSchemes = new(StringComparer.OrdinalIgnoreCase)
    {
        "http", "https", "mailto", "tel",
    };

    private static readonly Regex AnchorPattern = new(
        "^[A-Za-z][A-Za-z0-9\\-_:.]*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public UmbfyLink Resolve(UmbfyLinkInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        string label = (input.Label ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(label))
        {
            return Failed(input, "Link label is required.");
        }

        if (input.ContentKey is Guid contentKey && contentKey != Guid.Empty)
        {
            // Absolute URL for internal content is resolved by host adapters when available;
            // unit tests and offline rendering keep a stable content-key based path.
            string href = "/umbraco/content/" + contentKey.ToString("N");
            if (!string.IsNullOrWhiteSpace(input.Anchor))
            {
                if (!AnchorPattern.IsMatch(input.Anchor))
                {
                    return Failed(input, "Unsafe anchor rejected.");
                }

                href += "#" + input.Anchor;
            }

            if (!string.IsNullOrWhiteSpace(input.Query))
            {
                href += "?" + SanitizeQuery(input.Query);
            }

            return new UmbfyLink(
                UmbfyLinkKind.Internal,
                label,
                href,
                ContentKey: contentKey,
                Anchor: input.Anchor,
                Query: input.Query,
                Target: NormalizeTarget(input.Target),
                Rel: null,
                AriaLabel: input.AriaLabel);
        }

        if (input.MediaKey is Guid mediaKey && mediaKey != Guid.Empty)
        {
            return new UmbfyLink(
                UmbfyLinkKind.Media,
                label,
                "/media/" + mediaKey.ToString("N"),
                MediaKey: mediaKey,
                Target: NormalizeTarget(input.Target),
                Rel: null,
                AriaLabel: input.AriaLabel);
        }

        if (!string.IsNullOrWhiteSpace(input.Url))
        {
            string url = input.Url.Trim();
            if (url.StartsWith('#') && AnchorPattern.IsMatch(url[1..]))
            {
                return new UmbfyLink(
                    UmbfyLinkKind.Anchor,
                    label,
                    url,
                    Anchor: url[1..],
                    AriaLabel: input.AriaLabel);
            }

            if (!Uri.TryCreate(url, UriKind.RelativeOrAbsolute, out Uri? uri))
            {
                return Failed(input, "Invalid URI.");
            }

            if (uri.IsAbsoluteUri)
            {
                if (!AllowedSchemes.Contains(uri.Scheme) ||
                    string.Equals(uri.Scheme, "javascript", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(uri.Scheme, "data", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(uri.Scheme, "vbscript", StringComparison.OrdinalIgnoreCase))
                {
                    return Failed(input, $"Unsafe URI scheme '{uri.Scheme}' rejected.");
                }

                string? target = NormalizeTarget(input.Target);
                string? rel = string.Equals(target, "_blank", StringComparison.Ordinal)
                    ? "noopener noreferrer"
                    : null;
                return new UmbfyLink(
                    UmbfyLinkKind.External,
                    label,
                    uri.AbsoluteUri,
                    Target: target,
                    Rel: rel,
                    AriaLabel: input.AriaLabel);
            }

            // Relative site path
            if (url.Contains("javascript:", StringComparison.OrdinalIgnoreCase) ||
                url.Contains("data:", StringComparison.OrdinalIgnoreCase))
            {
                return Failed(input, "Unsafe relative URL rejected.");
            }

            if (!url.StartsWith('/'))
            {
                url = "/" + url;
            }

            return new UmbfyLink(
                UmbfyLinkKind.Internal,
                label,
                url,
                Target: NormalizeTarget(input.Target),
                AriaLabel: input.AriaLabel);
        }

        return Failed(input, "No resolvable destination.");
    }

    public IReadOnlyList<UmbfyLink> ResolveMany(IEnumerable<UmbfyLinkInput> inputs) =>
        inputs.Select(Resolve).ToArray();

    private static UmbfyLink Failed(UmbfyLinkInput input, string reason) =>
        new(
            Kind: UmbfyLinkKind.External,
            Label: input.Label ?? string.Empty,
            Href: null,
            IsResolved: false,
            FailureReason: reason);

    private static string? NormalizeTarget(string? target)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            return null;
        }

        return string.Equals(target, "_blank", StringComparison.OrdinalIgnoreCase) ? "_blank" : null;
    }

    private static string SanitizeQuery(string query)
    {
        if (query.Contains('<') || query.Contains('>') || query.Contains('"') || query.Contains('\''))
        {
            throw new InvalidOperationException("Unsafe query string rejected.");
        }

        return query.TrimStart('?');
    }
}
