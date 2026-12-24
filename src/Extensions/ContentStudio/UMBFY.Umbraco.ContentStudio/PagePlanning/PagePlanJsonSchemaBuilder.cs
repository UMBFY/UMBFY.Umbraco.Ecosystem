using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.ContentStudio.Generation;

namespace UMBFY.Umbraco.ContentStudio.PagePlanning;

/// <summary>
/// Strict structured-output JSON Schema for M4.2 page plans. Reuses
/// <see cref="StrictStructuredOutputSchema"/> from 0.3.27 (no union types; empty string / 0 for optionals).
/// </summary>
public static class PagePlanJsonSchemaBuilder
{
    public const string SchemaId = "umbfy.contentstudio.page-plan.v1";
    public const int MaxSections = 24;
    public const int MaxTextLength = 500;

    private static readonly JsonSerializerOptions Compact = new() { WriteIndented = false };

    public static string Build()
    {
        JsonObject section = new()
        {
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["required"] = new JsonArray(
                "clientTempId",
                "sortOrder",
                "purpose",
                "contentElementTypeKey",
                "targetPropertyTypeKey",
                "targetDataTypeKey",
                "placementKind",
                "areaKey",
                "parentClientTempId",
                "columnSpan",
                "rowSpan",
                "settingsElementTypeKey",
                "action",
                "selectionRationale",
                "requiredSettings",
                "requiredReferences",
                "unresolvedRequirements"),
            ["properties"] = new JsonObject
            {
                ["clientTempId"] = StringSchema(1, 64),
                ["sortOrder"] = new JsonObject { ["type"] = "integer", ["minimum"] = 0, ["maximum"] = MaxSections },
                ["purpose"] = StringSchema(1, MaxTextLength),
                ["contentElementTypeKey"] = StringSchema(1, 36),
                ["targetPropertyTypeKey"] = StringSchema(0, 36),
                ["targetDataTypeKey"] = StringSchema(0, 36),
                ["placementKind"] = EnumSchema("root", "area"),
                ["areaKey"] = StringSchema(0, 36),
                ["parentClientTempId"] = StringSchema(0, 64),
                ["columnSpan"] = new JsonObject { ["type"] = "integer", ["minimum"] = 0, ["maximum"] = 12 },
                ["rowSpan"] = new JsonObject { ["type"] = "integer", ["minimum"] = 0, ["maximum"] = 12 },
                ["settingsElementTypeKey"] = StringSchema(0, 36),
                ["action"] = EnumSchema(
                    PagePlanSectionActions.ProposeNew,
                    PagePlanSectionActions.Preserve,
                    PagePlanSectionActions.Improve,
                    PagePlanSectionActions.Reorder,
                    PagePlanSectionActions.RecommendRemoval),
                ["selectionRationale"] = StringSchema(0, MaxTextLength),
                ["requiredSettings"] = StringArraySchema(),
                ["requiredReferences"] = StringArraySchema(),
                ["unresolvedRequirements"] = StringArraySchema(),
            },
        };

        var schema = new JsonObject
        {
            ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
            ["$id"] = SchemaId,
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["required"] = new JsonArray(
                "pageObjective",
                "seoIntent",
                "sections",
                "unresolvedRequirements"),
            ["properties"] = new JsonObject
            {
                ["pageObjective"] = StringSchema(1, MaxTextLength),
                ["seoIntent"] = StringSchema(0, MaxTextLength),
                ["sections"] = new JsonObject
                {
                    ["type"] = "array",
                    ["minItems"] = 1,
                    ["maxItems"] = MaxSections,
                    ["items"] = section,
                },
                ["unresolvedRequirements"] = StringArraySchema(),
            },
        };

        string json = schema.ToJsonString(Compact);
        StrictStructuredOutputSchema.EnsureValidOrThrow(json);
        return json;
    }

    private static JsonObject StringSchema(int min, int max) =>
        new()
        {
            ["type"] = "string",
            ["minLength"] = min,
            ["maxLength"] = max,
        };

    private static JsonObject EnumSchema(params string[] values)
    {
        var arr = new JsonArray();
        foreach (string v in values)
            arr.Add(v);
        return new JsonObject
        {
            ["type"] = "string",
            ["enum"] = arr,
        };
    }

    private static JsonObject StringArraySchema() =>
        new()
        {
            ["type"] = "array",
            ["maxItems"] = 16,
            ["items"] = StringSchema(0, MaxTextLength),
        };
}
