using System.Text.Json.Nodes;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Persistence;

namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public static class BusinessDiscoveryJsonSchemaBuilder
{
    /// <param name="fieldPaths">The fields that may be answered. The service can then not make up a field.</param>
    public static string Build(IReadOnlyCollection<string> fieldPaths)
    {
        ArgumentNullException.ThrowIfNull(fieldPaths);
        string json = new JsonObject
        {
            ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["required"] = new JsonArray("suggestions"),
            ["properties"] = new JsonObject
            {
                ["suggestions"] = new JsonObject
                {
                    ["type"] = "array",
                    ["maxItems"] = ContentStudioPersistenceConstants.MaxBusinessDiscoveryItems,
                    ["items"] = SuggestionSchema(fieldPaths),
                },
            },
        }.ToJsonString();

        StrictStructuredOutputSchema.EnsureValidOrThrow(json);
        return json;
    }

    private static JsonObject SuggestionSchema(IReadOnlyCollection<string> fieldPaths) =>
        new()
        {
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["required"] = new JsonArray(
                "fieldPath",
                "operationType",
                "proposedValue",
                "evidenceClass",
                "reason",
                "knowledgeSourceIds",
                "knowledgeItemIds"),
            ["properties"] = new JsonObject
            {
                ["fieldPath"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray(fieldPaths.Order(StringComparer.Ordinal).Select(path => (JsonNode)path).ToArray()),
                },
                ["operationType"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray("set", "append", "clear-missing"),
                },
                ["proposedValue"] = new JsonObject { ["type"] = "string" },
                ["evidenceClass"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray(
                        BusinessDiscoveryEvidenceClass.SourceSupported,
                        BusinessDiscoveryEvidenceClass.Inferred,
                        BusinessDiscoveryEvidenceClass.ConflictingEvidence,
                        BusinessDiscoveryEvidenceClass.MissingInformation,
                        BusinessDiscoveryEvidenceClass.UserSupplied),
                },
                ["reason"] = new JsonObject
                {
                    ["type"] = "string",
                    ["maxLength"] = ContentStudioPersistenceConstants.MaxDiscoveryReasonLength,
                },
                ["knowledgeSourceIds"] = new JsonObject
                {
                    ["type"] = "array",
                    ["maxItems"] = ContentStudioPersistenceConstants.MaxDiscoveryEvidenceIds,
                    ["items"] = new JsonObject { ["type"] = "string" },
                },
                ["knowledgeItemIds"] = new JsonObject
                {
                    ["type"] = "array",
                    ["maxItems"] = ContentStudioPersistenceConstants.MaxDiscoveryEvidenceIds,
                    ["items"] = new JsonObject { ["type"] = "string" },
                },
            },
        };
}