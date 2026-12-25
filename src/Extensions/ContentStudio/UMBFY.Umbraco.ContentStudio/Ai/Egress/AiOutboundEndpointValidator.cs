using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Registration;

namespace UMBFY.Umbraco.ContentStudio.Ai.Egress;

/// <summary>
/// SSRF gate for administrator-supplied provider endpoints (patterns from Environment Manager's
/// <c>RemoteEndpointValidator</c>, tightened for AI egress): HTTPS only, no userinfo, deployment allowlist with explicit
/// ports, metadata and link-local always blocked, private networks and loopback only behind explicit deployment flags.
/// Hostnames are re-checked against resolved addresses at connect time (<see cref="AiEgressConnectionGuard"/>).
/// </summary>
public sealed class AiOutboundEndpointValidator
{
    private static readonly string[] BlockedHostNames =
    [
        "metadata",
        "metadata.google.internal",
        "metadata.goog",
        "instance-data",
        "instance-data.ec2.internal",
        "metadata.azure.com",
    ];

    private readonly IOptionsMonitor<ContentStudioAiOptions> _options;
    private readonly HashSet<string> _providerHosts;

    public AiOutboundEndpointValidator(
        IOptionsMonitor<ContentStudioAiOptions> options,
        IEnumerable<AiProviderHost>? providerHosts = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _providerHosts = (providerHosts ?? []).Select(h => h.Host).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Validates a connection base URL (no query or fragment; path allowed).</summary>
    public AiEndpointValidationResult ValidateEndpoint(string? endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
            return AiEndpointValidationResult.Fail("An endpoint base URL is required.");
        if (endpoint.Length > ContentStudioAiConstants.MaxEndpointLength)
            return AiEndpointValidationResult.Fail("The endpoint URL is too long.");
        if (!Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out Uri? uri))
            return AiEndpointValidationResult.Fail("The endpoint must be an absolute URL.");

        if (!string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            return AiEndpointValidationResult.Fail("The endpoint base URL must not contain a query string or fragment.");

        return Validate(uri);
    }

    /// <summary>Validates an outbound request URI (query allowed, credentials in the URL never).</summary>
    public AiEndpointValidationResult Validate(Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri)
            return AiEndpointValidationResult.Fail("The endpoint must be an absolute URL.");

        if (!string.IsNullOrEmpty(uri.UserInfo))
            return AiEndpointValidationResult.Fail("Credentials embedded in the URL are not allowed.");

        string host = NormalizeHost(uri.IdnHost);
        if (host.Length == 0 || IsBlockedHostName(host))
            return AiEndpointValidationResult.Fail("The endpoint host is not allowed.");

        ContentStudioAiOptions options = _options.CurrentValue;
        bool loopbackHost = IsLoopbackHost(host);
        if (loopbackHost && !options.AllowLocalOllamaEndpoints)
            return AiEndpointValidationResult.Fail(
                "Loopback endpoints are blocked unless UMBFY:ContentStudio:Ai:AllowLocalOllamaEndpoints is enabled.");

        if (uri.Scheme == Uri.UriSchemeHttp)
        {
            if (!loopbackHost)
                return AiEndpointValidationResult.Fail("Only HTTPS endpoints are allowed.");
        }
        else if (uri.Scheme != Uri.UriSchemeHttps)
        {
            return AiEndpointValidationResult.Fail("Only HTTPS endpoints are allowed.");
        }

        if (IPAddress.TryParse(host, out IPAddress? literal))
        {
            AiEndpointValidationResult literalResult = ValidateResolvedAddress(literal, host);
            if (!literalResult.IsValid)
                return literalResult;
        }

        if (!IsHostAllowlisted(host, uri.Port, uri.Scheme))
            return AiEndpointValidationResult.Fail(
                $"The endpoint host '{host}' (port {uri.Port.ToString(CultureInfo.InvariantCulture)}) is not in the deployment allowlist.");

        return AiEndpointValidationResult.Ok(uri, host);
    }

    /// <summary>
    /// Validates one resolved address for <paramref name="requestHost"/>. Loopback is accepted only when the requested
    /// host itself is a loopback name and local endpoints are enabled, so a public name re-pointed at 127.0.0.1 fails.
    /// </summary>
    public AiEndpointValidationResult ValidateResolvedAddress(IPAddress address, string requestHost)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        ContentStudioAiOptions options = _options.CurrentValue;
        if (IPAddress.IsLoopback(address))
        {
            return options.AllowLocalOllamaEndpoints && IsLoopbackHost(NormalizeHost(requestHost))
                ? AiEndpointValidationResult.Ok(null, requestHost)
                : AiEndpointValidationResult.Fail("The endpoint resolves to a loopback address, which is not allowed.");
        }

