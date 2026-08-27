namespace UMBFY.Umbraco.Collaboration.Realtime;

/// <summary>
/// Bounded transport health request. Does not carry authoritative user identity.
/// </summary>
public sealed class TransportPingRequest
{
    public const int MaxClientNonceLength = 64;

    public string? ClientNonce { get; init; }

    /// <summary>
    /// Optional client-claimed identity. Ignored for authorization; retained only so
    /// tests can prove impersonation attempts cannot override server identity.
    /// </summary>
    public string? ClaimedUserKey { get; init; }

    public static void Validate(TransportPingRequest? request)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (request.ClientNonce is { Length: > MaxClientNonceLength })
        {
            throw new ArgumentOutOfRangeException(
                nameof(request.ClientNonce),
                $"Client nonce must be at most {MaxClientNonceLength} characters.");
        }

        if (request.ClaimedUserKey is { Length: > 128 })
        {
            throw new ArgumentOutOfRangeException(
                nameof(request.ClaimedUserKey),
                "Claimed user key exceeds maximum allowed length.");
        }
    }
}

/// <summary>
/// Bounded transport health acknowledgement with server-derived identity only.
/// </summary>
public sealed class TransportPingAck
{
    public string ConnectionId { get; set; } = string.Empty;

    public string UserKey { get; set; } = string.Empty;

    public DateTimeOffset ServerUtc { get; set; }

    public string? ClientNonce { get; set; }

    /// <summary>
    /// True when a client-claimed user key was present and differed from the
    /// authenticated identity (impersonation attempt was ignored).
    /// </summary>
    public bool IgnoredClaimedUserKey { get; set; }
}
