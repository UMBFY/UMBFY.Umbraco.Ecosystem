using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class ContentStudioAiProviderRegistryTests
{
    [Fact]
    public void ZeroProviders_ReturnsEmptyAvailable()
    {
        ContentStudioAiProviderRegistry registry = new([], NullLogger<ContentStudioAiProviderRegistry>.Instance);

        Assert.Empty(registry.GetAvailableProviders());
        Assert.Empty(registry.GetRejectedProviders());
    }

    [Fact]
    public void ValidFakeProvider_IsAvailable()
    {
        ContentStudioAiProviderRegistry registry = new(
            [new FakeAiProvider("umbfy.contentstudio.ai.fake", ContentStudioAiContractVersions.Current)],
            NullLogger<ContentStudioAiProviderRegistry>.Instance);

        AiProviderDescriptor descriptor = Assert.Single(registry.GetAvailableProviders());
        Assert.Equal("umbfy.contentstudio.ai.fake", descriptor.ProviderId);
        Assert.Empty(registry.GetRejectedProviders());
    }

    [Fact]
    public void DuplicateProviderId_RejectsSecond()
    {
        ContentStudioAiProviderRegistry registry = new(
            [
                new FakeAiProvider("dup", ContentStudioAiContractVersions.Current),
                new FakeAiProvider("dup", ContentStudioAiContractVersions.Current, displayName: "Other"),
            ],
            NullLogger<ContentStudioAiProviderRegistry>.Instance);

        Assert.Single(registry.GetAvailableProviders());
        Assert.Contains(registry.GetRejectedProviders(), r => r.Reason.Contains("Duplicate", StringComparison.Ordinal));
    }

    [Fact]
    public void IncompatibleContract_IsRejected()
    {
        ContentStudioAiProviderRegistry registry = new(
            [new FakeAiProvider("bad", "99.0")],
            NullLogger<ContentStudioAiProviderRegistry>.Instance);

        Assert.Empty(registry.GetAvailableProviders());
        Assert.Contains(registry.GetRejectedProviders(), r => r.Reason.Contains("Incompatible", StringComparison.Ordinal));
    }

    [Fact]
    public void ThrowingProvider_DoesNotBreakRegistry()
    {
        ContentStudioAiProviderRegistry registry = new(
            [new ThrowingAiProvider(), new FakeAiProvider("ok", ContentStudioAiContractVersions.Current)],
            NullLogger<ContentStudioAiProviderRegistry>.Instance);

        Assert.Single(registry.GetAvailableProviders());
        Assert.NotEmpty(registry.GetRejectedProviders());
    }

    private sealed class FakeAiProvider : IContentStudioAiProvider
    {
        private readonly string _displayName;

        public FakeAiProvider(string id, string contract, string displayName = "Fake")
        {
            ProviderId = id;
            ContractVersion = contract;
            _displayName = displayName;
        }

        public string ProviderId { get; }
        public string ContractVersion { get; }

        public AiProviderDescriptor GetDescriptor() => new(
            ProviderId,
            _displayName,
            "Test provider",
            ContractVersion,
            [AiAuthenticationMode.ApiKeyHeader],
            new AiProviderCapabilities(
                TextGeneration: true,
                StructuredOutput: true,
                StructuredOutputMode: AiStructuredOutputMode.PromptOnly,
                ModelListing: false,
                ConnectionTesting: true,
                UsageReporting: false,
                CostEstimation: false,
                ImageGeneration: false,
                VisionAnalysis: false,
                Cancellation: true),
            [
                new AiConfigurationFieldDescriptor("apiKey", "API key", AiConfigurationFieldKind.Password, true, null, null),
            ]);
    }

    private sealed class ThrowingAiProvider : IContentStudioAiProvider
    {
        public string ProviderId => throw new InvalidOperationException("boom");
        public string ContractVersion => ContentStudioAiContractVersions.Current;
        public AiProviderDescriptor GetDescriptor() => throw new InvalidOperationException("boom");
    }
}
