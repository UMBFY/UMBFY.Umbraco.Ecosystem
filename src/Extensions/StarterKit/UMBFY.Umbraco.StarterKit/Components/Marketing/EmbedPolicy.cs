using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Core;

namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>The result of checking an editor's embed address: the frame address, or why it is not shown.</summary>
public sealed record EmbedSource(string? Url, string? Host, string? Rejection)
{
    public bool Allowed => Url is not null;

    public static EmbedSource Reject(string reason, string? host = null) => new(null, host, reason);
}

/// <summary>Decides which addresses the Safe Embed block (0.97) may put in a frame.</summary>
public interface IUmbfyEmbedPolicy
{
    /// <summary>
    /// Checks what an editor pasted: an address, or a provider's embed code (only its iframe <c>src</c> is used, every
    /// other attribute and any script is dropped).
    /// </summary>
    EmbedSource Evaluate(string? input);
}

/// <summary>
/// Safe Embed allow-list: an <c>https</c> address without credentials, on an approved host
/// (<see cref="StarterKitEmbedOptions"/>). Host patterns are exact ("calendly.com") or "*.example.com" for sub-domains.
/// </summary>
public sealed partial class UmbfyEmbedPolicy : IUmbfyEmbedPolicy
{
    private const int MaxLength = 2048;
    private readonly Func<IEnumerable<string>> _hosts;

    public UmbfyEmbedPolicy(IOptions<StarterKitOptions> options)
        : this(() => options.Value.Embed.EffectiveHosts)
    {
    }

    private UmbfyEmbedPolicy(Func<IEnumerable<string>> hosts) => _hosts = hosts;

    /// <summary>The default policy: the built-in approved hosts only.</summary>
    public static UmbfyEmbedPolicy Defaults { get; } = ForHosts(StarterKitEmbedOptions.DefaultHosts);

    /// <summary>A policy over a fixed list of host patterns (tests, tools).</summary>
    public static UmbfyEmbedPolicy ForHosts(IEnumerable<string> hosts)
    {
        string[] list = hosts.ToArray();
        return new UmbfyEmbedPolicy(() => list);
    }

    public EmbedSource Evaluate(string? input)
    {
        string? raw = ExtractAddress(input);
        if (raw is null)
        {
            return EmbedSource.Reject("No address. Paste the address of the page to embed, or the provider's embed code.");
        }

        if (raw.Length > MaxLength || !Uri.TryCreate(raw, UriKind.Absolute, out Uri? uri))
        {
            return EmbedSource.Reject("The address is not a valid web address.");
        }

        if (uri.Scheme != Uri.UriSchemeHttps)
        {
            return EmbedSource.Reject("Only https addresses can be embedded.", uri.Host);
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            return EmbedSource.Reject("Addresses with a user name or password cannot be embedded.", uri.Host);
        }

        string host = uri.IdnHost.ToLowerInvariant();
        if (!IsApproved(host))
        {
            return EmbedSource.Reject(
                host + " is not an approved embed host. A developer can add it to UMBFY:StarterKit:Embed:AllowedHosts in appsettings.",
                host);
        }

        return new EmbedSource(uri.AbsoluteUri, host, null);
    }

    /// <summary>True when the host matches an approved pattern.</summary>
    public bool IsApproved(string host) =>
        _hosts().Any(pattern => Matches(pattern.Trim().ToLowerInvariant(), host));

    private static bool Matches(string pattern, string host) =>
        pattern.StartsWith("*.", StringComparison.Ordinal)
            ? host.EndsWith(pattern[1..], StringComparison.Ordinal) && host.Length > pattern.Length - 1
            : pattern.Length > 0 && string.Equals(pattern, host, StringComparison.Ordinal);

    /// <summary>The address in what the editor pasted: the text itself, or the <c>src</c> of the first iframe in embed code.</summary>
    internal static string? ExtractAddress(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        string text = input.Trim();
        if (text.Contains('<', StringComparison.Ordinal))
        {
            Match iframe = IframeSrc().Match(text);
            return iframe.Success ? WebUtility.HtmlDecode(iframe.Groups["src"].Value).Trim() : null;
        }

        return text.Any(char.IsWhiteSpace) ? null : text;
    }

    [GeneratedRegex("<iframe\\b[^>]*?\\ssrc\\s*=\\s*([\"'])(?<src>[^\"'<>]*)\\1", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 200)]
    private static partial Regex IframeSrc();
}
