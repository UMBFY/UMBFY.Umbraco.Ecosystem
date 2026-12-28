using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.Ai.Egress;

/// <summary>
/// The single outbound path for AI provider HTTP. It validates the destination, attaches the credential to the declared
/// header only, applies timeout and response-size limits and normalises failures. Provider packages that cannot
/// reference core use the same pipeline through <see cref="ContentStudioAiConstants.EgressHttpClientName"/>.
/// </summary>
public interface IAiOutboundHttpGateway
{
    Task<AiOutboundResponse> SendAsync(AiOutboundRequest request, CancellationToken cancellationToken = default);
}

public sealed record AiOutboundRequest(
    HttpMethod Method,
    Uri RequestUri,
    string? JsonBody = null,
    IReadOnlyDictionary<string, string>? Headers = null,
    AiCredentialMaterial? Credential = null,
    string? ApiKeyHeaderName = null)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"AiOutboundRequest({Method} {RequestUri.GetLeftPart(UriPartial.Path)}, Credential=redacted)";
}

public sealed record AiOutboundResponse(int StatusCode, string Body, string? ContentType, TimeSpan Latency);

/// <summary>Normalised outbound failure. <see cref="Exception.Message"/> is sanitised and length-capped.</summary>
public sealed class AiOutboundRequestException : Exception
{
    public AiOutboundRequestException(AiProviderErrorKind kind, string sanitizedMessage)
        : base(sanitizedMessage)
    {
        Kind = kind;
    }

    public AiProviderErrorKind Kind { get; }
}
