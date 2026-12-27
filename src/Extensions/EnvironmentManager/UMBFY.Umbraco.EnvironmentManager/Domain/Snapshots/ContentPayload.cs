using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

/// <summary>
/// A document or media item as it travels between sites: keys instead of ids, and values as they are stored.
/// What is published is what counts; edits that are not published yet stay on the site they were made on.
/// </summary>
public sealed record ContentPayload
{
    public Guid Key { get; init; }

    public Guid TypeKey { get; init; }

    public string TypeAlias { get; init; } = string.Empty;

    /// <summary>Null at the root of the tree.</summary>
    public Guid? ParentKey { get; init; }

    public int SortOrder { get; init; }

    public Guid? TemplateKey { get; init; }

    public string? TemplateAlias { get; init; }

    /// <summary>Name for content that does not vary by culture.</summary>
    public string? Name { get; init; }

    public IReadOnlyList<ContentPayloadCulture> Cultures { get; init; } = [];

    public bool Published { get; init; }

    [JsonConverter(typeof(ContentPayloadValuesConverter))]
    public IReadOnlyList<ContentPayloadValue> Values { get; init; } = [];

    public IReadOnlyList<ContentPayloadFile> Files { get; init; } = [];

    /// <summary>In the form a snapshot item is made from.</summary>
    public JsonNode ToCanonical() => JsonSerializer.SerializeToNode(this, JsonSerializerOptions.Web)!;

    public static ContentPayload Parse(string canonicalData) =>
        JsonSerializer.Deserialize<ContentPayload>(canonicalData, JsonSerializerOptions.Web)
        ?? throw new InvalidOperationException("The content could not be read.");
}

public sealed record ContentPayloadCulture(string Culture, string Name, bool Published);

/// <summary>A stored value as invariant text. The property type on the target says what it is stored as.</summary>
public sealed record ContentPayloadValue(string Alias, string? Culture, string? Segment, string Value);

/// <summary>
/// Writes the values as one object, named "alias", "alias|culture" or "alias|culture|segment", so that a difference is
/// shown as the property it is in and not as a position in a list.
/// </summary>
public sealed class ContentPayloadValuesConverter : JsonConverter<IReadOnlyList<ContentPayloadValue>>
{
    public override IReadOnlyList<ContentPayloadValue> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        Dictionary<string, string> values = JsonSerializer.Deserialize<Dictionary<string, string>>(ref reader) ?? [];
        return values.Select(v => FromName(v.Key, v.Value)).ToArray();
    }

    public override void Write(Utf8JsonWriter writer, IReadOnlyList<ContentPayloadValue> value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        foreach (ContentPayloadValue item in value)
        {
            string name = item.Segment is not null
                ? $"{item.Alias}|{item.Culture}|{item.Segment}"
                : item.Culture is not null ? $"{item.Alias}|{item.Culture}" : item.Alias;
            writer.WriteString(name, item.Value);
        }

        writer.WriteEndObject();
    }

    private static ContentPayloadValue FromName(string name, string value)
    {
        string[] parts = name.Split('|', 3);
        return new ContentPayloadValue(
            parts[0],
            parts.Length > 1 && parts[1].Length > 0 ? parts[1] : null,
            parts.Length > 2 ? parts[2] : null,
            value);
    }
}

/// <summary>A file in the media file system; the path is relative to it.</summary>
public sealed record ContentPayloadFile(string Path, string Sha256, long Length);

/// <summary>What a snapshot says about an item besides its content. Not part of what is compared.</summary>
public static class ContentAttributes
{
    /// <summary>
    /// The item is only in the snapshot because a picked item is below it. It is deployed when the target does not have
    /// it, and never updated.
    /// </summary>
    public const string Context = "context";

    /// <summary>A published document with edits that are not published.</summary>
    public const string PendingEdits = "pendingEdits";

    public const string Updated = "updatedUtc";
}

/// <summary>Finds what stored values point at.</summary>
public static partial class ContentReferences
{
    public static IEnumerable<Guid> Media(string value) =>
        Keys(MediaUdi().Matches(value)).Concat(Keys(MediaKey().Matches(value)));

    /// <summary>Element types of the blocks in the value.</summary>
    public static IEnumerable<Guid> ElementTypes(string value) => Keys(ContentTypeKey().Matches(value));

    private static IEnumerable<Guid> Keys(IEnumerable<Match> matches) =>
        matches.Select(m => Guid.TryParse(m.Groups[1].Value, out Guid key) ? key : Guid.Empty).Where(k => k != Guid.Empty);

    [GeneratedRegex("umb://media/([0-9a-fA-F]{32})")]
    private static partial Regex MediaUdi();

    // The quotes can be escaped: rich text keeps its blocks as text inside JSON.
    [GeneratedRegex("""\\*"mediaKey\\*"\s*:\s*\\*"([0-9a-fA-F-]{32,36})""")]
    private static partial Regex MediaKey();

    [GeneratedRegex("""\\*"contentTypeKey\\*"\s*:\s*\\*"([0-9a-fA-F-]{32,36})""")]
    private static partial Regex ContentTypeKey();
}
