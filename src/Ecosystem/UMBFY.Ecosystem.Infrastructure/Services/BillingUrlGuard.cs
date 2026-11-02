using Microsoft.Extensions.Hosting;
using UMBFY.Ecosystem.Infrastructure.Options;

namespace UMBFY.Ecosystem.Infrastructure.Services;

/// <summary>Sanitizes provider-hosted invoice and receipt URLs against a trusted host list.</summary>
public static class BillingUrlGuard
{
    public static string? Sanitize(
        string? url,
        EcosystemCommerceOptions options,
        IHostEnvironment? environment = null)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri? uri)
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string host = uri.Host;
        bool isDevOrTest = environment is not null
            && (environment.IsDevelopment()
                || string.Equals(environment.EnvironmentName, "Testing", StringComparison.OrdinalIgnoreCase)
                || string.Equals(environment.EnvironmentName, "Test", StringComparison.OrdinalIgnoreCase));

        if (isDevOrTest
            && (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
                || string.Equals(host, "127.0.0.1", StringComparison.OrdinalIgnoreCase)))
        {
            return uri.ToString();
        }

        foreach (string allowed in options.TrustedInvoiceUrlHosts)
        {
            if (string.Equals(host, allowed, StringComparison.OrdinalIgnoreCase))
            {
                return uri.ToString();
            }
        }

        return null;
    }
}
