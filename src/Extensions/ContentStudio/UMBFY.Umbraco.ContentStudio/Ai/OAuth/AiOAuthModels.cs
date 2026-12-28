namespace UMBFY.Umbraco.ContentStudio.Ai.OAuth;

public sealed class AiOAuthBeginRequest
{
    public required string ProviderId { get; init; }

    public required string RedirectUri { get; init; }

    public Guid SiteScopeKey { get; init; }

    public string? DisplayName { get; init; }

    public Guid? ConnectionId { get; init; }

    public string? ModelId { get; init; }

    /// <summary>Optional API base override; must pass egress allowlisting (defaults from registration).</summary>
    public string? EndpointBaseUrl { get; init; }

    /// <summary>Required when <see cref="ConnectionId"/> is set — optimistic concurrency for reauthorization.</summary>
    public int? ExpectedConnectionRevision { get; init; }

    /// <summary>Required when <see cref="ConnectionId"/> is set — credential row revision at begin.</summary>
    public int? ExpectedCredentialRevision { get; init; }

    /// <summary>Required when <see cref="ConnectionId"/> is set — OAuth token revision at begin.</summary>
    public int? ExpectedTokenRevision { get; init; }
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