        if (IsAlwaysBlocked(address))
            return AiEndpointValidationResult.Fail(
                "The endpoint resolves to a blocked address (metadata, link-local, multicast, reserved or unspecified).");

        if (IsPrivate(address) && !options.AllowPrivateNetworkEndpoints)
            return AiEndpointValidationResult.Fail(
                "The endpoint resolves to a private-network address, which is blocked unless "
                + "UMBFY:ContentStudio:Ai:AllowPrivateNetworkEndpoints is enabled.");

        return AiEndpointValidationResult.Ok(null, requestHost);
    }

    public bool IsHostAllowlisted(string host, int port, string scheme)
    {
        host = NormalizeHost(host);
        if (port == 443
            && string.Equals(scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            && _options.CurrentValue.AllowProviderPackageHosts
            && _providerHosts.Contains(host))
        {
            return true;
        }

        int defaultPort = string.Equals(scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ? 80 : 443;
        foreach (string raw in _options.CurrentValue.AllowedOutboundHosts ?? [])
        {
            if (!TryParseEntry(raw, out string entryHost, out int? entryPort))
                continue;

            if ((entryPort ?? defaultPort) != port)
                continue;

            if (entryHost.StartsWith("*.", StringComparison.Ordinal))
            {
                string suffix = entryHost[1..];
                if (host.Length > suffix.Length && host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    return true;
                continue;
            }

            if (string.Equals(entryHost, host, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public static bool IsLoopbackHost(string host)
    {
        host = NormalizeHost(host);
        if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
            return true;
        return IPAddress.TryParse(host, out IPAddress? ip) && IPAddress.IsLoopback(ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip);
    }

    internal static string NormalizeHost(string? host) =>
        (host ?? string.Empty).Trim().Trim('[', ']').TrimEnd('.').ToLowerInvariant();

    private static bool IsBlockedHostName(string host) =>
        BlockedHostNames.Any(b => string.Equals(host, b, StringComparison.OrdinalIgnoreCase)
                                  || host.EndsWith("." + b, StringComparison.OrdinalIgnoreCase));

    private static bool TryParseEntry(string? raw, out string host, out int? port)
    {
        host = string.Empty;
        port = null;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        string entry = raw.Trim();
        if (entry.StartsWith('['))
        {
            int close = entry.IndexOf(']', StringComparison.Ordinal);
            if (close < 0)
                return false;
            host = NormalizeHost(entry[1..close]);
            string rest = entry[(close + 1)..];
            if (rest.StartsWith(':') && int.TryParse(rest[1..], NumberStyles.None, CultureInfo.InvariantCulture, out int p6))
                port = p6;
            return host.Length > 0;
        }

        int colon = entry.IndexOf(':', StringComparison.Ordinal);
        if (colon > 0 && colon == entry.LastIndexOf(':'))
        {
            if (!int.TryParse(entry[(colon + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out int p))
                return false;
            port = p;
            entry = entry[..colon];
        }

        host = entry.StartsWith("*.", StringComparison.Ordinal) ? "*." + NormalizeHost(entry[2..]) : NormalizeHost(entry);
        return host.Length > 0;
    }

    private static bool IsAlwaysBlocked(IPAddress ip)
    {
        if (ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any) || ip.Equals(IPAddress.Broadcast))
            return true;

        byte[] b = ip.GetAddressBytes();
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            return b[0] == 0                                   // 0.0.0.0/8
                   || (b[0] == 169 && b[1] == 254)             // link-local incl. 169.254.169.254 metadata
                   || (b[0] == 100 && b[1] == 100 && b[2] == 100 && b[3] == 200) // Alibaba metadata
                   || b[0] >= 224;                             // multicast + reserved
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return ip.IsIPv6LinkLocal
                   || ip.IsIPv6Multicast
                   || (b[0] == 0xfd && b[1] == 0x00 && b[2] == 0x0e && b[3] == 0xc2); // fd00:ec2::/32 metadata
        }

        return true;
    }

    private static bool IsPrivate(IPAddress ip)
    {
        byte[] b = ip.GetAddressBytes();
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            return b[0] == 10
                   || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                   || (b[0] == 192 && b[1] == 168)
                   || (b[0] == 100 && b[1] >= 64 && b[1] <= 127); // carrier-grade NAT
        }

        return ip.AddressFamily == AddressFamily.InterNetworkV6
               && ((b[0] & 0xfe) == 0xfc || ip.IsIPv6SiteLocal);
    }
}

public sealed record AiEndpointValidationResult(bool IsValid, Uri? Endpoint, string? Host, string? Error)
{
    public static AiEndpointValidationResult Ok(Uri? endpoint, string host) => new(true, endpoint, host, null);

    public static AiEndpointValidationResult Fail(string error) => new(false, null, null, error);
}
