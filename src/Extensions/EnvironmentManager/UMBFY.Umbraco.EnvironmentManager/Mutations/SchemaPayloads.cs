using System.Text.Json;
using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.EnvironmentManager.Mutations;

/// <summary>
/// The data of a document or element type in a snapshot, as <c>DocumentTypeSnapshotCollector</c> writes it.
/// Null where an older snapshot does not say; that is then left as it is.
/// </summary>
public sealed record ContentTypePayload
{
    public Guid Key { get; init; }
    public string Alias { get; init; } = string.Empty;
    public string? Name { get; init; }
    public string? Description { get; init; }
    public string? Icon { get; init; }
    public bool AllowedAsRoot { get; init; }
    public bool AllowedInLibrary { get; init; }
    public string? Variations { get; init; }
    public Guid? ListView { get; init; }
    public string? DefaultTemplateAlias { get; init; }
    public IReadOnlyList<Reference> AllowedTemplates { get; init; } = [];
    public IReadOnlyList<Reference> Compositions { get; init; } = [];
    public IReadOnlyList<Reference>? AllowedContentTypes { get; init; }
    public Cleanup? HistoryCleanup { get; init; }
    public IReadOnlyList<Group> PropertyGroups { get; init; } = [];
    public IReadOnlyList<Property> OrphanProperties { get; init; } = [];

    public static ContentTypePayload Parse(string canonicalData) =>
        JsonSerializer.Deserialize<ContentTypePayload>(canonicalData, JsonSerializerOptions.Web)
        ?? throw new InvalidOperationException("The document type has no data.");

    public sealed record Reference(Guid? Key, string? Alias);

    public sealed record Cleanup(bool PreventCleanup, int? KeepAllVersionsNewerThanDays, int? KeepLatestVersionPerDayForDays);

    public sealed record Group
    {
        public Guid Key { get; init; }
        public string Alias { get; init; } = string.Empty;
        public string? Name { get; init; }
        public int SortOrder { get; init; }
        public string Type { get; init; } = "Group";
        public IReadOnlyList<Property> Properties { get; init; } = [];
    }

    public sealed record Property
    {
        public Guid Key { get; init; }
        public string Alias { get; init; } = string.Empty;
        public string? Name { get; init; }
        public string? Description { get; init; }
        public Guid DataTypeKey { get; init; }
        public bool Mandatory { get; init; }
        public string? MandatoryMessage { get; init; }
        public string? ValidationRegExp { get; init; }
        public string? ValidationRegExpMessage { get; init; }
        public bool LabelOnTop { get; init; }
        public int SortOrder { get; init; }
        public string? Variations { get; init; }
    }
}

/// <summary>The data of a data type in a snapshot, as <c>DataTypeSnapshotCollector</c> writes it.</summary>
public sealed record DataTypePayload
{
    public Guid Key { get; init; }
    public string Name { get; init; } = string.Empty;
    public string EditorAlias { get; init; } = string.Empty;
    public string? EditorUiAlias { get; init; }
    public string? DatabaseType { get; init; }
    public JsonObject Configuration { get; init; } = [];

    public static DataTypePayload Parse(string canonicalData) =>
        JsonSerializer.Deserialize<DataTypePayload>(canonicalData, JsonSerializerOptions.Web)
        ?? throw new InvalidOperationException("The data type has no data.");

    /// <summary>
    /// Secrets are left out of a snapshot, so each keeps the value this site has. Without one it is left out rather than
    /// filled with the placeholder.
    /// </summary>
    public static JsonObject KeepSecrets(JsonObject sent, JsonObject? existing, string placeholder)
    {
        var result = new JsonObject();
        foreach ((string name, JsonNode? value) in sent)
        {
            JsonNode? here = existing?[name];
            if (value is JsonValue text && text.TryGetValue(out string? s) && s == placeholder)
            {
                if (here is not null)
                {
                    result[name] = here.DeepClone();
                }
            }
            else
            {
                result[name] = value is JsonObject nested ? KeepSecrets(nested, here as JsonObject, placeholder) : value?.DeepClone();
            }
        }

        return result;
    }
}
