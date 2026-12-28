namespace UMBFY.Umbraco.StarterKit.AssetPipeline.Storage;

/// <summary>
/// Capability flags for shared/cloud asset storage providers.
/// </summary>
[Flags]
public enum AssetStorageCapabilities
{
    None = 0,
    ImmutableWrite = 1,
    Read = 2,
    Exists = 4,
    Metadata = 8,
    IntegrityVerification = 16,
    ControlledDelete = 32,
    PublicUrlResolution = 64,
    LocalDev = ImmutableWrite | Read | Exists | Metadata | IntegrityVerification | ControlledDelete,
    SharedBlob = ImmutableWrite | Read | Exists | Metadata | IntegrityVerification | ControlledDelete | PublicUrlResolution,
}

/// <summary>
/// Extended storage provider for shared/cloud backends. Local provider implements this.
/// </summary>
public interface ISharedAssetStorageProvider : IAssetStorageProvider
{
    AssetStorageCapabilities Capabilities { get; }

    Task<AssetObjectMetadata?> GetMetadataAsync(string path, CancellationToken cancellationToken = default);

    Task<bool> VerifyIntegrityAsync(string path, string expectedSha256Hex, CancellationToken cancellationToken = default);

    Task DeleteAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolves a public URL when the provider supports CDN/origin serving.
    /// Returns null when the caller should use the local delivery endpoint.
    /// </summary>
    string? TryResolvePublicUrl(string path);
}

public sealed record AssetObjectMetadata(
    string Path,
    long SizeBytes,
    string ContentType,
    DateTimeOffset CreatedUtc,
    string? ContentHash);
