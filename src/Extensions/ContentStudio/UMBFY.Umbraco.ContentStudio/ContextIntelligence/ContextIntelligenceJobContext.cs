using System.Text.Json;
using System.Text.Json.Serialization;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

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

    /// <summary>Explicit generation culture frozen at assemble/submit time.</summary>
    [JsonPropertyName("culture")]
    public string Culture { get; set; } = string.Empty;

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

    /// <summary>Live Umbraco content version ids captured at freeze for content-backed sources.</summary>
    [JsonPropertyName("contentVersionIds")]
    public Dictionary<Guid, string> ContentVersionIds { get; set; } = new();

    [JsonPropertyName("schemaFingerprint")]
    public string SchemaFingerprint { get; set; } = string.Empty;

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

    [JsonPropertyName("includeBusinessContext")]
    public bool IncludeBusinessContext { get; set; }

    [JsonPropertyName("promptTemplateVersion")]
    public string PromptTemplateVersion { get; set; } = GenerationPromptTemplates.BusinessAwareVersion;

    [JsonPropertyName("excludedKnowledgeSourceIds")]
    public Guid[] ExcludedKnowledgeSourceIds { get; set; } = [];

    [JsonPropertyName("authorizedKnowledgeSourceIds")]
    public Guid[] AuthorizedKnowledgeSourceIds { get; set; } = [];

    [JsonPropertyName("selectedKnowledgeItems")]
    public ContextIntelligenceFrozenKnowledgeItem[] SelectedKnowledgeItems { get; set; } = [];

    [JsonPropertyName("transmittedKnowledgeItems")]
    public ContextIntelligenceFrozenKnowledgeItem[] TransmittedKnowledgeItems { get; set; } = [];

    [JsonPropertyName("transmittedManualSourceIds")]
    public Guid[] TransmittedManualSourceIds { get; set; } = [];

    [JsonPropertyName("budgetExcludedKnowledgeItemIds")]
    public Guid[] BudgetExcludedKnowledgeItemIds { get; set; } = [];

    [JsonPropertyName("approvedFactsTransmitted")]
    public bool ApprovedFactsTransmitted { get; set; }

    [JsonPropertyName("businessProfileTransmitted")]
    public bool BusinessProfileTransmitted { get; set; }

    [JsonPropertyName("brandGuidelinesTransmitted")]
    public bool BrandGuidelinesTransmitted { get; set; }

    [JsonPropertyName("audienceHintTransmitted")]
    public bool AudienceHintTransmitted { get; set; }

    public static ContextIntelligenceJobContext FromBundle(
        ContextIntelligenceBundle bundle,
        int mappingRevision,
        IReadOnlyList<Guid>? excludedKnowledgeSourceIds) =>
        FromManifest(bundle.Manifest, bundle.Selection, mappingRevision, excludedKnowledgeSourceIds);

    public static ContextIntelligenceJobContext FromManifest(
        ContextIntelligenceManifest manifest,
        ContextIntelligenceSelection selection,
        int mappingRevision,
        IReadOnlyList<Guid>? excludedKnowledgeSourceIds) =>
        new()
        {
            ProfileId = manifest.ProfileId,
            ProfileRevision = manifest.ProfileRevision,
            CultureOverrideId = manifest.CultureOverrideId,
            CultureOverrideRevision = manifest.CultureOverrideRevision,
            SiteRootKey = manifest.SiteRootKey,
            Culture = manifest.Culture ?? string.Empty,
            KnowledgeSourceIds = manifest.KnowledgeSourceIds.ToArray(),
            ManualKnowledgeSourceIds = manifest.ManualKnowledgeSourceIds.ToArray(),
            SourceFingerprints = manifest.SourceFingerprints.ToDictionary(kv => kv.Key, kv => kv.Value),
            ItemFingerprints = manifest.KnowledgeItemFingerprints.ToDictionary(kv => kv.Key, kv => kv.Value),
            ManualSourceRevisions = manifest.ManualSourceRevisions.ToDictionary(kv => kv.Key, kv => kv.Value),
            ContentVersionIds = manifest.ContentVersionIds.ToDictionary(kv => kv.Key, kv => kv.Value),
            SchemaFingerprint = manifest.SchemaFingerprint,
            SemanticMappingFingerprint = manifest.SemanticMappingFingerprint,
            ContentTypeKey = manifest.ContentTypeKey,
            ContextAssemblyPolicyVersion = manifest.ContextAssemblyPolicyVersion,
            GenerationObjective = manifest.GenerationObjective,
            AudienceHint = manifest.AudienceHint,
            MappingRevision = mappingRevision,
            IncludeBusinessContext = true,
            PromptTemplateVersion = GenerationPromptTemplates.BusinessAwareVersion,
            ExcludedKnowledgeSourceIds = (excludedKnowledgeSourceIds ?? []).Where(id => id != Guid.Empty).Distinct().ToArray(),
            AuthorizedKnowledgeSourceIds = manifest.KnowledgeSourceIds.Concat(manifest.ManualKnowledgeSourceIds).Distinct().ToArray(),
            SelectedKnowledgeItems = FreezeItems(selection.SelectedKnowledge),
            TransmittedKnowledgeItems = FreezeItems(selection.TransmittedKnowledge),
            TransmittedManualSourceIds = selection.TransmittedManualSourceIds.ToArray(),
            BudgetExcludedKnowledgeItemIds = selection.BudgetExcludedItemIds.ToArray(),
            ApprovedFactsTransmitted = selection.ApprovedFactsTransmitted,
            BusinessProfileTransmitted = selection.BusinessProfileTransmitted,
            BrandGuidelinesTransmitted = selection.BrandGuidelinesTransmitted,
            AudienceHintTransmitted = selection.AudienceHintTransmitted,
        };

    private static ContextIntelligenceFrozenKnowledgeItem[] FreezeItems(
        IReadOnlyList<ContextIntelligenceSelectedKnowledge> items) =>
        items.Select(i => new ContextIntelligenceFrozenKnowledgeItem
        {
            SourceId = i.SourceId,
            ItemId = i.ItemId,
            SemanticRole = i.SemanticRole,
            ContentFingerprint = i.ContentFingerprint,
            SourceRevision = i.SourceRevision,
        }).ToArray();

    public static bool JobExpectsBusinessContext(GenerationJobDto job) =>
        string.Equals(job.PromptTemplateVersion, GenerationPromptTemplates.BusinessAwareVersion, StringComparison.Ordinal)
        || (ContextIntelligenceJobContextJson.Deserialize(job.JobContextJson)?.IncludeBusinessContext ?? false);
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