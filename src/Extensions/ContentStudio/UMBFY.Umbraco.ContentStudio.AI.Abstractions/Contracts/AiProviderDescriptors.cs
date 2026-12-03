namespace UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

/// <summary>Display and capability metadata. Must not include credentials.</summary>
public sealed record AiProviderDescriptor(
    string ProviderId,
    string DisplayName,
    string Description,
    string ContractVersion,
    IReadOnlyList<AiAuthenticationMode> AuthenticationModes,
    AiProviderCapabilities Capabilities,
    IReadOnlyList<AiConfigurationFieldDescriptor> ConfigurationFields);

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
    bool Cancellation);

public sealed record AiConfigurationFieldDescriptor(
    string FieldId,
    string Label,
    AiConfigurationFieldKind Kind,
    bool Required,
    string? HelpText,
    string? Placeholder,
    IReadOnlyList<AiConfigurationFieldOption>? Options = null);

public sealed record AiConfigurationFieldOption(string Value, string Label);

public sealed record AiModelDescriptor(
    string ModelId,
    string DisplayName,
    IReadOnlyList<string> CapabilityTags);

/// <summary>Non-secret connection settings passed into provider calls. Secrets are injected separately by core.</summary>
public sealed record AiResolvedConnection(
    string ConnectionId,
    string ProviderId,
    string? Endpoint,
    string? ModelId,
    IReadOnlyDictionary<string, string> Settings,
    string? Credential);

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
