using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class AiAccountAuthorizationOperationalGateTests
{
    private static AiProviderDescriptor DescriptorWithOAuth(string providerId = "umbfy.contentstudio.ai.openai") =>
        new(
            providerId,
            "OpenAI",
            "Test",
            "1.1",
            [AiAuthenticationMode.ApiKeyHeader, AiAuthenticationMode.OAuthAuthorizationCodePkce],
            new AiProviderCapabilities(
                true, false, AiStructuredOutputMode.Unsupported, false, true, false, false, false, false, true,
                OAuthAuthorizationCodePkce: true),
            []);

    [Fact]
    public void FlagsAlone_NeverMakeAccountAuthorizationOperational()
    {
        var options = new ContentStudioAiOptions
        {
            OAuthFoundationEnabled = true,
            AdvertiseOAuthInSettings = true,
            OfficialAccountAuthorizationApproved = false,
            OAuthProviders = [],
        };

        Assert.False(AiAccountAuthorizationOperationalGate.IsOperationalInSettings(DescriptorWithOAuth(), options));

        Api.ContentStudioAiProviderDto dto = Api.ContentStudioAiProviderDto.From(DescriptorWithOAuth(), options);
        Assert.Contains(dto.AccountAuthorizationOptions, o =>
            o.Mode == nameof(AiAuthenticationMode.OAuthAuthorizationCodePkce) && !o.Operational);
    }

    [Fact]
    public void OfficialApprovalWithoutImplementedAdapter_RemainsNonOperational()
    {
        var options = new ContentStudioAiOptions
        {
            OAuthFoundationEnabled = true,
            AdvertiseOAuthInSettings = true,
            OfficialAccountAuthorizationApproved = true,
            OAuthProviders =
            [
                new AiOAuthProviderRegistration
                {
                    ProviderId = "umbfy.contentstudio.ai.openai",
                    ClientId = "",
                    Authority = "https://issuer.example",
                },
            ],
        };

        Assert.False(AiAccountAuthorizationOperationalGate.IsOperationalInSettings(DescriptorWithOAuth(), options));
    }

    [Fact]
    public void FullGate_MakesAccountAuthorizationOperational()
    {
        const string providerId = "umbfy.contentstudio.ai.openai";
        var options = new ContentStudioAiOptions
        {
            OAuthFoundationEnabled = true,
            AdvertiseOAuthInSettings = true,
            OfficialAccountAuthorizationApproved = true,
            OAuthProviders =
            [
                new AiOAuthProviderRegistration
                {
                    ProviderId = providerId,
                    ClientId = "client-id",
                    Authority = "https://issuer.example",
                    SupportsPlanUsageAuthorization = true,
                },
            ],
        };

        Assert.True(AiAccountAuthorizationOperationalGate.ProviderDeclaresOAuth(DescriptorWithOAuth(providerId)));
        Assert.True(AiAccountAuthorizationOperationalGate.HasImplementedOAuthAdapter(options, providerId));
        Assert.True(AiAccountAuthorizationOperationalGate.IsOperationalInSettings(DescriptorWithOAuth(providerId), options));

        Api.ContentStudioAiProviderDto dto = Api.ContentStudioAiProviderDto.From(DescriptorWithOAuth(providerId), options);
        Assert.Contains(dto.AccountAuthorizationOptions, o =>
            o.Mode == nameof(AiAuthenticationMode.OAuthAuthorizationCodePkce) && o.Operational);
        Assert.DoesNotContain("OAuthAuthorizationCodePkce", dto.AuthenticationModes);
    }

    [Fact]
    public void ProviderWithoutDeclaredOAuth_IsNeverOperational()
    {
        var descriptor = new AiProviderDescriptor(
            "fake",
            "Fake",
            "Test",
            "1.1",
            [AiAuthenticationMode.ApiKeyHeader],
            new AiProviderCapabilities(
                true, false, AiStructuredOutputMode.Unsupported, false, true, false, false, false, false, true),
            []);
        var options = new ContentStudioAiOptions
        {
            OAuthFoundationEnabled = true,
            AdvertiseOAuthInSettings = true,
            OfficialAccountAuthorizationApproved = true,
            OAuthProviders =
            [
                new AiOAuthProviderRegistration
                {
                    ProviderId = "fake",
                    ClientId = "client",
                    Authority = "https://issuer.example",
                },
            ],
        };

        Assert.False(AiAccountAuthorizationOperationalGate.IsOperationalInSettings(descriptor, options));
    }
}
