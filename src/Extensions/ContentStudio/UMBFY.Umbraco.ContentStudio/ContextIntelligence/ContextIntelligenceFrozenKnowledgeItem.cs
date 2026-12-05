using System.Text.Json.Serialization;

namespace UMBFY.Umbraco.ContentStudio.ContextIntelligence;

/// <summary>Bounded knowledge item reference stored in job context (no extracted text).</summary>
public sealed class ContextIntelligenceFrozenKnowledgeItem
{
    [JsonPropertyName("sourceId")]
    public Guid SourceId { get; set; }

    [JsonPropertyName("itemId")]
    public Guid ItemId { get; set; }

    [JsonPropertyName("semanticRole")]
    public string SemanticRole { get; set; } = string.Empty;

    [JsonPropertyName("contentFingerprint")]
    public string ContentFingerprint { get; set; } = string.Empty;

    [JsonPropertyName("sourceRevision")]
    public string SourceRevision { get; set; } = string.Empty;
}