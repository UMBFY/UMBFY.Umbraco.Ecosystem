using System.Text.Json;
using System.Text.Json.Serialization;

namespace UMBFY.Umbraco.ContentStudio.ContextIntelligence;

/// <summary>
/// Persisted in <c>jobContextJson</c> for field-generation jobs that opted into business context.
/// Fingerprints only — never prompts or raw knowledge text.
/// </summary>
public sealed class ContextIntelligenceJobContext
{
    [JsonPropertyName("profileId")]
    public Guid ProfileId { get; set; }

    [JsonPropertyName("profileRevision")]
    public int ProfileRevision { get; set; }

    [JsonPropertyName("cultureOverrideId")]
    public Guid CultureOverrideId { get; set; }

    [JsonPropertyName("cultureOverrideRevision")]
    public int CultureOverrideRevision { get; set; }

    [JsonPropertyName("siteRootKey")]
    public Guid SiteRootKey { get; set; }

    [JsonPropertyName("knowledgeSourceIds")]
    public Guid[] KnowledgeSourceIds { get; set; } = [];

    [JsonPropertyName("manualKnowledgeSourceIds")]
    public Guid[] ManualKnowledgeSourceIds { get; set; } = [];

    [JsonPropertyName("sourceFingerprints")]
    public Dictionary<Guid, string> SourceFingerprints { get; set; } = new();

    [JsonPropertyName("itemFingerprints")]
    public Dictionary<Guid, string> ItemFingerprints { get; set; } = new();

    [JsonPropertyName("manualSourceRevisions")]
    public Dictionary<Guid, int> ManualSourceRevisions { get; set; } = new();

    [JsonPropertyName("semanticMappingFingerprint")]
    public string SemanticMappingFingerprint { get; set; } = string.Empty;

    [JsonPropertyName("contentTypeKey")]
    public Guid ContentTypeKey { get; set; }

    [JsonPropertyName("contextAssemblyPolicyVersion")]
    public string ContextAssemblyPolicyVersion { get; set; } = ContextIntelligenceConstants.AssemblyPolicyVersion;

    [JsonPropertyName("generationObjective")]
    public string GenerationObjective { get; set; } = GenerationObjectives.ImproveExisting;

    [JsonPropertyName("audienceHint")]
    public string? AudienceHint { get; set; }

    [JsonPropertyName("mappingRevision")]
    public int MappingRevision { get; set; }

    public static ContextIntelligenceJobContext FromManifest(ContextIntelligenceManifest manifest) =>
        new()
        {
            ProfileId = manifest.ProfileId,
            ProfileRevision = manifest.ProfileRevision,
            CultureOverrideId = manifest.CultureOverrideId,
            CultureOverrideRevision = manifest.CultureOverrideRevision,
            SiteRootKey = manifest.SiteRootKey,
            KnowledgeSourceIds = manifest.KnowledgeSourceIds.ToArray(),
            ManualKnowledgeSourceIds = manifest.ManualKnowledgeSourceIds.ToArray(),
            SourceFingerprints = manifest.SourceFingerprints.ToDictionary(kv => kv.Key, kv => kv.Value),
            ItemFingerprints = manifest.KnowledgeItemFingerprints.ToDictionary(kv => kv.Key, kv => kv.Value),
            ManualSourceRevisions = manifest.ManualSourceRevisions.ToDictionary(kv => kv.Key, kv => kv.Value),
            SemanticMappingFingerprint = manifest.SemanticMappingFingerprint,
            ContentTypeKey = manifest.ContentTypeKey,
            ContextAssemblyPolicyVersion = manifest.ContextAssemblyPolicyVersion,
            GenerationObjective = manifest.GenerationObjective,
            AudienceHint = manifest.AudienceHint,
        };
}

public static class ContextIntelligenceJobContextJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
    };

    public static string Serialize(ContextIntelligenceJobContext context) =>
        JsonSerializer.Serialize(context, Options);

    public static ContextIntelligenceJobContext? Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        try
        {
            return JsonSerializer.Deserialize<ContextIntelligenceJobContext>(json, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}