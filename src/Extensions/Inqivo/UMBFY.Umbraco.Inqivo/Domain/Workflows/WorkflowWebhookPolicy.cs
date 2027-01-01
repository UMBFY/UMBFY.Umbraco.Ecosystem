using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace UMBFY.Umbraco.Inqivo.Domain.Workflows;

/// <summary>Host-owned, per-root endpoint and signing key; never serialized by the management API.</summary>
internal sealed class WorkflowWebhookPolicy
{
    internal const string Path = "UMBFY:Inqivo:WorkflowWebhook:Sites";
    internal const string Alias = "webhook";
    private readonly Uri endpoint;
    private readonly byte[] signingKey;

    private WorkflowWebhookPolicy(Guid siteRootKey, Uri endpoint, byte[] signingKey)
    {
        SiteRootKey = siteRootKey;
        this.endpoint = endpoint;
        this.signingKey = signingKey;
    }

    internal Guid SiteRootKey { get; }

    internal static WorkflowWebhookPolicy? Read(IConfiguration configuration, Guid root)
    {
        if (root == Guid.Empty)
            return null;
        IConfigurationSection site = configuration.GetSection($"{Path}:{root:D}");
        if (!bool.TryParse(site["Enabled"], out bool enabled) || !enabled
            || !TryEndpoint(site["Endpoint"], out Uri? uri))
            return null;

        // Base64-encoded 32–64-byte secret from host configuration. No URL credentials or arbitrary headers.
        string? encoded = site["SigningKey"];
        if (encoded is null || encoded.Length is < 44 or > 88 || encoded.Any(char.IsWhiteSpace))
            return null;
        Span<byte> buffer = stackalloc byte[64];
        if (!Convert.TryFromBase64String(encoded, buffer, out int length) || length is < 32 or > 64)
            return null;
        return new(root, uri!, buffer[..length].ToArray());
    }

    internal static bool TryEndpoint(string? value, out Uri? uri)
    {
        uri = null;
        if (value is not { Length: > 0 and <= 2048 } || value.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c == '\\')
            || !Uri.TryCreate(value, UriKind.Absolute, out Uri? parsed) || parsed.Scheme != Uri.UriSchemeHttps
            || parsed.Port != 443 || parsed.HostNameType != UriHostNameType.Dns
            || parsed.UserInfo.Length != 0 || value.Contains('@') || value.Contains('?') || value.Contains('#'))
            return false;

        string host = parsed.IdnHost;
        // DNS names only; a fully qualified public hostname is required. Actual A records are checked at connect time.
        if (host.Length is < 4 or > 253 || !host.Contains('.') || host.EndsWith('.')
            || host.Split('.').Any(label => label.Length is < 1 or > 63 || label.StartsWith('-') || label.EndsWith('-')
                || label.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-'))
            || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".home.arpa", StringComparison.OrdinalIgnoreCase))
            return false;
        uri = parsed;
        return true;
    }

    internal WorkflowWebhookRequest CreateRequest(Guid deliveryId, Guid formId, Guid formVersionId, DateTime utc)
    {
        // Only a notification envelope; no source submission/actor identifier, field values, consent, or labels.
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(new
        {
            eventType = "inqivo.form.submitted",
            deliveryId,
            formId,
            formVersionId,
        });
        string timestamp = new DateTimeOffset(utc).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        byte[] prefix = Encoding.ASCII.GetBytes(timestamp + ".");
        byte[] signed = new byte[prefix.Length + body.Length];
        prefix.CopyTo(signed, 0);
        body.CopyTo(signed, prefix.Length);
        string signature = "sha256=" + Convert.ToHexStringLower(HMACSHA256.HashData(signingKey, signed));
        return new(endpoint, deliveryId, timestamp, signature, body);
    }

    public override string ToString() => nameof(WorkflowWebhookPolicy);
}

internal sealed record WorkflowWebhookRequest(Uri Endpoint, Guid DeliveryId, string Timestamp, string Signature, byte[] Body)
{
    public override string ToString() => nameof(WorkflowWebhookRequest);
}
