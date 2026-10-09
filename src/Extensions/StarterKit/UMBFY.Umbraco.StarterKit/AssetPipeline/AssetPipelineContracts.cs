using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline;

/// <summary>
/// CSS generation boundary for design-token compilation (publishing/CDN belongs to SK-04).
/// </summary>
public interface ICssGenerator
{
    string GenerateCssVariables(IReadOnlyDictionary<string, string> tokens);

    string GenerateFromDesignTokens(DesignTokens tokens);
}

/// <summary>
/// Asset manifest contract for packaged frontend assets.
/// </summary>
public interface IAssetManifest
{
    string PackageId { get; }

    IReadOnlyList<string> AssetPaths { get; }
}

/// <summary>
/// Storage provider abstraction for generated design assets.
/// </summary>
public interface IAssetStorageProvider
{
    Task WriteAsync(string path, Stream content, CancellationToken cancellationToken = default);

    Task<Stream?> OpenReadAsync(string path, CancellationToken cancellationToken = default);
}
