using UMBFY.Umbraco.ContentStudio.Ai.OAuth;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

internal sealed class FakeAiOAuthTokenClient : IAiOAuthTokenClient
{
    public enum Outcome
    {
        Success,
        DeclinedPlan,
        Ineligible,
        InvalidIssuer,
        InvalidAudience,
        MissingIdToken,
        UsageLimitOnRefresh,
        AlgNone,
        ForgedSignature,
        ExpiredIdToken,
    }

    public Outcome ExchangeOutcome { get; set; } = Outcome.Success;

    public Outcome RefreshOutcome { get; set; } = Outcome.Success;

    public string ExpectedIss { get; set; } = OAuthAiTestContext.ExpectedIss;

    public string ExpectedAud { get; set; } = OAuthAiTestContext.ClientId;

    public string ExpectedNonce { get; set; } = string.Empty;

    public int ExchangeCalls { get; private set; }

    public int RefreshCalls { get; private set; }

    public bool RevokeCalled { get; private set; }

    private OAuthJwtTestHelper? _jwt;
    private string? _nextIdTokenOverride;

    public void ConfigureSigning(OAuthJwtTestHelper jwt) => _jwt = jwt;

    public void SetNextIdTokenOverride(string idToken) => _nextIdTokenOverride = idToken;

    public Task<AiOAuthTokenResponse> ExchangeCodeAsync(AiOAuthTokenExchangeRequest request, CancellationToken cancellationToken = default)
    {
        ExchangeCalls++;
        return Task.FromResult(BuildExchangeResponse());
    }

    public Task<AiOAuthTokenResponse> RefreshAsync(AiOAuthTokenRefreshRequest request, CancellationToken cancellationToken = default)
    {
        RefreshCalls++;
        return Task.FromResult(BuildRefreshResponse());
    }

    public Task RevokeAsync(AiOAuthTokenRevokeRequest request, CancellationToken cancellationToken = default)
    {
        RevokeCalled = true;
        return Task.CompletedTask;
    }

    private AiOAuthTokenResponse BuildExchangeResponse()
    {
        if (_nextIdTokenOverride is not null)
        {
            string overrideToken = _nextIdTokenOverride;
            _nextIdTokenOverride = null;
            return Success(idToken: overrideToken);
        }

        return ExchangeOutcome switch
        {
            Outcome.DeclinedPlan => Success(
                authorized: false,
                status: AiOAuthConnectionStatus.IdentityConnectedPlanNotAuthorized,
                idToken: BuildIdToken(ExpectedIss, ExpectedAud, ExpectedNonce)),
            Outcome.Ineligible => Success(
                authorized: false,
                status: AiOAuthConnectionStatus.AccountNotEligible,
                idToken: BuildIdToken(ExpectedIss, ExpectedAud, ExpectedNonce)),
            Outcome.InvalidIssuer => Success(idToken: BuildIdToken("https://wrong-issuer.example", ExpectedAud, ExpectedNonce)),
            Outcome.InvalidAudience => Success(idToken: BuildIdToken(ExpectedIss, "wrong-audience", ExpectedNonce)),
            Outcome.MissingIdToken => Success(idToken: null),
            Outcome.AlgNone => Success(idToken: _jwt!.CreateIdToken(ExpectedIss, ExpectedAud, ExpectedNonce, algorithm: "none")),
            Outcome.ForgedSignature => Success(idToken: _jwt!.CreateIdTokenSignedWithOtherKey(ExpectedIss, ExpectedAud, ExpectedNonce)),
            Outcome.ExpiredIdToken => Success(idToken: _jwt!.CreateIdToken(
                ExpectedIss,
                ExpectedAud,
                ExpectedNonce,
                expires: DateTimeOffset.UtcNow.AddMinutes(-10))),
            _ => Success(idToken: BuildIdToken(ExpectedIss, ExpectedAud, ExpectedNonce)),
        };
    }

    private AiOAuthTokenResponse BuildRefreshResponse() => RefreshOutcome switch
    {
        Outcome.UsageLimitOnRefresh => Success(status: AiOAuthConnectionStatus.UsageLimitReached, tokenSuffix: "-refreshed"),
        _ => Success(tokenSuffix: "-refreshed", refreshSuffix: "-rotated"),
    };

    private AiOAuthTokenResponse Success(
        bool authorized = false,
        AiOAuthConnectionStatus status = AiOAuthConnectionStatus.Connected,
        string tokenSuffix = "",
        string refreshSuffix = "",
        string? idToken = null) =>
        new(
            "access-token" + tokenSuffix,
            "refresh-token" + refreshSuffix,
            DateTimeOffset.UtcNow.AddHours(1),
            idToken,
            "acct-123",
            ["scope.a"],
            status,
            authorized);

    private string BuildIdToken(string iss, string aud, string nonce) =>
        _jwt?.CreateIdToken(iss, aud, nonce)
        ?? throw new InvalidOperationException("ConfigureSigning must be called before issuing ID tokens.");
}