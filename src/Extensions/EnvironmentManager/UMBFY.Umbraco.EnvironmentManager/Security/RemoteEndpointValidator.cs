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
    private readonly IOptions<EnvironmentManagerOptions> _options;

    public RemoteEndpointValidator(IOptions<EnvironmentManagerOptions> options)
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
            if (!_options.Value.AllowHttpForLocalhost || !IsLoopbackHost(endpoint.Host))
            {
                return EndpointValidationResult.Fail(
                    "HTTP is only permitted for localhost development when AllowHttpForLocalhost is enabled. Use HTTPS.");
            }
        }

        if (IsBlockedHost(endpoint.Host))
        {
            return EndpointValidationResult.Fail("The endpoint host is not allowed.");
        }

        return EndpointValidationResult.Ok(endpoint);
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
            || host.EndsWith(".metadata.google.internal", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (IPAddress.TryParse(host.Trim('[', ']'), out IPAddress? ip))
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
        }

        return false;
    }
}

public sealed record EndpointValidationResult(bool IsValid, Uri? Endpoint, string? Error)
{
    public static EndpointValidationResult Ok(Uri endpoint) => new(true, endpoint, null);

    public static EndpointValidationResult Fail(string error) => new(false, null, error);
}
