using UMBFY.Umbraco.ContentStudio.AI.Abstractions;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

/// <summary>
/// Test-only provider. It never opens a socket: it records the resolved connection it was handed so tests can assert
/// what a real provider package would receive.
/// </summary>
internal sealed class FakeAiProvider : IContentStudioAiProvider, IAiConnectionTester, IAiModelCatalog
{
    public const string Id = "umbfy.test.fake";
    public const string RegionFieldId = "region";
    public const string ApiKeyFieldId = "apiKey";

    public FakeAiProvider(params AiAuthenticationMode[] modes)
        : this(false, modes)
    {
    }

    public FakeAiProvider(bool oauthFoundation, params AiAuthenticationMode[] modes)
    {
        OAuthFoundation = oauthFoundation;
        Modes = modes.Length == 0
            ? oauthFoundation
                ? [AiAuthenticationMode.ApiKeyHeader, AiAuthenticationMode.OAuthAuthorizationCodePkce]
                : [AiAuthenticationMode.ApiKeyHeader, AiAuthenticationMode.BearerToken, AiAuthenticationMode.None, AiAuthenticationMode.TrustedLocalEndpoint]
            : modes;
    }

    public bool OAuthFoundation { get; }

    public IReadOnlyList<AiAuthenticationMode> Modes { get; }

    public string ProviderId => Id;

    public string ContractVersion => ContentStudioAiContractVersions.Current;

    public AiResolvedConnection? LastConnection { get; private set; }

    public int Calls { get; private set; }

    public Func<AiResolvedConnection, AiProviderHealthResult>? OnTest { get; set; }

    public AiProviderDescriptor GetDescriptor() =>
        new(
            Id,
            "Fake provider",
            "Test-only provider.",
            ContractVersion,
            Modes,
            new AiProviderCapabilities(
                TextGeneration: false,
                StructuredOutput: false,
                StructuredOutputMode: AiStructuredOutputMode.Unsupported,
                ModelListing: true,
                ConnectionTesting: true,
                UsageReporting: false,
                CostEstimation: false,
                ImageGeneration: false,
                VisionAnalysis: false,
                Cancellation: true,
                OAuthAuthorizationCodePkce: OAuthFoundation,
                UnattendedSubscriptionInference: false),
            [
                new AiConfigurationFieldDescriptor(RegionFieldId, "Region", AiConfigurationFieldKind.Text, false, null, null),
                new AiConfigurationFieldDescriptor(ApiKeyFieldId, "API key", AiConfigurationFieldKind.Password, false, null, null),
            ]);

    public Task<AiProviderHealthResult> TestConnectionAsync(AiResolvedConnection connection, CancellationToken cancellationToken = default)
    {
        LastConnection = connection;
        Calls++;
        return Task.FromResult(OnTest?.Invoke(connection) ?? new AiProviderHealthResult(true, "ok"));
    }

    public Task<IReadOnlyList<AiModelDescriptor>> ListModelsAsync(AiResolvedConnection connection, CancellationToken cancellationToken = default)
    {
        LastConnection = connection;
        Calls++;
        return Task.FromResult<IReadOnlyList<AiModelDescriptor>>(
        [
            new AiModelDescriptor("model-a", "Model A", ["text"]) { Billing = AiModelBilling.Paid, Price = new AiModelPrice(0.5m, 2m, "USD") },
            new AiModelDescriptor("model-b", "Model B", []),
        ]);
    }
}
