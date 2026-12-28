using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.ContentStudio.Persistence;

namespace UMBFY.Umbraco.ContentStudio.Generation;

public static class GenerationJsonSchemaBuilder
{
    private static readonly JsonSerializerOptions Compact = new() { WriteIndented = false };

    /// <summary>
    /// Derives a strict JSON Schema for structured generation: one string property per plan item (keyed by role),
    /// optional <c>evidenceItemIds</c> when business-aware, <c>additionalProperties: false</c>, and length bounds
    /// from the plan. Every property is listed in <c>required</c> (OpenAI strict structured output).
    /// </summary>
    public static string Build(GenerationPlan plan, bool businessAware = false)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.Items.Count == 0)
            throw new InvalidOperationException("Cannot derive a JSON schema from an empty generation plan.");

        var properties = new JsonObject();
        var required = new JsonArray();
        foreach (GenerationPlanItem item in plan.Items)
        {
            int max = Math.Clamp(item.MaxChars ?? 2000, 1, ContentStudioPersistenceConstants.MaxProposedValueLength);
            properties[item.Role] = new JsonObject
            {
                ["type"] = "string",
                ["minLength"] = item.Mandatory ? 1 : 0,
                ["maxLength"] = max,
            };
            required.Add(item.Role);
        }

        if (businessAware)
        {
            properties["evidenceItemIds"] = new JsonObject
            {
                ["type"] = "array",
                ["items"] = new JsonObject { ["type"] = "string", ["format"] = "uuid" },
                ["maxItems"] = StrictStructuredOutputSchema.MaxEvidenceItemIds,
            };
            // OpenAI strict mode requires every properties key to appear in required.
            required.Add("evidenceItemIds");
        }

        var schema = new JsonObject
        {
            ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["required"] = required,
            ["properties"] = properties,
        };

        string json = schema.ToJsonString(Compact);
        StrictStructuredOutputSchema.EnsureValidOrThrow(json);
        return json;
    }
}
