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
}