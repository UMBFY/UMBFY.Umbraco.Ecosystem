using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.Ai;

/// <summary>Discovers DI-registered AI providers and exposes only valid, compatible descriptors.</summary>
public interface IContentStudioAiProviderRegistry
{
    /// <summary>Valid installed providers (unique id, compatible contract, complete metadata).</summary>
    IReadOnlyList<AiProviderDescriptor> GetAvailableProviders();

    /// <summary>Providers that registered but failed validation (safe reasons only; no secrets).</summary>
    IReadOnlyList<ContentStudioAiProviderRejection> GetRejectedProviders();
}

public sealed record ContentStudioAiProviderRejection(string? ProviderId, string Reason);
