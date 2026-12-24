namespace UMBFY.Umbraco.ContentStudio.AI.Abstractions.Registration;

/// <summary>
/// The fixed public address of a provider package's own AI service. Installing the package lets the website call exactly
/// this host over HTTPS on port 443, unless the deployment turns that off.
/// </summary>
public sealed class AiProviderHost
{
    public AiProviderHost(string host)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        if (Uri.CheckHostName(host) != UriHostNameType.Dns || !host.Contains('.', StringComparison.Ordinal))
            throw new ArgumentException("Enter one full public host name, without scheme, port or wildcard.", nameof(host));
        Host = host.ToLowerInvariant();
    }

    public string Host { get; }
}
