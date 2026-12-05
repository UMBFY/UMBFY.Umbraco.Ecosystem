using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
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
        UsageLimitOnRefresh,
    }

    public Outcome ExchangeOutcome { get; set; } = Outcome.Success;

    public Outcome RefreshOutcome { get; set; } = Outcome.Success;

    public string ExpectedIss { get; set; } = "https://issuer.example";

    public string ExpectedAud { get; set; } = "client-test";

    public string ExpectedNonce { get; set; } = string.Empty;

    public int ExchangeCalls { get; private set; }

    public int RefreshCalls { get; private set; }

    public bool RevokeCalled { get; private set; }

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

    private AiOAuthTokenResponse BuildExchangeResponse() => ExchangeOutcome switch
    {
        Outcome.DeclinedPlan => Success(authorized: false, status: AiOAuthConnectionStatus.IdentityConnectedPlanNotAuthorized),
        Outcome.Ineligible => Success(authorized: false, status: AiOAuthConnectionStatus.AccountNotEligible),
        Outcome.InvalidIssuer => Success(idToken: BuildIdToken("https://wrong-issuer.example", ExpectedAud, ExpectedNonce)),
        _ => Success(idToken: BuildIdToken(ExpectedIss, ExpectedAud, ExpectedNonce)),
    };

    private AiOAuthTokenResponse BuildRefreshResponse() => RefreshOutcome switch
    {
        Outcome.UsageLimitOnRefresh => Success(status: AiOAuthConnectionStatus.UsageLimitReached, tokenSuffix: "-refreshed"),
        _ => Success(tokenSuffix: "-refreshed", refreshSuffix: "-rotated"),
    };

    private static AiOAuthTokenResponse Success(
        bool authorized = true,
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

    public static string BuildIdToken(string iss, string aud, string nonce)
    {
        var payload = new Dictionary<string, object?>
        {
            ["iss"] = iss,
            ["aud"] = aud,
            ["nonce"] = nonce,
        };
        string payloadJson = JsonSerializer.Serialize(payload);
        string payloadSegment = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(payloadJson));
        return $"header.{payloadSegment}.sig";
    }
}