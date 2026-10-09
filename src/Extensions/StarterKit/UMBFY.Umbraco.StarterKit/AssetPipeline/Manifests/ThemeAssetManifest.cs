using System.Text.Json;
using System.Text.Json.Serialization;
using UMBFY.Umbraco.StarterKit.Core;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline;

/// <summary>
/// Versioned theme asset manifest metadata.
/// </summary>
public sealed record ThemeAssetManifest(
    int SchemaVersion,
    string SiteScopeId,
    string ThemeId,
    Guid RevisionId,
    string CompilerVersion,
    string ContentHash,
    string RelativePath,
    long ByteLength,
    string ContentType,
    DateTimeOffset CreatedUtc,
    string Integrity,
    AssetPublicationState PublicationState,
    IReadOnlyList<ThemeAssetManifestEntry> Assets,
    IReadOnlyList<string> Diagnostics)
{
    public const int CurrentSchemaVersion = 1;
}

public sealed record ThemeAssetManifestEntry(
    string Type,
    string Path,
    string ContentType,
    string ContentHash,
    long ByteLength);

public enum AssetPublicationState
{
    Prepared = 0,
    Active = 1,
    Preview = 2,
    Superseded = 3,
    Failed = 4,
}

public static class ThemeAssetManifestSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static string Serialize(ThemeAssetManifest manifest) =>
        JsonSerializer.Serialize(manifest, Options);

    public static ThemeAssetManifest Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        ThemeAssetManifest? manifest = JsonSerializer.Deserialize<ThemeAssetManifest>(json, Options);
        return manifest ?? throw new JsonException("Theme asset manifest deserialized to null.");
    }
}

/// <summary>
/// Persistence boundary for revision manifests and active site pointers.
/// </summary>
public interface IThemeAssetManifestStore
{
    Task SaveRevisionManifestAsync(ThemeAssetManifest manifest, CancellationToken cancellationToken = default);

    Task<ThemeAssetManifest?> GetRevisionManifestAsync(
        string themeId,
        Guid revisionId,
        CancellationToken cancellationToken = default);

    Task SetActiveAsync(string siteScopeId, ThemeAssetManifest manifest, CancellationToken cancellationToken = default);

    Task<ThemeAssetManifest?> GetActiveAsync(string siteScopeId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ThemeAssetManifest>> ListActiveAsync(CancellationToken cancellationToken = default);
}

public static class ThemeAssetManifestFactory
{
    public static ThemeAssetManifest Create(
        string siteScopeId,
        string themeId,
        Guid revisionId,
        CssCompilationResult compilation,
        string relativePath,
        AssetPublicationState state) =>
        new(
            SchemaVersion: ThemeAssetManifest.CurrentSchemaVersion,
            SiteScopeId: siteScopeId,
            ThemeId: themeId,
            RevisionId: revisionId,
            CompilerVersion: compilation.CompilerVersion,
            ContentHash: compilation.ContentHash,
            RelativePath: relativePath,
            ByteLength: compilation.ByteLength,
            ContentType: "text/css",
            CreatedUtc: DateTimeOffset.UtcNow,
            Integrity: AssetPipeline.Compilation.CssContentHasher.ToIntegrity(compilation.ContentHash),
            PublicationState: state,
            Assets:
            [
                new ThemeAssetManifestEntry(
                    Type: "theme-css",
                    Path: relativePath,
                    ContentType: "text/css",
                    ContentHash: compilation.ContentHash,
                    ByteLength: compilation.ByteLength),
            ],
            Diagnostics: compilation.Diagnostics);

    public static string SchemaId => StarterKitSchemaVersions.ThemeAssetManifest;
}
