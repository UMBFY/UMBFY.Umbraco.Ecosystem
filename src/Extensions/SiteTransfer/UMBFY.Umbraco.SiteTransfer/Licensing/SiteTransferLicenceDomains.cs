using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;

namespace UMBFY.Umbraco.SiteTransfer.Licensing;

/// <summary>
/// The sites a licence is for, by the same rules as the Starter Kit: the domain and its <c>www.</c> host, one-label test
/// hosts of it such as <c>staging.example.com</c>, and the hosts that the licence names. Development hosts need no licence.
/// The rules are here and not in Shared, because the package also runs with a Shared that is already published.
/// </summary>
internal sealed partial class SiteTransferLicenceDomains
{
    private static readonly string[] TestLabels =
        ["staging", "stage", "stg", "uat", "test", "testing", "qa", "dev", "development", "preview", "acc", "acceptance", "sandbox"];

    private readonly string[] _domains;
    private readonly string[] _hosts;
    private readonly bool _bound;

    private SiteTransferLicenceDomains(string[] domains, string[] hosts, bool bound)
    {
        _domains = domains;
        _hosts = hosts;
        _bound = bound;
    }

    /// <summary>Reads a licence that <see cref="SiteTransferLicenceProduct.Validate"/> accepted.</summary>
    public static SiteTransferLicenceDomains Read(string licence, SignedLicensePayload payload)
    {
        JsonObject? json = Payload(licence);
        string[] domains = Strings(json?["domains"]).Select(UmbfyLicenseHosts.NormalizeDomain).Where(d => d.Length > 0).ToArray();
        string[] hosts = Strings(json?["nonProductionHosts"]).Select(UmbfyLicenseHosts.Normalize).Where(h => h.Length > 0).ToArray();

        // Licences from before the portal name no domain and are for any site. A key from the portal always names one.
        return new(domains, hosts, domains.Length > 0 || hosts.Length > 0 || SiteTransferLicenceProduct.ListsEveryFeature(payload));
    }

    /// <summary>Why the licence is not for this host, or null when it is.</summary>
    public string? Refuse(string? host)
    {
        string h = UmbfyLicenseHosts.Normalize(host);
        if (!_bound || UmbfyLicenseHosts.IsDevelopment(h) || Covers(h))
        {
            return null;
        }

        string site = h.Length == 0 ? "a site without a known address" : h;
        return _domains.Length == 0
            ? "This licence names no domain."
            : $"This licence is for {string.Join(", ", _domains)}, not for {site}.";
    }

    private bool Covers(string host) =>
        host.Length > 0
        && (_domains.Any(d => host == d
                              || host == "www." + d
                              || (host.EndsWith("." + d, StringComparison.Ordinal) && IsTestLabel(host[..^(d.Length + 1)])))
            || _hosts.Any(p => p.StartsWith("*.", StringComparison.Ordinal)
                ? host.EndsWith(p[1..], StringComparison.Ordinal) && host.Length > p.Length - 1
                : host == p));

    private static bool IsTestLabel(string label)
    {
        Match match = LabelPattern().Match(label);
        return match.Success && TestLabels.Contains(match.Groups["name"].Value);
    }

    private static JsonObject? Payload(string licence)
    {
        try
        {
            string? payload = (string?)JsonNode.Parse(UmbfyLicenseKeyWriter.ToEnvelopeJson(licence))?["payload"];
            return payload is null ? null : JsonNode.Parse(UmbfyLicenseKeyWriter.Base64UrlDecode(payload)) as JsonObject;
        }
        catch (Exception ex) when (ex is JsonException or FormatException or InvalidOperationException)
        {
            return null;
        }
    }

    private static IEnumerable<string> Strings(JsonNode? node) =>
        node is JsonArray array
            ? array.Select(n => n is JsonValue v && v.TryGetValue(out string? s) ? s : null).OfType<string>()
            : [];

    [GeneratedRegex("^(?<name>[a-z]+)(?:[0-9]+|-[a-z0-9-]+)?$", RegexOptions.CultureInvariant, 100)]
    private static partial Regex LabelPattern();
}
