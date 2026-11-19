using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;

namespace UMBFY.Umbraco.EnvironmentManager.Security;

/// <summary>
/// Validates operator-supplied remote endpoints to reduce SSRF risk.
/// Backoffice administrators are not treated as unrestricted server-network access.
/// </summary>
public sealed class RemoteEndpointValidator
{
    private readonly IOptionsMonitor<EnvironmentManagerOptions> _options;

    public RemoteEndpointValidator(IOptionsMonitor<EnvironmentManagerOptions> options)
    {
        _options = options;
    }

    public EndpointValidationResult Validate(Uri? endpoint)
    {
        if (endpoint is null)
        {
            return EndpointValidationResult.Fail("Endpoint is required for connectivity.");
        }

        if (!endpoint.IsAbsoluteUri)
        {
            return EndpointValidationResult.Fail("Endpoint must be an absolute URI.");
        }

        if (endpoint.Scheme is not ("https" or "http"))
        {
            return EndpointValidationResult.Fail("Only http and https URI schemes are supported.");
        }

        if (!string.IsNullOrEmpty(endpoint.UserInfo))
        {
            return EndpointValidationResult.Fail("Credentials embedded in the URL are not allowed.");
        }

        if (endpoint.Scheme == Uri.UriSchemeHttp)
        {
            if (!_options.CurrentValue.AllowHttpForLocalhost || !IsLoopbackHost(endpoint.Host))
            {
                return EndpointValidationResult.Fail(
                    "HTTP is only permitted for localhost development when AllowHttpForLocalhost is enabled. Use HTTPS.");
            }
        }

        if (IsBlockedHost(endpoint.Host))
        {
            return EndpointValidationResult.Fail("The endpoint host is not allowed.");
        }

        if (IPAddress.TryParse(endpoint.Host.Trim('[', ']'), out IPAddress? literalIp))
        {
            EndpointValidationResult ipResult = ValidateResolvedAddress(literalIp);
            if (!ipResult.IsValid)
            {
                return ipResult;
            }
        }

        return EndpointValidationResult.Ok(endpoint);
    }

    /// <summary>
    /// Validates DNS-resolved addresses after lookup to mitigate DNS rebinding toward private/metadata targets.
    /// Call after resolving the host; never skip for operator-supplied endpoints.
    /// </summary>
    public EndpointValidationResult ValidateResolvedAddresses(IEnumerable<IPAddress> addresses)
    {
        foreach (IPAddress address in addresses)
        {
            EndpointValidationResult result = ValidateResolvedAddress(address);
            if (!result.IsValid)
            {
                return result;
            }
        }

        return EndpointValidationResult.Ok(new Uri("https://validated.local"));
    }

    public EndpointValidationResult ValidateResolvedAddress(IPAddress address)
    {
        if (IPAddress.IsLoopback(address))
        {
            return EndpointValidationResult.Ok(new Uri("https://127.0.0.1"));
        }

        if (IsBlockedAddress(address))
        {
            return EndpointValidationResult.Fail(
                "Resolved endpoint address is not allowed (metadata, link-local, or unspecified).");
        }

        if (IsPrivateOrLocalAddress(address) && !_options.CurrentValue.AllowPrivateNetworkEndpoints)
        {
            return EndpointValidationResult.Fail(
                "Private-network endpoints are blocked unless AllowPrivateNetworkEndpoints is explicitly enabled.");
        }

        return EndpointValidationResult.Ok(new Uri("https://validated.local"));
    }

    public static bool IsLoopbackHost(string host) =>
        string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
        || string.Equals(host, "127.0.0.1", StringComparison.OrdinalIgnoreCase)
        || string.Equals(host, "::1", StringComparison.OrdinalIgnoreCase)
        || string.Equals(host, "[::1]", StringComparison.OrdinalIgnoreCase);

    private static bool IsBlockedHost(string host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return true;
        }

        // Block obvious metadata / link-local targets commonly abused for SSRF.
        if (string.Equals(host, "metadata.google.internal", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".metadata.google.internal", StringComparison.OrdinalIgnoreCase)
            || string.Equals(host, "metadata", StringComparison.OrdinalIgnoreCase)
            || string.Equals(host, "instance-data", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (IPAddress.TryParse(host.Trim('[', ']'), out IPAddress? ip))
        {
            return IsBlockedAddress(ip);
        }

        return false;
    }

    private static bool IsBlockedAddress(IPAddress ip)
    {
        if (IPAddress.IsLoopback(ip))
        {
            return false;
        }

        byte[] bytes = ip.GetAddressBytes();
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            // 169.254.0.0/16 link-local (includes cloud metadata 169.254.169.254)
            if (bytes[0] == 169 && bytes[1] == 254)
            {
                return true;
            }

            // 0.0.0.0
            if (bytes.All(b => b == 0))
            {
                return true;
            }
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            // IPv4-mapped IPv6
            if (ip.IsIPv4MappedToIPv6)
            {
                return IsBlockedAddress(ip.MapToIPv4());
            }

            // fe80::/10 link-local
            if ((bytes[0] == 0xfe) && (bytes[1] & 0xc0) == 0x80)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsPrivateOrLocalAddress(IPAddress ip)
    {
        if (ip.AddressFamily == AddressFamily.InterNetworkV6 && ip.IsIPv4MappedToIPv6)
        {
            ip = ip.MapToIPv4();
        }

        byte[] bytes = ip.GetAddressBytes();
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            // 10.0.0.0/8
            if (bytes[0] == 10)
            {
                return true;
            }

            // 172.16.0.0/12
            if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
            {
                return true;
            }

            // 192.168.0.0/16
            if (bytes[0] == 192 && bytes[1] == 168)
            {
                return true;
            }

            // 127.0.0.0/8 already handled as loopback
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            // Unique local fc00::/7
            if ((bytes[0] & 0xfe) == 0xfc)
            {
                return true;
            }
        }

        return false;
    }
}

public sealed record EndpointValidationResult(bool IsValid, Uri? Endpoint, string? Error)
{
    public static EndpointValidationResult Ok(Uri endpoint) => new(true, endpoint, null);

    public static EndpointValidationResult Fail(string error) => new(false, null, error);
}
