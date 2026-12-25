using Microsoft.IdentityModel.Tokens;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.OAuth;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class AiOAuthFoundationTests
{
    private static readonly Guid OtherActor = Guid.Parse("33333333-3333-3333-3333-333333333333");

    [Fact]
    public async Task BeginAndComplete_Succeeds_WithFakeTokenClient()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest(), AiTestContext.Actor);

        AiOAuthTransactionDto? txn = await ctx.Store.GetOAuthTransactionByStateAsync(begin.State);
        Assert.NotNull(txn);
        token.ExpectedNonce = txn!.Nonce;

        AiConnectionView view = await ctx.OAuth.CompleteCallbackAsync(
            new AiOAuthCompleteRequest("auth-code", begin.State),
            AiTestContext.Actor);

        Assert.Equal(nameof(AiAuthenticationMode.OAuthAuthorizationCodePkce), view.AuthenticationMode);
        Assert.Equal(AiTestContext.Actor, view.OwnerUserKey);
        Assert.Equal(nameof(AiOAuthConnectionStatus.Connected), view.OAuthStatus);
        Assert.False(view.PlanUsageAuthorized);
        Assert.Equal(1, token.ExchangeCalls);
    }

    [Fact]
    public async Task Complete_DeclinedPlan_SetsPlanUsageUnauthorized()
    {
        var token = new FakeAiOAuthTokenClient { ExchangeOutcome = FakeAiOAuthTokenClient.Outcome.DeclinedPlan };
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("Declined"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;

        AiConnectionView view = await ctx.OAuth.CompleteCallbackAsync(
            new AiOAuthCompleteRequest("code", begin.State),
            AiTestContext.Actor);

        Assert.Equal(nameof(AiOAuthConnectionStatus.IdentityConnectedPlanNotAuthorized), view.OAuthStatus);
        Assert.False(view.PlanUsageAuthorized);
    }

    [Fact]
    public async Task Complete_IneligibleAccount_StoresStatus()
    {
        var token = new FakeAiOAuthTokenClient { ExchangeOutcome = FakeAiOAuthTokenClient.Outcome.Ineligible };
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("Ineligible"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;

        AiConnectionView view = await ctx.OAuth.CompleteCallbackAsync(
            new AiOAuthCompleteRequest("code", begin.State),
            AiTestContext.Actor);

        Assert.Equal(nameof(AiOAuthConnectionStatus.AccountNotEligible), view.OAuthStatus);
    }

    [Fact]
    public async Task Complete_InvalidState_Fails()
    {
        var ctx = new OAuthAiTestContext(new FakeAiOAuthTokenClient());
        await Assert.ThrowsAsync<AiOAuthAuthorizationException>(() =>
            ctx.OAuth.CompleteCallbackAsync(new AiOAuthCompleteRequest("code", "missing-state"), AiTestContext.Actor));
    }

    [Fact]
    public async Task Complete_ExpiredTransaction_Fails()
    {
        var ctx = new OAuthAiTestContext(new FakeAiOAuthTokenClient());
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("Expired"), AiTestContext.Actor);
        ctx.Store.ForceExpireOAuthTransaction(begin.State);

        await Assert.ThrowsAsync<AiOAuthAuthorizationException>(() =>
            ctx.OAuth.CompleteCallbackAsync(new AiOAuthCompleteRequest("code", begin.State), AiTestContext.Actor));
    }

    [Fact]
    public async Task Complete_ReplayAuthorization_FailsSecondTime()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("Replay"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;

        await ctx.OAuth.CompleteCallbackAsync(new AiOAuthCompleteRequest("code", begin.State), AiTestContext.Actor);
        await Assert.ThrowsAsync<AiOAuthAuthorizationException>(() =>
            ctx.OAuth.CompleteCallbackAsync(new AiOAuthCompleteRequest("code", begin.State), AiTestContext.Actor));
    }

    [Fact]
    public async Task Complete_InvalidIssuer_Rejected()
    {
        var token = new FakeAiOAuthTokenClient { ExchangeOutcome = FakeAiOAuthTokenClient.Outcome.InvalidIssuer };
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("BadIss"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;

        await Assert.ThrowsAsync<AiOAuthAuthorizationException>(() =>
            ctx.OAuth.CompleteCallbackAsync(new AiOAuthCompleteRequest("code", begin.State), AiTestContext.Actor));
    }

    [Fact]
    public async Task Refresh_RotatesTokens_AndBumpsRevision()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("Refresh"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;
        AiConnectionView created = await ctx.OAuth.CompleteCallbackAsync(
            new AiOAuthCompleteRequest("code", begin.State),
            AiTestContext.Actor);

        Assert.NotNull(created.PlanUsageAuthorized);
        AiConnectionView refreshed = await ctx.OAuth.RefreshAsync(
            new AiOAuthRefreshRequest { ConnectionId = created.Id, ExpectedTokenRevision = 1 },
            AiTestContext.Actor);

        Assert.Equal(1, token.RefreshCalls);
        Assert.NotNull(refreshed.OAuthStatus);
    }

    [Fact]
    public async Task Refresh_ConcurrentStaleRevision_Fails()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("Concurrent"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;
        AiConnectionView created = await ctx.OAuth.CompleteCallbackAsync(
            new AiOAuthCompleteRequest("code", begin.State),
            AiTestContext.Actor);

        await ctx.OAuth.RefreshAsync(
            new AiOAuthRefreshRequest { ConnectionId = created.Id, ExpectedTokenRevision = 1 },
            AiTestContext.Actor);

        await Assert.ThrowsAsync<AiConnectionConcurrencyException>(() =>
            ctx.OAuth.RefreshAsync(
                new AiOAuthRefreshRequest { ConnectionId = created.Id, ExpectedTokenRevision = 1 },
                AiTestContext.Actor));
    }

    [Fact]
    public async Task Disconnect_RevokesAndClearsCredential()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("Disconnect"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;
        AiConnectionView created = await ctx.OAuth.CompleteCallbackAsync(
            new AiOAuthCompleteRequest("code", begin.State),
            AiTestContext.Actor);

        AiConnectionView disconnected = await ctx.OAuth.DisconnectAsync(created.Id, AiTestContext.Actor);
        Assert.True(token.RevokeCalled);
        Assert.Equal(AiCredentialState.NotConfigured, disconnected.CredentialState);
    }

    [Fact]
    public async Task CrossUser_AccessDenied()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("Owned"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;
        AiConnectionView created = await ctx.OAuth.CompleteCallbackAsync(
            new AiOAuthCompleteRequest("code", begin.State),
            AiTestContext.Actor);

        await Assert.ThrowsAsync<AiOAuthAccessDeniedException>(() =>
            ctx.OAuth.RefreshAsync(
                new AiOAuthRefreshRequest { ConnectionId = created.Id, ExpectedTokenRevision = 1 },
                OtherActor));
    }

    [Fact]
    public async Task CrossSite_ResolveDenied()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("SiteA", AiTestContext.SiteA), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;
        AiConnectionView created = await ctx.OAuth.CompleteCallbackAsync(
            new AiOAuthCompleteRequest("code", begin.State),
            AiTestContext.Actor);
        await ctx.GrantConsentAsync(created.Id, AiTestContext.SiteA);

        await Assert.ThrowsAsync<AiConnectionPolicyException>(() =>
            ctx.Core.Connections.ResolveForOutboundAsync(created.Id, AiOutboundPurpose.ContentTransmission, AiTestContext.SiteB));
    }

    [Fact]
    public async Task UnattendedInference_DeniedForOAuth()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("Worker"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;
        AiConnectionView created = await ctx.OAuth.CompleteCallbackAsync(
            new AiOAuthCompleteRequest("code", begin.State),
            AiTestContext.Actor);
        await ctx.GrantConsentAsync(created.Id, Guid.Empty);

        await Assert.ThrowsAsync<AiConnectionPolicyException>(() =>
            ctx.Core.Connections.ResolveForOutboundAsync(
                created.Id,
                AiOutboundPurpose.ContentTransmission,
                Guid.Empty,
                AiTestContext.Actor));
    }

    [Fact]
    public async Task SuccessfulOAuthLogin_DoesNotAuthorizeSubscriptionBackedGeneration()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("NoPlanUsage"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;
        AiConnectionView created = await ctx.OAuth.CompleteCallbackAsync(
            new AiOAuthCompleteRequest("code", begin.State),
            AiTestContext.Actor);

        Assert.False(created.PlanUsageAuthorized);
        await ctx.GrantConsentAsync(created.Id, Guid.Empty);

        // Identity auth succeeded, but plan usage remains unauthorized for ContentTransmission.
        await Assert.ThrowsAsync<AiConnectionPolicyException>(() =>
            ctx.Core.Connections.ResolveForOutboundAsync(
                created.Id,
                AiOutboundPurpose.ContentTransmission,
                Guid.Empty,
                AiTestContext.Actor));
    }

    [Fact]
    public async Task Update_RejectsClientSuppliedOAuthEndpointSubstitution()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("NoEndpointSwap"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;
        AiConnectionView created = await ctx.OAuth.CompleteCallbackAsync(
            new AiOAuthCompleteRequest("code", begin.State),
            AiTestContext.Actor);

        await Assert.ThrowsAsync<AiConnectionValidationException>(() =>
            ctx.Core.Connections.UpdateAsync(
                created.Id,
                new AiConnectionWriteRequest
                {
                    ProviderId = FakeAiProvider.Id,
                    DisplayName = created.DisplayName,
                    EndpointBaseUrl = created.EndpointBaseUrl,
                    AuthenticationMode = created.AuthenticationMode,
                    ExpectedRevision = created.Revision,
                    Settings = new Dictionary<string, string>
                    {
                        [AiOAuthAuthorizationService.OAuthSettingKeys.TokenEndpoint] = "https://attacker.example/token",
                    },
                },
                AiTestContext.Actor));
    }

    [Fact]
    public async Task Update_PreservesServerOwnedOAuthSettings()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("PreserveOAuthSettings"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;
        AiConnectionView created = await ctx.OAuth.CompleteCallbackAsync(
            new AiOAuthCompleteRequest("code", begin.State),
            AiTestContext.Actor);

        AiConnectionView updated = await ctx.Core.Connections.UpdateAsync(
            created.Id,
            new AiConnectionWriteRequest
            {
                ProviderId = FakeAiProvider.Id,
                DisplayName = "Renamed OAuth",
                EndpointBaseUrl = created.EndpointBaseUrl,
                AuthenticationMode = created.AuthenticationMode,
                ModelId = created.ModelId,
                ExpectedRevision = created.Revision,
                Enabled = true,
                Settings = new Dictionary<string, string>
                {
                    [FakeAiProvider.RegionFieldId] = "eu",
                },
            },
            AiTestContext.Actor);

        Assert.Equal("Renamed OAuth", updated.DisplayName);
        Assert.Equal(OAuthAiTestContext.TokenEndpoint, updated.Settings[AiOAuthAuthorizationService.OAuthSettingKeys.TokenEndpoint]);
        Assert.Equal(OAuthAiTestContext.ClientId, updated.Settings[AiOAuthAuthorizationService.OAuthSettingKeys.ClientId]);
        Assert.Equal("eu", updated.Settings[FakeAiProvider.RegionFieldId]);
    }

    [Fact]
    public async Task Complete_ForgedIdToken_Rejected()
    {
        var token = new FakeAiOAuthTokenClient { ExchangeOutcome = FakeAiOAuthTokenClient.Outcome.ForgedSignature };
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("Forged"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;

        await Assert.ThrowsAsync<AiOAuthAuthorizationException>(() =>
            ctx.OAuth.CompleteCallbackAsync(new AiOAuthCompleteRequest("code", begin.State), AiTestContext.Actor));
    }

    [Fact]
    public async Task Complete_AlgNoneIdToken_Rejected()
    {
        var token = new FakeAiOAuthTokenClient { ExchangeOutcome = FakeAiOAuthTokenClient.Outcome.AlgNone };
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("AlgNone"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;

        await Assert.ThrowsAsync<AiOAuthAuthorizationException>(() =>
            ctx.OAuth.CompleteCallbackAsync(new AiOAuthCompleteRequest("code", begin.State), AiTestContext.Actor));
    }

    [Fact]
    public async Task Complete_ExpiredIdToken_Rejected()
    {
        var token = new FakeAiOAuthTokenClient { ExchangeOutcome = FakeAiOAuthTokenClient.Outcome.ExpiredIdToken };
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("ExpiredJwt"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;

        await Assert.ThrowsAsync<AiOAuthAuthorizationException>(() =>
            ctx.OAuth.CompleteCallbackAsync(new AiOAuthCompleteRequest("code", begin.State), AiTestContext.Actor));
    }

    [Fact]
    public async Task Complete_MissingIdTokenWhenRequired_Rejected()
    {
        var token = new FakeAiOAuthTokenClient { ExchangeOutcome = FakeAiOAuthTokenClient.Outcome.MissingIdToken };
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("MissingId"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;

        await Assert.ThrowsAsync<AiOAuthAuthorizationException>(() =>
            ctx.OAuth.CompleteCallbackAsync(new AiOAuthCompleteRequest("code", begin.State), AiTestContext.Actor));
    }

    [Fact]
    public async Task Complete_IdTokenSignedWithRotatedJwksKey_Succeeds()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        SigningCredentials rotated = ctx.Jwt.AddRotatedSigningKey();
        ctx.OidcConfiguration.Register(
            OAuthAiTestContext.MetadataAddress,
            ctx.Jwt.CreateConfiguration(OAuthAiTestContext.ExpectedIss));

        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("RotatedKey"), AiTestContext.Actor);
        string nonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;
        token.ExpectedNonce = nonce;
        token.SetNextIdTokenOverride(ctx.Jwt.CreateIdToken(
            OAuthAiTestContext.ExpectedIss,
            OAuthAiTestContext.ClientId,
            nonce,
            credentials: rotated));

        AiConnectionView view = await ctx.OAuth.CompleteCallbackAsync(
            new AiOAuthCompleteRequest("code", begin.State),
            AiTestContext.Actor);
        Assert.Equal(nameof(AiOAuthConnectionStatus.Connected), view.OAuthStatus);
        Assert.False(view.PlanUsageAuthorized);
    }

    [Fact]
    public async Task ReplaceCredential_OnOAuthConnection_IsRejected()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("NoSecretReplace"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;
        AiConnectionView created = await ctx.OAuth.CompleteCallbackAsync(
            new AiOAuthCompleteRequest("code", begin.State),
            AiTestContext.Actor);

        await Assert.ThrowsAsync<AiConnectionValidationException>(() =>
            ctx.Core.Connections.ReplaceCredentialAsync(
                created.Id,
                new AiCredentialWriteRequest { Secret = "sk-should-fail", ExpectedRevision = created.Revision },
                AiTestContext.Actor));
    }

    [Fact]
    public async Task Begin_UnregisteredProvider_Rejected()
    {
        var ctx = new OAuthAiTestContext(new FakeAiOAuthTokenClient());
        var request = new AiOAuthBeginRequest
        {
            ProviderId = "unknown-provider",
            RedirectUri = OAuthAiTestContext.RedirectUri,
        };

        await Assert.ThrowsAsync<AiOAuthAuthorizationException>(() =>
            ctx.OAuth.BeginAsync(request, AiTestContext.Actor));
    }

    [Fact]
    public async Task Begin_UsesServerRegisteredAuthorizationEndpoint_NotClientSupplied()
    {
        var ctx = new OAuthAiTestContext(new FakeAiOAuthTokenClient());
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("TrustedEndpoints"), AiTestContext.Actor);

        Assert.StartsWith(OAuthAiTestContext.AuthEndpoint, begin.AuthorizationUrl.AbsoluteUri, StringComparison.Ordinal);
        AiOAuthTransactionDto txn = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!;
        Assert.Equal(OAuthAiTestContext.AuthEndpoint, txn.AuthorizationEndpoint);
        Assert.Equal(OAuthAiTestContext.TokenEndpoint, txn.TokenEndpoint);
        Assert.Equal(OAuthAiTestContext.ExpectedIss, txn.ExpectedIss);
        Assert.Equal(OAuthAiTestContext.ClientId, txn.ClientId);
        Assert.Equal(OAuthAiTestContext.ClientId, txn.ExpectedAud);
        Assert.Equal(OAuthAiTestContext.RedirectUri, txn.RedirectUri);
    }

    [Fact]
    public async Task Begin_UnregisteredRedirectUri_Rejected()
    {
        var ctx = new OAuthAiTestContext(new FakeAiOAuthTokenClient());
        var request = new AiOAuthBeginRequest
        {
            ProviderId = FakeAiProvider.Id,
            RedirectUri = "https://attacker.example/callback",
        };

        await Assert.ThrowsAsync<AiOAuthAuthorizationException>(() =>
            ctx.OAuth.BeginAsync(request, AiTestContext.Actor));
    }

    [Fact]
    public async Task Complete_InvalidAudience_Rejected()
    {
        var token = new FakeAiOAuthTokenClient { ExchangeOutcome = FakeAiOAuthTokenClient.Outcome.InvalidAudience };
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("BadAud"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;

        await Assert.ThrowsAsync<AiOAuthAuthorizationException>(() =>
            ctx.OAuth.CompleteCallbackAsync(new AiOAuthCompleteRequest("code", begin.State), AiTestContext.Actor));
    }

    [Fact]
    public async Task Refresh_ParallelClaims_OnlyOneSucceeds()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("Parallel"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;
        AiConnectionView created = await ctx.OAuth.CompleteCallbackAsync(
            new AiOAuthCompleteRequest("code", begin.State),
            AiTestContext.Actor);

        async Task<bool> TryRefreshAsync()
        {
            try
            {
                await ctx.OAuth.RefreshAsync(
                    new AiOAuthRefreshRequest { ConnectionId = created.Id, ExpectedTokenRevision = 1 },
                    AiTestContext.Actor);
                return true;
            }
            catch (AiConnectionConcurrencyException)
            {
                return false;
            }
        }

        bool[] outcomes = await Task.WhenAll(TryRefreshAsync(), TryRefreshAsync());
        Assert.Equal(1, outcomes.Count(success => success));
        Assert.Equal(1, token.RefreshCalls);
    }

    [Fact]
    public async Task Complete_CrossUserConsume_LeavesTransactionForOwner()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("CrossConsume"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;

        await Assert.ThrowsAsync<AiOAuthAuthorizationException>(() =>
            ctx.OAuth.CompleteCallbackAsync(new AiOAuthCompleteRequest("code", begin.State), OtherActor));

        AiOAuthTransactionDto? stillPending = await ctx.Store.GetOAuthTransactionByStateAsync(begin.State);
        Assert.NotNull(stillPending);
        Assert.Null(stillPending!.ConsumedUtc);

        AiConnectionView view = await ctx.OAuth.CompleteCallbackAsync(
            new AiOAuthCompleteRequest("code", begin.State),
            AiTestContext.Actor);
        Assert.Equal(AiTestContext.Actor, view.OwnerUserKey);
    }

    [Fact]
    public async Task DeleteExpiredOAuthTransactions_RemovesOnlyExpired()
    {
        var ctx = new OAuthAiTestContext(new FakeAiOAuthTokenClient());
        AiOAuthBeginResult expired = await ctx.OAuth.BeginAsync(ctx.BeginRequest("ExpiredRow"), AiTestContext.Actor);
        AiOAuthBeginResult active = await ctx.OAuth.BeginAsync(ctx.BeginRequest("ActiveRow"), AiTestContext.Actor);
        ctx.Store.ForceExpireOAuthTransaction(expired.State);

        int removed = await ctx.Store.DeleteExpiredOAuthTransactionsAsync(DateTime.UtcNow);
        Assert.Equal(1, removed);
        Assert.Null(await ctx.Store.GetOAuthTransactionByStateAsync(expired.State));
        Assert.NotNull(await ctx.Store.GetOAuthTransactionByStateAsync(active.State));
    }

    [Fact]
    public async Task CrossUser_GetConnection_Denied()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("GetDenied"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;
        AiConnectionView created = await ctx.OAuth.CompleteCallbackAsync(
            new AiOAuthCompleteRequest("code", begin.State),
            AiTestContext.Actor);

        await Assert.ThrowsAsync<AiOAuthAccessDeniedException>(() =>
            ctx.Core.Connections.GetAsync(created.Id, OtherActor));
    }

    [Fact]
    public void CanUseForUnattendedInference_IsFalseForOAuthWithoutCapability()
    {
        var capabilities = new AiProviderCapabilities(
            true, true, AiStructuredOutputMode.NativeJsonSchema, true, true, false, false, false, false, true);
        bool allowed = AiOAuthConnectionPolicy.CanUseForUnattendedInference(
            AiAuthenticationMode.OAuthAuthorizationCodePkce,
            capabilities,
            new AiOAuthCredentialMaterial(
                "t", "r", null, "a", [], AiOAuthConnectionStatus.Connected, true, 1));
        Assert.False(allowed);
    }

    [Fact]
    public async Task ApiKey_CreateAndResolve_StillWorks()
    {
        var ctx = new AiTestContext();
        AiConnectionView view = await ctx.CreateApiKeyConnectionAsync();
        await ctx.GrantConsentAsync(view.Id, Guid.Empty);
        AiResolvedConnection resolved = await ctx.Connections.ResolveForOutboundAsync(
            view.Id,
            AiOutboundPurpose.ContentTransmission,
            Guid.Empty);
        Assert.IsType<AiApiKeyCredential>(resolved.CredentialMaterial);
        Assert.Null(view.OAuthStatus);
        Assert.Null(view.PlanUsageAuthorized);
    }

    [Fact]
    public void OpenAiDescriptor_StillDoesNotAdvertiseOAuthInSettingsFilter()
    {
        var descriptor = new AiProviderDescriptor(
            "openai",
            "OpenAI",
            "x",
            ContentStudioAiContractVersions.Current,
            [AiAuthenticationMode.ApiKeyHeader],
            new AiProviderCapabilities(true, true, AiStructuredOutputMode.NativeJsonSchema, true, true, false, false, false, false, true),
            []);
        Api.ContentStudioAiProviderDto dto = Api.ContentStudioAiProviderDto.From(descriptor);
        Assert.DoesNotContain(nameof(AiAuthenticationMode.OAuthAuthorizationCodePkce), dto.AuthenticationModes);
    }

    [Fact]
    public async Task ClearRefreshLease_RequiresOriginalLeaseOwner()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiConnectionView created = await CreateConnectedAsync(ctx, token, "LeaseOwner");

        Guid activeOwner = Guid.NewGuid();
        ctx.Store.ForceOAuthRefreshLease(created.Id, activeOwner, DateTime.UtcNow.AddMinutes(2));

        bool clearedByExpiredWorker = await ctx.Store.ClearOAuthRefreshLeaseAsync(created.Id, Guid.NewGuid());
        Assert.False(clearedByExpiredWorker);

        (Guid Owner, DateTime ExpiresUtc)? peek = ctx.Store.PeekOAuthRefreshLease(created.Id);
        Assert.NotNull(peek);
        Assert.Equal(activeOwner, peek!.Value.Owner);

        bool clearedByOwner = await ctx.Store.ClearOAuthRefreshLeaseAsync(created.Id, activeOwner);
        Assert.True(clearedByOwner);
        peek = ctx.Store.PeekOAuthRefreshLease(created.Id);
        Assert.Equal(Guid.Empty, peek!.Value.Owner);
    }

    [Fact]
    public async Task CommitUnderLease_RejectsForeignLeaseOwner()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiConnectionView created = await CreateConnectedAsync(ctx, token, "ForeignLease");
        AiCredentialDto credential = (await ctx.Store.GetCredentialForConnectionAsync(created.Id))!;

        Guid activeOwner = Guid.NewGuid();
        ctx.Store.ForceOAuthRefreshLease(created.Id, activeOwner, DateTime.UtcNow.AddMinutes(2));

        AiConnectionDto connection = (await ctx.Store.GetConnectionAsync(created.Id))!;
        var forged = new AiCredentialDto
        {
            Id = credential.Id,
            ConnectionId = created.Id,
            ProtectedPayload = credential.ProtectedPayload,
            ProtectionPurpose = credential.ProtectionPurpose,
            KeyRingFingerprint = credential.KeyRingFingerprint,
            MaterialKind = credential.MaterialKind,
            CreatedUtc = credential.CreatedUtc,
            CreatedBy = credential.CreatedBy,
            RotatedUtc = DateTime.UtcNow,
            RotatedBy = AiTestContext.Actor,
            Revision = credential.Revision + 1,
            OAuthTokenRevision = credential.OAuthTokenRevision + 1,
        };

        bool committed = await ctx.Store.TryCommitOAuthCredentialUnderLeaseAsync(
            connection,
            connection.Revision,
            forged,
            Guid.NewGuid(),
            credential.Revision,
            credential.OAuthTokenRevision,
            DateTime.UtcNow,
            new AiConnectionAuditDto
            {
                Id = Guid.NewGuid(),
                OccurredUtc = DateTime.UtcNow,
                ActorKey = AiTestContext.Actor,
                Action = "test",
                ConnectionId = created.Id,
                ProviderId = created.ProviderId,
                SiteRootKey = created.SiteScopeKey,
            },
            "test");
        Assert.False(committed);

        AiCredentialDto still = (await ctx.Store.GetCredentialForConnectionAsync(created.Id))!;
        Assert.Equal(credential.Revision, still.Revision);
        Assert.Equal(credential.OAuthTokenRevision, still.OAuthTokenRevision);
        Assert.Equal(activeOwner, still.RefreshLeaseOwner);
    }

    [Fact]
    public async Task Reauthorize_IncrementsTokenRevision_Monotonically()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiConnectionView created = await CreateConnectedAsync(ctx, token, "ReauthMono");
        Assert.Equal(1, (await ctx.Store.GetCredentialForConnectionAsync(created.Id))!.OAuthTokenRevision);

        AiConnectionView refreshed = await ctx.OAuth.RefreshAsync(
            new AiOAuthRefreshRequest { ConnectionId = created.Id, ExpectedTokenRevision = 1 },
            AiTestContext.Actor);
        Assert.Equal(2, (await ctx.Store.GetCredentialForConnectionAsync(refreshed.Id))!.OAuthTokenRevision);

        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(
            await ReauthBeginRequestAsync(ctx, refreshed, "ReauthMono"),
            AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;
        AiConnectionView reauthed = await ctx.OAuth.CompleteCallbackAsync(
            new AiOAuthCompleteRequest("code", begin.State),
            AiTestContext.Actor);

        Assert.Equal(3, (await ctx.Store.GetCredentialForConnectionAsync(reauthed.Id))!.OAuthTokenRevision);
    }

    [Fact]
    public async Task Reauthorize_StaleExpectedRevision_Rejected()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiConnectionView created = await CreateConnectedAsync(ctx, token, "StaleReauth");

        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(
            await ReauthBeginRequestAsync(ctx, created, "StaleReauth"),
            AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;

        await ctx.OAuth.RefreshAsync(
            new AiOAuthRefreshRequest { ConnectionId = created.Id, ExpectedTokenRevision = 1 },
            AiTestContext.Actor);

        await Assert.ThrowsAsync<AiConnectionConcurrencyException>(() =>
            ctx.OAuth.CompleteCallbackAsync(new AiOAuthCompleteRequest("code", begin.State), AiTestContext.Actor));
    }

    [Fact]
    public async Task Reauthorize_CannotTargetApiKeyConnection()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiConnectionView apiKey = await ctx.Core.CreateApiKeyConnectionAsync("ApiKeyTarget");

        var request = new AiOAuthBeginRequest
        {
            ProviderId = FakeAiProvider.Id,
            RedirectUri = OAuthAiTestContext.RedirectUri,
            ConnectionId = apiKey.Id,
            SiteScopeKey = apiKey.SiteScopeKey,
            DisplayName = apiKey.DisplayName,
            ExpectedConnectionRevision = apiKey.Revision,
            ExpectedCredentialRevision = 1,
            ExpectedTokenRevision = 1,
        };

        await Assert.ThrowsAsync<AiOAuthAuthorizationException>(() =>
            ctx.OAuth.BeginAsync(request, AiTestContext.Actor));
    }

    [Fact]
    public async Task Reauthorize_MismatchedSiteScope_Rejected()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiConnectionView created = await CreateConnectedAsync(ctx, token, "SiteBound", AiTestContext.SiteA);
        AiCredentialDto credential = (await ctx.Store.GetCredentialForConnectionAsync(created.Id))!;

        var request = new AiOAuthBeginRequest
        {
            ProviderId = FakeAiProvider.Id,
            RedirectUri = OAuthAiTestContext.RedirectUri,
            ConnectionId = created.Id,
            SiteScopeKey = AiTestContext.SiteB,
            DisplayName = created.DisplayName,
            ExpectedConnectionRevision = created.Revision,
            ExpectedCredentialRevision = credential.Revision,
            ExpectedTokenRevision = credential.OAuthTokenRevision,
        };

        await Assert.ThrowsAsync<AiOAuthAuthorizationException>(() =>
            ctx.OAuth.BeginAsync(request, AiTestContext.Actor));
    }

    [Fact]
    public async Task Complete_RejectsWhenServerRegistrationChanges()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest("StaleReg"), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;

        ctx.Core.Options.CurrentValue.OAuthProviders[0].ClientId = "rotated-client";

        await Assert.ThrowsAsync<AiOAuthAuthorizationException>(() =>
            ctx.OAuth.CompleteCallbackAsync(new AiOAuthCompleteRequest("code", begin.State), AiTestContext.Actor));
    }

    [Fact]
    public async Task Refresh_RejectsWhenPersistedClientNoLongerMatchesRegistration()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiConnectionView created = await CreateConnectedAsync(ctx, token, "StaleClient");

        ctx.Core.Options.CurrentValue.OAuthProviders[0].ClientId = "new-client";

        await Assert.ThrowsAsync<AiOAuthAuthorizationException>(() =>
            ctx.OAuth.RefreshAsync(
                new AiOAuthRefreshRequest { ConnectionId = created.Id, ExpectedTokenRevision = 1 },
                AiTestContext.Actor));
    }

    [Fact]
    public async Task Disconnect_WhileRefreshLeaseHeld_Fails()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiConnectionView created = await CreateConnectedAsync(ctx, token, "RefreshVsDisconnect");

        ctx.Store.ForceOAuthRefreshLease(created.Id, Guid.NewGuid(), DateTime.UtcNow.AddMinutes(2));

        await Assert.ThrowsAsync<AiConnectionConcurrencyException>(() =>
            ctx.OAuth.DisconnectAsync(created.Id, AiTestContext.Actor));

        Assert.NotNull(await ctx.Store.GetCredentialForConnectionAsync(created.Id));
    }

    [Fact]
    public async Task Refresh_AfterDisconnect_Fails()
    {
        var token = new FakeAiOAuthTokenClient();
        var ctx = new OAuthAiTestContext(token);
        AiConnectionView created = await CreateConnectedAsync(ctx, token, "DisconnectFirst");

        await ctx.OAuth.DisconnectAsync(created.Id, AiTestContext.Actor);

        await Assert.ThrowsAsync<AiConnectionPolicyException>(() =>
            ctx.OAuth.RefreshAsync(
                new AiOAuthRefreshRequest { ConnectionId = created.Id, ExpectedTokenRevision = 1 },
                AiTestContext.Actor));
    }

    private static async Task<AiConnectionView> CreateConnectedAsync(
        OAuthAiTestContext ctx,
        FakeAiOAuthTokenClient token,
        string name,
        Guid? site = null)
    {
        AiOAuthBeginResult begin = await ctx.OAuth.BeginAsync(ctx.BeginRequest(name, site), AiTestContext.Actor);
        token.ExpectedNonce = (await ctx.Store.GetOAuthTransactionByStateAsync(begin.State))!.Nonce;
        return await ctx.OAuth.CompleteCallbackAsync(
            new AiOAuthCompleteRequest("code", begin.State),
            AiTestContext.Actor);
    }

    private static async Task<AiOAuthBeginRequest> ReauthBeginRequestAsync(
        OAuthAiTestContext ctx,
        AiConnectionView connection,
        string displayName)
    {
        AiCredentialDto credential = await ctx.Store.GetCredentialForConnectionAsync(connection.Id)
            ?? throw new InvalidOperationException("Missing credential.");
        return new AiOAuthBeginRequest
        {
            ProviderId = FakeAiProvider.Id,
            RedirectUri = OAuthAiTestContext.RedirectUri,
            ConnectionId = connection.Id,
            SiteScopeKey = connection.SiteScopeKey,
            DisplayName = displayName,
            EndpointBaseUrl = connection.EndpointBaseUrl,
            ModelId = connection.ModelId,
            ExpectedConnectionRevision = connection.Revision,
            ExpectedCredentialRevision = credential.Revision,
            ExpectedTokenRevision = credential.OAuthTokenRevision,
        };
    }
}