using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Privacy;

/// <summary>
/// Validated marketing and behaviour-analytics tags of a site (Site Settings › Marketing). They are
/// loaded by <c>umbfy-consent.js</c> only after the matching consent: Meta, Google Ads, LinkedIn and
/// TikTok need "marketing"; Clarity and Hotjar need "analytics". Never loaded in preview or on
/// test/staging domains.
/// </summary>
public sealed record UmbfyMarketingPixels(
    string? Meta,
    string? GoogleAds,
    string? LinkedIn,
    string? TikTok,
    string? Clarity,
    string? Hotjar,
    IReadOnlyList<string> Problems)
{
    public static UmbfyMarketingPixels None { get; } = new(null, null, null, null, null, null, []);

    public bool Any => Meta is not null || GoogleAds is not null || LinkedIn is not null || TikTok is not null || Clarity is not null || Hotjar is not null;
}

public static partial class UmbfyMarketingPixelsFactory
{
    public static UmbfyMarketingPixels Create(UmbfySettingsChain? values)
    {
        if (values is null)
        {
            return UmbfyMarketingPixels.None;
        }

        List<string> problems = [];
        string? Check(string alias, Regex pattern, string name, string example, Func<string, string>? normalize = null)
        {
            string? raw = values.Text(alias)?.Trim();
            if (string.IsNullOrEmpty(raw))
            {
                return null;
            }

            string value = normalize is null ? raw : normalize(raw);
            if (pattern.IsMatch(value))
            {
                return value;
            }

            problems.Add($"{name} is switched off: the ID should look like {example}.");
            return null;
        }

        return new UmbfyMarketingPixels(
            Check(SiteBuilderAliases.MetaPixelId, Digits(), "Meta Pixel", "123456789012345"),
            Check(SiteBuilderAliases.GoogleAdsId, GoogleAds(), "Google Ads", "AW-123456789", v => v.ToUpperInvariant()),
            Check(SiteBuilderAliases.LinkedInPartnerId, Digits(), "LinkedIn Insight", "1234567"),
            Check(SiteBuilderAliases.TikTokPixelId, TikTok(), "TikTok Pixel", "C4ABCDEFGHIJ1234567", v => v.ToUpperInvariant()),
            Check(SiteBuilderAliases.ClarityProjectId, Clarity(), "Microsoft Clarity", "abcd1234ef", v => v.ToLowerInvariant()),
            Check(SiteBuilderAliases.HotjarSiteId, Digits(), "Hotjar", "1234567"),
            problems);
    }

    [GeneratedRegex("^[0-9]{5,20}$", RegexOptions.CultureInvariant)]
    private static partial Regex Digits();

    [GeneratedRegex("^AW-[0-9]{6,15}$", RegexOptions.CultureInvariant)]
    private static partial Regex GoogleAds();

    [GeneratedRegex("^[A-Z0-9]{10,30}$", RegexOptions.CultureInvariant)]
    private static partial Regex TikTok();

    [GeneratedRegex("^[a-z0-9]{6,20}$", RegexOptions.CultureInvariant)]
    private static partial Regex Clarity();
}
