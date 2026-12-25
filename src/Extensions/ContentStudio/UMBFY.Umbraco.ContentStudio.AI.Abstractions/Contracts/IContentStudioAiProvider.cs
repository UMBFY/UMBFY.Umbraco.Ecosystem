namespace UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

/// <summary>
/// Stable provider identity. Capability work is on the focused interfaces; unsupported operations are simply absent.
/// </summary>
public interface IContentStudioAiProvider
{
    /// <summary>Stable unique id, e.g. <c>umbfy.contentstudio.ai.openai</c>.</summary>
    string ProviderId { get; }

    /// <summary>Major.minor of the Abstractions contract this provider was built against.</summary>
    string ContractVersion { get; }

    AiProviderDescriptor GetDescriptor();
}

public interface IAiConnectionTester
{
    Task<AiProviderHealthResult> TestConnectionAsync(AiResolvedConnection connection, CancellationToken cancellationToken = default);
}

public interface IAiModelCatalog
{
    Task<IReadOnlyList<AiModelDescriptor>> ListModelsAsync(AiResolvedConnection connection, CancellationToken cancellationToken = default);
}

public interface IAiTextGenerator
{
    Task<AiTextGenerationResult> GenerateTextAsync(
        AiResolvedConnection connection,
        AiTextGenerationRequest request,
        CancellationToken cancellationToken = default);
}

public interface IAiStructuredGenerator
{
    Task<AiStructuredGenerationResult> GenerateStructuredAsync(
        AiResolvedConnection connection,
        AiStructuredGenerationRequest request,
        CancellationToken cancellationToken = default);
}

/// <summary>Optional (contract 1.3). Makes one picture from a description.</summary>
public interface IAiImageGenerator
{
    /// <summary>
    /// The setting that names the picture model. A connection can allow several: Content Studio puts the one that was chosen
    /// for the job here, so read it from the settings on every call.
    /// </summary>
    const string ImageModelSettingId = "imageModel";

    /// <summary>Whether a connection with these settings can make pictures, for example because an image model is chosen.</summary>
    bool CanGenerateImages(IReadOnlyDictionary<string, string> settings);

    /// <summary>Returns the picture itself. A provider never follows a link in the answer to fetch it.</summary>
    Task<AiImageGenerationResult> GenerateImageAsync(
        AiResolvedConnection connection,
        AiImageGenerationRequest request,
        CancellationToken cancellationToken = default);
}
