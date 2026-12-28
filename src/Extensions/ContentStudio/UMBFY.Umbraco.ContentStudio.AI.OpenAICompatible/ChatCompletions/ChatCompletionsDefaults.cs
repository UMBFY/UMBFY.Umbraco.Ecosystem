namespace UMBFY.Umbraco.ContentStudio.AI.ChatCompletions;

/// <summary>Values that the shared Chat Completions code uses.</summary>
internal static class ChatCompletionsDefaults
{
    /// <summary>Must match Content Studio core <c>ContentStudioAiConstants.EgressHttpClientName</c>.</summary>
    public const string EgressHttpClientName = "UMBFY.ContentStudio.AiEgress";

    public const string KeyHeaderFieldId = "apiKeyHeader";

    public const string StructuredModeSchema = "json_schema";

    public const string StructuredModeObject = "json_object";

    public const string StructuredModePrompt = "prompt";

    public const int MaxModelsReturned = 1000;

    /// <summary>The model list of a large gateway is already 1 MB.</summary>
    public const int MaxResponseBytes = 4_000_000;
}
