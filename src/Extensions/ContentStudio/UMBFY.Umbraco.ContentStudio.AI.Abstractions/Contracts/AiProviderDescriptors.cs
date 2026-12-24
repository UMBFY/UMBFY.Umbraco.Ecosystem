namespace UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

/// <summary>Display and capability metadata. Must not include credentials.</summary>
public sealed record AiProviderDescriptor(
    string ProviderId,
    string DisplayName,
    string Description,
    string ContractVersion,
    IReadOnlyList<AiAuthenticationMode> AuthenticationModes,
    AiProviderCapabilities Capabilities,
    IReadOnlyList<AiConfigurationFieldDescriptor> ConfigurationFields)
{
    /// <summary>
    /// The address of a service that has only one. The setup then asks for a key and no address. The provider still
    /// has to refuse another host.
    /// </summary>
    public string? FixedEndpoint { get; init; }
}

public sealed record AiProviderCapabilities(
    bool TextGeneration,
    bool StructuredOutput,
    AiStructuredOutputMode StructuredOutputMode,
    bool ModelListing,
    bool ConnectionTesting,
    bool UsageReporting,
    bool CostEstimation,
    bool ImageGeneration,
    bool VisionAnalysis,
    bool Cancellation,
    bool OAuthAuthorizationCodePkce = false,
    bool UnattendedSubscriptionInference = false);

public sealed record AiConfigurationFieldDescriptor(
    string FieldId,
    string Label,
    AiConfigurationFieldKind Kind,
    bool Required,
    string? HelpText,
    string? Placeholder,
    IReadOnlyList<AiConfigurationFieldOption>? Options = null);

public sealed record AiConfigurationFieldOption(string Value, string Label);

/// <summary>
/// One model of a service. Known tags are <c>text</c>, <c>structured</c> and <c>image</c>; <c>other</c> means
/// that the model is known to do neither. An empty list means unknown.
/// </summary>
public sealed record AiModelDescriptor(
    string ModelId,
    string DisplayName,
    IReadOnlyList<string> CapabilityTags)
{
    /// <summary>Set this only from what the service reports or from a fact about the whole service.</summary>
    public AiModelBilling Billing { get; init; }

    /// <summary>The price that the service reports. Never a price list that ships with a package.</summary>
    public AiModelPrice? Price { get; init; }
}

/// <summary>What using a model costs the owner of the connection.</summary>
public enum AiModelBilling
{
    Unknown = 0,

    /// <summary>The service reports a price of zero. Its limits and terms still apply.</summary>
    Free = 1,

    Paid = 2,

    /// <summary>The model runs on the owner's own machine, so no service charges for it.</summary>
    OwnServer = 3,
}

/// <summary>Price for one million tokens.</summary>
public sealed record AiModelPrice(decimal InputPerMillion, decimal OutputPerMillion, string Currency);

/// <summary>
/// Non-secret connection settings plus in-memory credential material for a single provider call.
/// Prefer <see cref="CredentialMaterial"/>; <see cref="Credential"/> remains for API-key string callers.
/// Core injects secrets; providers must never persist or log them. <see cref="ToString"/> is redacted.
/// </summary>
public sealed record AiResolvedConnection(
    string ConnectionId,
    string ProviderId,
    string? Endpoint,
    string? ModelId,
    IReadOnlyDictionary<string, string> Settings,
    string? Credential,
    AiCredentialMaterial? CredentialMaterial = null)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"AiResolvedConnection(ConnectionId={ConnectionId}, ProviderId={ProviderId}, ModelId={ModelId}, Credential=redacted)";
}

public sealed record AiProviderHealthResult(
    bool Healthy,
    string? Message,
    AiProviderErrorKind? ErrorKind = null);

public sealed record AiProviderError(
    AiProviderErrorKind Kind,
    string SanitizedMessage,
    bool Retryable,
    TimeSpan? RetryAfter = null);

public sealed record AiUsageReport(
    int? InputTokens,
    int? OutputTokens,
    bool Estimated);

public sealed record AiCostEstimateAvailability(
    bool Available,
    string? CurrencyCode,
    string? Notes);
