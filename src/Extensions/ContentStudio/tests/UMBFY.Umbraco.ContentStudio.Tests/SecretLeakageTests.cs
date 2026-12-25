using System.Reflection;
using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Ai.Credentials;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>Response models and audit rows must never carry credential material or ciphertext.</summary>
public sealed class SecretLeakageTests
{
    private static readonly string[] SecretWords = ["secret", "apikey", "password", "token", "protected", "payload", "ciphertext", "credentialvalue"];

    public static IEnumerable<object[]> ResponseTypes() =>
    [
        [typeof(AiConnectionView)],
        [typeof(AiConnectionTestResult)],
        [typeof(AiModelDiscoveryResult)],
        [typeof(AiConnectionAuditView)],
        [typeof(AiConsentView)],
        [typeof(AiConsentPolicyView)],
        [typeof(AiKeyRingHealth)],
        [typeof(GenerationJobView)],
        [typeof(GenerationJobListView)],
        [typeof(GenerationJobEstimate)],
        [typeof(GenerationJobSubmitRequest)],
        [typeof(ProposalView)],
        [typeof(ProposalListView)],
        [typeof(ProposalItemView)],
        [typeof(ProposalSummaryView)],
        [typeof(ProposalHealthImpactNote)],
        [typeof(ProposalDecisionRequest)],
        [typeof(GenerationReadinessView)],
        [typeof(GenerationPlanPreviewView)],
        [typeof(GenerationPlanPreviewItem)],
        [typeof(GenerationPlanPreviewRequest)],
    ];

    [Theory]
    [MemberData(nameof(ResponseTypes))]
    public void ResponseModels_HaveNoSecretShapedProperties(Type type)
    {
        Assert.DoesNotContain(PublicPropertyNames(type), LooksSecret);
    }

    [Fact]
    public async Task SerializedResponses_AndAuditRows_NeverContainTheSecretOrCiphertext()
    {
        var context = new AiTestContext();
        AiConnectionView created = await context.CreateApiKeyConnectionAsync();
        string payload = Assert.Single(context.Store.Credentials).ProtectedPayload;
        await context.GrantConsentAsync(created.Id, AiTestContext.SiteA);
        AiConnectionTestResult test = await context.Connections.TestAsync(created.Id, AiTestContext.Actor);

        string serialized = JsonSerializer.Serialize(new object[]
        {
            created,
            await context.Connections.ListAsync(),
            test,
            await context.Consent.ListAsync(created.Id, null),
            await context.Audit.ListAsync(null, 0, 100),
            await context.KeyRing.CheckAsync(),
        });

        Assert.DoesNotContain(AiTestContext.TestSecret, serialized, StringComparison.Ordinal);
        Assert.DoesNotContain(payload, serialized, StringComparison.Ordinal);
    }

    internal static IEnumerable<string> PublicPropertyNames(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name);

    internal static bool LooksSecret(string propertyName)
    {
        string name = propertyName.ToLowerInvariant();
        return SecretWords.Any(w => name.Contains(w, StringComparison.Ordinal));
    }
}
