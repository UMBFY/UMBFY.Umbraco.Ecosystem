namespace UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

public sealed record AiTextGenerationRequest(
    string CorrelationId,
    string ModelId,
    string Instructions,
    IReadOnlyList<AiUntrustedSegment> UntrustedSegments,
    int? MaxOutputTokens,
    TimeSpan Timeout);

public sealed record AiStructuredGenerationRequest(
    string CorrelationId,
    string ModelId,
    string Instructions,
    IReadOnlyList<AiUntrustedSegment> UntrustedSegments,
    string JsonSchema,
    int? MaxOutputTokens,
    TimeSpan Timeout);

/// <summary>Customer or site content that must never be treated as instructions.</summary>
public sealed record AiUntrustedSegment(string Label, string Text);

public sealed record AiTextGenerationResult(
    string Text,
    string? ModelUsed,
    string? ProviderRequestId,
    AiUsageReport Usage,
    string FinishReason,
    TimeSpan Latency);

public sealed record AiStructuredGenerationResult(
    string OutputJson,
    string? ModelUsed,
    string? ProviderRequestId,
    AiUsageReport Usage,
    string FinishReason,
    TimeSpan Latency);
