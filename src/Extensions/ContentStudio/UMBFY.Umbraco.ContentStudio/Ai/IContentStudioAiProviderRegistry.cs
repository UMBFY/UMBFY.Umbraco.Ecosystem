using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.Ai;

/// <summary>Discovers DI-registered AI providers and exposes only valid, compatible descriptors.</summary>
public interface IContentStudioAiProviderRegistry
{
    /// <summary>Valid installed providers (unique id, compatible contract, complete metadata).</summary>
    IReadOnlyList<AiProviderDescriptor> GetAvailableProviders();

    /// <summary>Providers that registered but failed validation (safe reasons only; no secrets).</summary>
    IReadOnlyList<ContentStudioAiProviderRejection> GetRejectedProviders();

    /// <summary>
    /// The validated provider instance for <paramref name="providerId"/>, or <c>null</c> when it is not installed or was
    /// rejected. Callers discover capabilities by casting (<see cref="IAiConnectionTester"/>, <see cref="IAiModelCatalog"/>).
    /// </summary>
    IContentStudioAiProvider? FindProvider(string providerId);
}

public sealed record ContentStudioAiProviderRejection(string? ProviderId, string Reason);
