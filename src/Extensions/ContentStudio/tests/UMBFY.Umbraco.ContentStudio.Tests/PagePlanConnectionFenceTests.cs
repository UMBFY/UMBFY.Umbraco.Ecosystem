using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class PagePlanConnectionFenceTests
{
    [Fact]
    public void ChangedDestinationModelProviderOrSettings_IsRejected_ButCredentialRotationIsAllowed()
    {
        var stored = new AiConnectionDto
        {
            Id = Guid.NewGuid(), ProviderId = "test-provider",
            EndpointBaseUrl = "https://api.provider.example/v1", ModelId = "test-model",
            AuthenticationMode = nameof(AiAuthenticationMode.ApiKeyHeader),
            SettingsJson = """{"region":"eu","mode":"strict"}""",
        };
        string frozen = PagePlanConnectionFence.Capture(stored);
        var resolved = new AiResolvedConnection(stored.Id.ToString("D"), stored.ProviderId,
            stored.EndpointBaseUrl, stored.ModelId,
            new Dictionary<string, string> { ["mode"] = "strict", ["region"] = "eu" },
            null, new AiApiKeyCredential("synthetic-value"));
        Assert.True(PagePlanConnectionFence.Matches(frozen, resolved));
        Assert.True(PagePlanConnectionFence.Matches(frozen,
            resolved with { CredentialMaterial = new AiApiKeyCredential("synthetic-rotated-value") }));
        Assert.False(PagePlanConnectionFence.Matches(frozen, resolved with { Endpoint = "https://other.example/v1" }));
        Assert.False(PagePlanConnectionFence.Matches(frozen, resolved with { ModelId = "different" }));
        Assert.False(PagePlanConnectionFence.Matches(frozen, resolved with { ProviderId = "other" }));
        Assert.False(PagePlanConnectionFence.Matches(frozen, resolved with { Settings = new Dictionary<string, string>() }));
        Assert.False(PagePlanConnectionFence.Matches(frozen, resolved with { CredentialMaterial = new AiBearerTokenCredential("synthetic-value") }));
        Assert.False(PagePlanConnectionFence.Matches(null, resolved));
    }
}
