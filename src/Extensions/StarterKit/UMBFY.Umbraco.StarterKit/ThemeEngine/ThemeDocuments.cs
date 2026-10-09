using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Persisted theme package document (definition + configuration snapshot).
/// </summary>
public sealed record ThemePackageDocument(
    string SchemaVersion,
    ThemeMetadata Metadata,
    ThemeConfiguration Configuration);

/// <summary>
/// Immutable theme revision snapshot.
/// </summary>
public sealed record ThemeRevision(
    Guid RevisionId,
    string ThemeId,
    int RevisionNumber,
    ThemeRevisionState State,
    ThemeConfiguration Configuration,
    string ConfigurationHash,
    string? ChangeDescription,
    string? CreatedBy,
    DateTimeOffset CreatedUtc);

/// <summary>
/// Site activation record.
/// </summary>
public sealed record ThemeActivation(
    string SiteScopeId,
    string ActiveThemeId,
    Guid PublishedRevisionId,
    long RowVersion,
    DateTimeOffset UpdatedUtc,
    string? UpdatedBy);

/// <summary>
/// Stored theme header (without full configuration).
/// </summary>
public sealed record ThemeRecord(
    ThemeMetadata Metadata,
    Guid? PublishedRevisionId,
    Guid? DraftRevisionId,
    long RowVersion,
    DateTimeOffset CreatedUtc,
    DateTimeOffset UpdatedUtc);

public static class ThemeDocumentSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        PropertyNameCaseInsensitive = false,
        AllowTrailingCommas = false,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static string SerializePackage(ThemePackageDocument document) =>
        JsonSerializer.Serialize(document, Options);

    public static ThemePackageDocument DeserializePackage(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        if (Encoding.UTF8.GetByteCount(json) > ThemeConstants.MaxImportBytes)
        {
            throw new InvalidOperationException($"Theme import exceeds {ThemeConstants.MaxImportBytes} bytes.");
        }

        if (json.Contains("<script", StringComparison.OrdinalIgnoreCase) ||
            json.Contains("javascript:", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Theme import rejected: potentially unsafe content.");
        }

        ThemePackageDocument? document = JsonSerializer.Deserialize<ThemePackageDocument>(json, Options);
        return document ?? throw new JsonException("Theme package deserialized to null.");
    }

    public static string SerializeConfiguration(ThemeConfiguration configuration) =>
        JsonSerializer.Serialize(configuration, Options);

    public static ThemeConfiguration DeserializeConfiguration(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        ThemeConfiguration? configuration = JsonSerializer.Deserialize<ThemeConfiguration>(json, Options);
        return configuration ?? throw new JsonException("Theme configuration deserialized to null.");
    }

    public static string ComputeHash(string configurationJson)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(configurationJson));
        return Convert.ToHexString(hash);
    }
}
