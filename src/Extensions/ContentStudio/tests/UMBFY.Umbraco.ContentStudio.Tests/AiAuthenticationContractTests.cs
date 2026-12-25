using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class AiAuthenticationContractTests
{
    [Fact]
    public void CredentialMaterials_DoNotLeakSecretsInToString()
    {
        Assert.DoesNotContain("sk-secret", new AiApiKeyCredential("sk-secret").ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("tokensecret", new AiBearerTokenCredential("tokensecret").ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("127.0.0.1", new AiTrustedLocalEndpointCredential("http://127.0.0.1:11434").ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(
            "secret-access",
            new AiOAuthCredentialMaterial("secret-access", "secret-refresh", null, "acct", ["s"], AiOAuthConnectionStatus.Connected, true, 1)
                .ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void ResolvedConnection_ToString_RedactsCredential()
    {
        var connection = new AiResolvedConnection(
            "c1",
            "fake",
            "https://example.test",
            "model",
            new Dictionary<string, string>(),
            "sk-live-secret",
            new AiApiKeyCredential("sk-live-secret"));

        string text = connection.ToString();
        Assert.Contains("redacted", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("sk-live-secret", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ImplementedModes_ExcludeReservedEnterpriseFlows()
    {
        Assert.True(AiImplementedAuthenticationModes.IsImplementedForConnectionConfiguration(AiAuthenticationMode.ApiKeyHeader));
        Assert.True(AiImplementedAuthenticationModes.IsImplementedForConnectionConfiguration(AiAuthenticationMode.TrustedLocalEndpoint));
        Assert.False(AiImplementedAuthenticationModes.IsImplementedForConnectionConfiguration(AiAuthenticationMode.OAuthAuthorizationCodePkce));
        Assert.False(AiImplementedAuthenticationModes.IsImplementedForConnectionConfiguration(AiAuthenticationMode.ManagedIdentity));
        Assert.False(AiImplementedAuthenticationModes.IsImplementedForConnectionConfiguration(AiAuthenticationMode.WorkloadIdentityFederation));
        Assert.True(AiImplementedAuthenticationModes.IsSupportedByFoundation(AiAuthenticationMode.OAuthAuthorizationCodePkce));
        Assert.Contains(AiAuthenticationMode.OAuthAuthorizationCodePkce, AiImplementedAuthenticationModes.ForFoundationInfrastructure);
    }

    [Fact]
    public void ProviderDto_FiltersUnimplementedAuthenticationModes()
    {
        var descriptor = new AiProviderDescriptor(
            "fake",
            "Fake",
            "Test",
            "1.1",
            [
                AiAuthenticationMode.ApiKeyHeader,
                AiAuthenticationMode.OAuthAuthorizationCodePkce,
                AiAuthenticationMode.ManagedIdentity,
            ],
            new AiProviderCapabilities(
                true, false, AiStructuredOutputMode.Unsupported, false, true, false, false, false, false, true),
            [new AiConfigurationFieldDescriptor("apiKey", "API key", AiConfigurationFieldKind.Password, true, null, null)]);

        Api.ContentStudioAiProviderDto dto = Api.ContentStudioAiProviderDto.From(descriptor);

        Assert.Equal(["ApiKeyHeader"], dto.AuthenticationModes);
        Assert.DoesNotContain("OAuthAuthorizationCodePkce", dto.AuthenticationModes);
        Assert.DoesNotContain("ManagedIdentity", dto.AuthenticationModes);
        // Dual-auth informational option is present but not operational by default.
        Assert.Contains(dto.AccountAuthorizationOptions, o =>
            o.Mode == nameof(AiAuthenticationMode.OAuthAuthorizationCodePkce) && !o.Operational);
    }

    [Fact]
    public void ProviderDto_DoesNotAdvertiseOperationalOAuthFromFoundationFlagsAlone()
    {
        var descriptor = new AiProviderDescriptor(
            "fake",
            "Fake",
            "Test",
            "1.1",
            [AiAuthenticationMode.ApiKeyHeader, AiAuthenticationMode.OAuthAuthorizationCodePkce],
            new AiProviderCapabilities(
                true, false, AiStructuredOutputMode.Unsupported, false, true, false, false, false, false, true,
                OAuthAuthorizationCodePkce: true),
            []);

        var options = new ContentStudioAiOptions
        {
            OAuthFoundationEnabled = true,
            AdvertiseOAuthInSettings = true,
        };
        Api.ContentStudioAiProviderDto dto = Api.ContentStudioAiProviderDto.From(descriptor, options);
        Assert.DoesNotContain("OAuthAuthorizationCodePkce", dto.AuthenticationModes);
        Assert.Contains(dto.AccountAuthorizationOptions, o =>
            o.Mode == nameof(AiAuthenticationMode.OAuthAuthorizationCodePkce) && !o.Operational);
    }
}
