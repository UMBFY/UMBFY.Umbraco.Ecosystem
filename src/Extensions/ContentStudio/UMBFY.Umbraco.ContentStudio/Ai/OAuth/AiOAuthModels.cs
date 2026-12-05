namespace UMBFY.Umbraco.ContentStudio.Ai.OAuth;

public sealed class AiOAuthBeginRequest
{
    public required string ProviderId { get; init; }

    public required string RedirectUri { get; init; }

    public required string ClientId { get; init; }

    public required string AuthorizationEndpoint { get; init; }

    public required string TokenEndpoint { get; init; }

    public IReadOnlyList<string> Scopes { get; init; } = [];

    public Guid SiteScopeKey { get; init; }

    public string? DisplayName { get; init; }

    public Guid? ConnectionId { get; init; }

    public required string ExpectedIss { get; init; }

    public required string ExpectedAud { get; init; }

    public string? ModelId { get; init; }

    public string? EndpointBaseUrl { get; init; }
}

public sealed record AiOAuthBeginResult(
    Uri AuthorizationUrl,
    string State,
    Guid TransactionId);

public sealed record AiOAuthCompleteRequest(string Code, string State);

public sealed class AiOAuthRefreshRequest
{
    public required Guid ConnectionId { get; init; }

    public int ExpectedTokenRevision { get; init; }
}

public sealed class AiOAuthAuthorizationException : Exception
{
    public AiOAuthAuthorizationException(string message)
        : base(message)
    {
    }
}

public sealed class AiOAuthAccessDeniedException : Exception
{
    public AiOAuthAccessDeniedException(string message)
        : base(message)
    {
    }
}