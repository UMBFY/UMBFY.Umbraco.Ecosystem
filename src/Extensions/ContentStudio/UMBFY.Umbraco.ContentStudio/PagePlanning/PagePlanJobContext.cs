using System.Text.Json;
using System.Text.Json.Serialization;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;

namespace UMBFY.Umbraco.ContentStudio.PagePlanning;

/// <summary>
/// Durable page-plan job envelope. Keeps submit fields and an optional frozen business-context
/// manifest (fingerprints only). Never stores prompts or raw knowledge text.
/// </summary>
public sealed class PagePlanJobContext
{
    [JsonPropertyName("request")]
    public PagePlanSubmitRequest Request { get; set; } = new();

    [JsonPropertyName("business")]
    public ContextIntelligenceJobContext? Business { get; set; }

    [JsonPropertyName("planningCatalogueFingerprint")]
    public string PlanningCatalogueFingerprint { get; set; } = string.Empty;

    [JsonPropertyName("outboundConnectionFingerprint")]
    public string OutboundConnectionFingerprint { get; set; } = string.Empty;

    [JsonPropertyName("mappingRevision")]
    public int MappingRevision { get; set; }

    /// <summary>Section writing only: the approved plan, frozen when the job was requested.</summary>
    [JsonPropertyName("approvedPlan")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PagePlanDocument? ApprovedPlan { get; set; }

    [JsonPropertyName("planProposalId")]
    public Guid PlanProposalId { get; set; }

    /// <summary>Set when the job rewrites one section of a page that is already written.</summary>
    [JsonPropertyName("rewrite")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PageContentRewrite? Rewrite { get; set; }
}

public sealed record PageContentRewrite(Guid SourceProposalId, string SectionId, string Instruction);

public static class PagePlanJobContextJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = false,
        PropertyNameCaseInsensitive = true,
    };

    public static string Serialize(PagePlanJobContext context) =>
        JsonSerializer.Serialize(context, Options);

    public static PagePlanJobContext? Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            // Legacy jobs stored a bare PagePlanSubmitRequest.
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("request", out _))
                return JsonSerializer.Deserialize<PagePlanJobContext>(json, Options);

            PagePlanSubmitRequest? legacy = JsonSerializer.Deserialize<PagePlanSubmitRequest>(json, Options);
            if (legacy is null)
                return null;
            return new PagePlanJobContext { Request = legacy };
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
