using System.Globalization;

namespace UMBFY.Umbraco.Shared.Licensing.Entitlements;

/// <summary>
/// How UMBFY domain licences write hosts, shared by package issuers, the UMBFY portal and the packages that read the
/// licences, so a domain normalises the same way wherever a key is issued or checked.
/// </summary>
public static class UmbfyLicenseHosts
{
    private static readonly IdnMapping Idn = new();

    /// <summary>Lower-case ASCII host without scheme, path, port or trailing dot; empty for nothing usable.</summary>
    public static string Normalize(string? host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return string.Empty;
        }

        string value = host.Trim().ToLowerInvariant();
        int scheme = value.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0)
        {
            value = value[(scheme + 3)..];
        }

        int slash = value.IndexOf('/', StringComparison.Ordinal);
        if (slash >= 0)
        {
            value = value[..slash];
        }

        if (value.StartsWith('['))
        {
            int end = value.IndexOf(']', StringComparison.Ordinal);
            return end > 0 ? value[1..end] : value.Trim('[', ']');
        }

        int colon = value.LastIndexOf(':');
        if (colon > 0 && value.IndexOf(':', StringComparison.Ordinal) == colon)
        {
            value = value[..colon];
        }

        value = value.TrimEnd('.');
        try
        {
            return value.Length == 0 ? string.Empty : Idn.GetAscii(value);
        }
        catch (ArgumentException)
        {
            return string.Empty;
        }
    }

    /// <summary>A licensed domain as written by the issuer: the bare domain without <c>www.</c> or <c>*.</c>.</summary>
    public static string NormalizeDomain(string? domain)
    {
        string value = Normalize(domain);
        if (value.StartsWith("*.", StringComparison.Ordinal))
        {
            value = value[2..];
        }

        return value.StartsWith("www.", StringComparison.Ordinal) ? value[4..] : value;
    }

    /// <summary>Local development hosts (they need no licence).</summary>
    public static bool IsDevelopment(string? host)
    {
        string h = Normalize(host);
        return h is "localhost" or "127.0.0.1" or "::1" ||
               h.EndsWith(".localhost", StringComparison.Ordinal) ||
               h.EndsWith(".local", StringComparison.Ordinal) ||
               h.EndsWith(".test", StringComparison.Ordinal);
    }

    /// <summary>A domain a production licence can be issued for: normalised, not a development host, with a dot.</summary>
    public static bool IsLicensableDomain(string? domain)
    {
        string value = NormalizeDomain(domain);
        return value.Length > 0 && value.Contains('.', StringComparison.Ordinal) && !IsDevelopment(value);
    }
}
