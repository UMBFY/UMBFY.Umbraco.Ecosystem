using System.Text.RegularExpressions;

using UMBFY.Umbraco.Shared.Licensing.Entitlements;

namespace UMBFY.Umbraco.StarterKit.Licensing;

/// <summary>Which kind of host a request is on, as far as a licence is concerned.</summary>
public enum UmbfyHostKind
{
    /// <summary>Not covered by the licence.</summary>
    None = 0,

    /// <summary>The licensed domain itself or its <c>www.</c> host.</summary>
    Production = 1,

    /// <summary>A staging, UAT, test or preview host of the licensed domain, or a non-production host named in the licence.</summary>
    NonProduction = 2,
}

/// <summary>
/// 0.99: the host rules of a domain licence. A licence for <c>example.com</c> covers <c>example.com</c> and
/// <c>www.example.com</c> (production) and one-label non-production subdomains such as <c>staging.example.com</c>,
/// <c>uat.example.com</c>, <c>test2.example.com</c> or <c>preview-eu.example.com</c>. Local development hosts
/// (localhost, <c>*.localhost</c>, <c>*.local</c>, <c>*.test</c>, loopback addresses) need no licence and get every feature.
/// </summary>
public static partial class UmbfyLicenceHosts
{
    /// <summary>First labels that mark a non-production subdomain (optionally followed by digits or "-something").</summary>
    public static IReadOnlyList<string> NonProductionLabels { get; } =
        ["staging", "stage", "stg", "uat", "test", "testing", "qa", "dev", "development", "preview", "acc", "acceptance", "sandbox"];

    /// <summary>Lower-case ASCII host without port or trailing dot; empty for nothing usable.</summary>
    public static string Normalize(string? host) => UmbfyLicenseHosts.Normalize(host);

    /// <summary>A licensed domain as written by the issuer: the bare domain without <c>www.</c> or <c>*.</c>.</summary>
    public static string NormalizeDomain(string? domain) => UmbfyLicenseHosts.NormalizeDomain(domain);

    /// <summary>Local development hosts: every feature, no licence needed.</summary>
    public static bool IsDevelopment(string? host) => UmbfyLicenseHosts.IsDevelopment(host);

    /// <summary>How a licence for <paramref name="domains"/> (plus <paramref name="nonProductionHosts"/>) covers <paramref name="host"/>.</summary>
    public static UmbfyHostKind Classify(string? host, IEnumerable<string> domains, IEnumerable<string>? nonProductionHosts = null)
    {
        string h = Normalize(host);
        if (h.Length == 0)
        {
            return UmbfyHostKind.None;
        }

        foreach (string raw in domains)
        {
            string domain = NormalizeDomain(raw);
            if (domain.Length == 0)
            {
                continue;
            }

            if (h == domain || h == "www." + domain)
            {
                return UmbfyHostKind.Production;
            }

            if (h.EndsWith("." + domain, StringComparison.Ordinal) && IsNonProductionLabel(h[..^(domain.Length + 1)]))
            {
                return UmbfyHostKind.NonProduction;
            }
        }

        foreach (string raw in nonProductionHosts ?? [])
        {
            string pattern = Normalize(raw);
            if (pattern.Length == 0)
            {
                continue;
            }

            bool match = pattern.StartsWith("*.", StringComparison.Ordinal)
                ? h.EndsWith(pattern[1..], StringComparison.Ordinal) && h.Length > pattern.Length - 1
                : h == pattern;
            if (match)
            {
                return UmbfyHostKind.NonProduction;
            }
        }

        return UmbfyHostKind.None;
    }

    /// <summary>True for one DNS label such as "staging", "uat2" or "preview-eu" (not "shop" or "staging.eu").</summary>
    public static bool IsNonProductionLabel(string label)
    {
        Match match = LabelPattern().Match(label);
        return match.Success && NonProductionLabels.Contains(match.Groups["name"].Value);
    }

    [GeneratedRegex("^(?<name>[a-z]+)(?:[0-9]+|-[a-z0-9-]+)?$", RegexOptions.CultureInvariant, 100)]
    private static partial Regex LabelPattern();
}
