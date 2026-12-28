using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.Ai.Credentials;

/// <summary>
/// Serialises <see cref="AiCredentialMaterial"/> to a small JSON envelope and protects it under
/// <see cref="ContentStudioAiConstants.CredentialProtectionPurpose"/> plus the credential id as a sub-purpose, so
/// ciphertext cannot be moved between rows. Exceptions and logs never include plaintext, ciphertext or inner messages.
/// </summary>
public sealed class DataProtectionAiCredentialProtector : IAiCredentialProtector
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IDataProtectionProvider _provider;
    private readonly IOptionsMonitor<ContentStudioAiOptions> _options;
    private readonly ILogger<DataProtectionAiCredentialProtector> _logger;

    public DataProtectionAiCredentialProtector(
        IDataProtectionProvider provider,
        IOptionsMonitor<ContentStudioAiOptions> options,
        ILogger<DataProtectionAiCredentialProtector> logger)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public ProtectedAiCredential Protect(Guid credentialId, AiCredentialMaterial material)
    {
        ArgumentNullException.ThrowIfNull(material);
        if (credentialId == Guid.Empty)
            throw new AiCredentialProtectionException("A credential id is required.");

        CredentialEnvelope envelope = CredentialEnvelope.From(material);
        string payload;
        try
        {
            string json = JsonSerializer.Serialize(envelope, JsonOptions);
            payload = CreateProtector(credentialId).Protect(json);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                "Content Studio could not protect an AI credential ({ExceptionType}). Check the Data Protection key ring.",
                ex.GetType().Name);
            throw new AiCredentialProtectionException("The credential could not be protected.");
        }

        return new ProtectedAiCredential(
            payload,
            ContentStudioAiConstants.CredentialProtectionPurpose,
            ComputeKeyRingFingerprint(payload),
            material.Mode.ToString());
    }

    public AiCredentialMaterial Unprotect(Guid credentialId, string protectedPayload)
    {
        if (credentialId == Guid.Empty || string.IsNullOrWhiteSpace(protectedPayload))
            throw new AiCredentialProtectionException("The credential cannot be read.");

        try
        {
            string json = CreateProtector(credentialId).Unprotect(protectedPayload);
            CredentialEnvelope? envelope = JsonSerializer.Deserialize<CredentialEnvelope>(json, JsonOptions);
            return envelope?.ToMaterial()
                ?? throw new AiCredentialProtectionException("The credential cannot be read.");
        }
        catch (AiCredentialProtectionException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                "Content Studio could not read AI credential {CredentialId} ({ExceptionType}). The key ring may differ from the one that protected it.",
                credentialId,
                ex.GetType().Name);
            throw new AiCredentialProtectionException("The credential cannot be read.");
        }
    }

    public string ComputeKeyRingFingerprint(string protectedPayload)
    {
        // Data Protection payloads start with a 4-byte magic header followed by the 16-byte key id; neither is secret.
        try
        {
            byte[] bytes = WebEncoders.Base64UrlDecode(protectedPayload);
            if (bytes.Length < 20)
                return "unknown";

            var keyId = new Guid(bytes.AsSpan(4, 16));
            string input = string.Create(
                CultureInfo.InvariantCulture,
                $"{_options.CurrentValue.ApplicationName ?? string.Empty}|{keyId:N}");
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input)))[..16].ToLowerInvariant();
        }
        catch (FormatException)
        {
            return "unknown";
        }
    }

    private IDataProtector CreateProtector(Guid credentialId) =>
        _provider.CreateProtector(
            ContentStudioAiConstants.CredentialProtectionPurpose,
            credentialId.ToString("N", CultureInfo.InvariantCulture));

    private sealed class CredentialEnvelope
    {
        public string Kind { get; set; } = string.Empty;

        public string? Value { get; set; }

        public string? Mode { get; set; }

        public Dictionary<string, string>? Claims { get; set; }

        public string? RefreshToken { get; set; }

        public DateTime? AccessTokenExpiresAt { get; set; }

        public string? ProviderAccountId { get; set; }

        public string[]? Scopes { get; set; }

        public string? OAuthStatus { get; set; }

        public bool PlanUsageAuthorized { get; set; }

        public int TokenRevision { get; set; }

        public static CredentialEnvelope From(AiCredentialMaterial material) => material switch
        {
            AiApiKeyCredential key => new CredentialEnvelope { Kind = "apiKey", Value = RequireValue(key.Value) },
            AiBearerTokenCredential bearer => new CredentialEnvelope { Kind = "bearer", Value = RequireValue(bearer.Value) },
            AiTrustedLocalEndpointCredential local => new CredentialEnvelope { Kind = "trustedLocal", Value = local.Endpoint },
            AiReservedAuthenticationMaterial reserved => new CredentialEnvelope
            {
                Kind = "reserved",
                Mode = reserved.AuthenticationMode.ToString(),
                Claims = reserved.Claims.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal),
            },
            AiOAuthCredentialMaterial oauth => new CredentialEnvelope
            {
                Kind = "oauth",
                Value = RequireValue(oauth.AccessToken),
                RefreshToken = oauth.RefreshToken,
                AccessTokenExpiresAt = oauth.AccessTokenExpiresAt?.UtcDateTime,
                ProviderAccountId = oauth.ProviderAccountId,
                Scopes = oauth.GrantedScopes.ToArray(),
                OAuthStatus = oauth.Status.ToString(),
                PlanUsageAuthorized = oauth.PlanUsageAuthorized,
                TokenRevision = oauth.TokenRevision,
            },
            _ => throw new AiCredentialProtectionException("Unsupported credential material."),
        };

        public AiCredentialMaterial? ToMaterial() => Kind switch
        {
            "apiKey" when !string.IsNullOrEmpty(Value) => new AiApiKeyCredential(Value),
            "bearer" when !string.IsNullOrEmpty(Value) => new AiBearerTokenCredential(Value),
            "trustedLocal" => new AiTrustedLocalEndpointCredential(Value ?? string.Empty),
            "reserved" when Enum.TryParse(Mode, out AiAuthenticationMode mode) =>
                new AiReservedAuthenticationMaterial(mode, Claims ?? new Dictionary<string, string>(StringComparer.Ordinal)),
            "oauth" when !string.IsNullOrEmpty(Value) && Enum.TryParse(OAuthStatus, out AiOAuthConnectionStatus status) =>
                new AiOAuthCredentialMaterial(
                    Value,
                    RefreshToken,
                    AccessTokenExpiresAt is DateTime exp ? new DateTimeOffset(DateTime.SpecifyKind(exp, DateTimeKind.Utc)) : null,
                    ProviderAccountId ?? string.Empty,
                    Scopes ?? [],
                    status,
                    PlanUsageAuthorized,
                    TokenRevision),
            _ => null,
        };

        private static string RequireValue(string? value) =>
            string.IsNullOrEmpty(value)
                ? throw new AiCredentialProtectionException("The credential value is empty.")
                : value;
    }
}
