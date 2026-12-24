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

public enum AiImageShape
{
    Square = 0,
    Landscape = 1,
    Portrait = 2,
}

public sealed record AiImageGenerationRequest(
    string CorrelationId,
    string Prompt,
    AiImageShape Shape,
    TimeSpan Timeout);

/// <summary><paramref name="Content"/> is a PNG, JPEG or WebP file. Core checks it before it is stored.</summary>
public sealed record AiImageGenerationResult(
    byte[] Content,
    string? ModelUsed,
    string? ProviderRequestId,
    AiUsageReport Usage,
    TimeSpan Latency);

/// <summary>
/// Pictures are far larger than text answers. A provider sets <see cref="IsImageCall"/> on the HTTP request, and core
/// then applies <see cref="MaxResponseBytes"/> to that response instead of its normal limit.
/// </summary>
public static class AiImageResponse
{
    public const int MaxResponseBytes = 24_000_000;

    public static readonly HttpRequestOptionsKey<bool> IsImageCall = new("UMBFY.ContentStudio.AiEgress.ImageCall");
}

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
