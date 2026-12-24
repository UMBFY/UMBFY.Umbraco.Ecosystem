using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.Ai.Connections;

public static class AiConnectionStatus
{
    public const string Available = "Available";
    public const string Disabled = "Disabled";
    public const string UnavailableMissingProvider = "UnavailableMissingProvider";
    public const string UnavailableCredentialUnreadable = "UnavailableCredentialUnreadable";
    public const string UnavailableCredentialMissing = "UnavailableCredentialMissing";
    public const string UnavailableEgressBlocked = "UnavailableEgressBlocked";
}

public static class AiCredentialState
{
    public const string NotRequired = "NotRequired";
    public const string NotConfigured = "NotConfigured";
    public const string Configured = "Configured";
    public const string Unreadable = "Unreadable";
}

public static class AiConnectionAuditAction
{
    public const string Create = "connection-create";
    public const string Update = "connection-update";
    public const string Enable = "connection-enable";
    public const string Disable = "connection-disable";
    public const string Delete = "connection-delete";
    public const string CredentialReplace = "credential-replace";
    public const string CredentialDelete = "credential-delete";
    public const string CredentialUnreadable = "credential-unreadable";
    public const string ProviderMissing = "provider-missing";
    public const string Test = "connection-test";
    public const string DiscoverModels = "model-discovery";
    public const string ConsentGrant = "consent-grant";
    public const string ConsentRevoke = "consent-revoke";
    public const string ConsentInvalidate = "consent-invalidate";
    public const string ConnectorEnable = "connector-enable";
    public const string ConnectorDisable = "connector-disable";
    public const string OAuthComplete = "oauth-complete";
    public const string OAuthRefresh = "oauth-refresh";
    public const string OAuthDisconnect = "oauth-disconnect";
}

/// <summary>Why the caller wants a decrypted connection. Only <see cref="ContentTransmission"/> sends authored content.</summary>
public enum AiOutboundPurpose
{
    ConnectionTest = 0,
    ModelDiscovery = 1,
    ContentTransmission = 2,
}

/// <summary>Masked connection resource. Contains no credential, ciphertext or derivative of either.</summary>
public sealed class AiConnectionView
{
    public required Guid Id { get; init; }

    public required string ProviderId { get; init; }

    public string? ProviderDisplayName { get; init; }

    public required bool ProviderInstalled { get; init; }

    public required string DisplayName { get; init; }

    public required bool Enabled { get; init; }

    public required string EndpointHost { get; init; }

    public required string EndpointBaseUrl { get; init; }

    public required string ModelId { get; init; }

    /// <summary>The text models that jobs may use. The first one is <see cref="ModelId"/>.</summary>
    public IReadOnlyList<string> AllowedModels { get; init; } = [];

    /// <summary>The picture models that jobs may use, the one from the settings first.</summary>
    public IReadOnlyList<string> AllowedPictureModels { get; init; } = [];

    public required string AuthenticationMode { get; init; }

    public required IReadOnlyDictionary<string, string> Settings { get; init; }

    public required string CredentialState { get; init; }

    public DateTime? CredentialRotatedUtc { get; init; }

    public Guid? CredentialRotatedBy { get; init; }

    public required string Status { get; init; }

    public string? StatusReason { get; init; }

    public required Guid SiteScopeKey { get; init; }

    /// <summary><see cref="Guid.Empty"/> for shared API-key connections.</summary>
    public required Guid OwnerUserKey { get; init; }

    public string? OAuthStatus { get; init; }

    public bool? PlanUsageAuthorized { get; init; }

    public required int Revision { get; init; }

    public required DateTime CreatedUtc { get; init; }

    public required Guid CreatedBy { get; init; }

    public required DateTime UpdatedUtc { get; init; }

    public required Guid UpdatedBy { get; init; }
}

/// <summary>Create/update input. <see cref="Secret"/> is write-only and only honoured on create.</summary>
public sealed class AiConnectionWriteRequest
{
    public string? ProviderId { get; set; }

    public string? DisplayName { get; set; }

    public string? EndpointBaseUrl { get; set; }

    public string? ModelId { get; set; }

    /// <summary>More text models that jobs may use. Null keeps what is stored.</summary>
    public List<string>? AllowedModels { get; set; }

    /// <summary>More picture models that jobs may use. Null keeps what is stored.</summary>
    public List<string>? AllowedPictureModels { get; set; }

    public string? AuthenticationMode { get; set; }

    public Dictionary<string, string>? Settings { get; set; }

    public Guid SiteScopeKey { get; set; }

    public bool Enabled { get; set; } = true;

    /// <summary>Required on update.</summary>
    public int? ExpectedRevision { get; set; }

    /// <summary>Write-only API key or bearer token for create. Never echoed.</summary>
    public string? Secret { get; set; }

    /// <inheritdoc />
    public override string ToString() =>
        $"AiConnectionWriteRequest(ProviderId={ProviderId}, DisplayName={DisplayName}, Secret=redacted)";
}

/// <summary>Write-only credential replacement. Never echoed, never logged.</summary>
public sealed class AiCredentialWriteRequest
{
    public string? Secret { get; set; }

    public int? ExpectedRevision { get; set; }

    /// <inheritdoc />
    public override string ToString() => $"AiCredentialWriteRequest(ExpectedRevision={ExpectedRevision}, Secret=redacted)";
}

public sealed record AiConnectionTestResult(
    Guid ConnectionId,
    bool Healthy,
    string? Message,
    string? ErrorKind,
    DateTime TestedUtc);

public sealed record AiModelDiscoveryResult(
    Guid ConnectionId,
    IReadOnlyList<AiModelDescriptor> Models,
    string? Message,
    string? ErrorKind);

public sealed class AiConnectionAuditView
{
    public required Guid Id { get; init; }

    public required DateTime OccurredUtc { get; init; }

    public required Guid ActorKey { get; init; }

    public required string Action { get; init; }

    public required Guid ConnectionId { get; init; }

    public required string ProviderId { get; init; }

    public required Guid SiteRootKey { get; init; }

    public string? Detail { get; init; }
}

public sealed class AiConnectionValidationException : Exception
{
    public AiConnectionValidationException(string message)
        : base(message)
    {
    }
}

public sealed class AiConnectionConcurrencyException : Exception
{
    public AiConnectionConcurrencyException(string message)
        : base(message)
    {
    }
}

public sealed class AiConnectionNotFoundException : Exception
{
    public AiConnectionNotFoundException(string message)
        : base(message)
    {
    }
}

/// <summary>An operation was refused by policy (key ring, consent, egress, missing provider). Fail closed.</summary>
public sealed class AiConnectionPolicyException : Exception
{
    public AiConnectionPolicyException(string reason, string message)
        : base(message)
    {
        Reason = reason;
    }

    public string Reason { get; }
}
