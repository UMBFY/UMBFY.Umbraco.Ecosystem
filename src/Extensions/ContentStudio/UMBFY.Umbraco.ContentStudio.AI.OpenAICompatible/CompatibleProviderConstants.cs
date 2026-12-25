using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.AI.ChatCompletions;

namespace UMBFY.Umbraco.ContentStudio.AI.OpenAICompatible;

/// <summary>Stable identity and settings for the Chat Completions compatible provider.</summary>
public static class CompatibleProviderConstants
{
    public const string ProviderId = "umbfy.contentstudio.ai.openai-compatible";

    public const string DisplayName = "Any compatible AI service";

    /// <summary>Must match Content Studio core <c>ContentStudioAiConstants.EgressHttpClientName</c>.</summary>
    public const string EgressHttpClientName = ChatCompletionsDefaults.EgressHttpClientName;

    public const string ApiKeyFieldId = "apiKey";

    public const string StructuredModeFieldId = "structuredOutput";

    public const string TokenParameterFieldId = "tokenParameter";

    public const string KeyHeaderFieldId = ChatCompletionsDefaults.KeyHeaderFieldId;

    /// <summary>Empty = this connection does not make pictures.</summary>
    public const string ImageModelFieldId = IAiImageGenerator.ImageModelSettingId;

    public const string ImageFormatFieldId = "imageFormat";

    public const string ImageFormatAsk = "b64_json";

    public const string ImageFormatDefault = "service-default";

    /// <summary>Server-enforced JSON schema. The most reliable mode when the service supports it.</summary>
    public const string StructuredModeSchema = ChatCompletionsDefaults.StructuredModeSchema;

    /// <summary>Server-enforced JSON syntax; the schema is described in the prompt.</summary>
    public const string StructuredModeObject = ChatCompletionsDefaults.StructuredModeObject;

    /// <summary>No server support needed; the schema is described in the prompt and core validates the answer.</summary>
    public const string StructuredModePrompt = ChatCompletionsDefaults.StructuredModePrompt;

    public const int MaxModelsReturned = ChatCompletionsDefaults.MaxModelsReturned;

    public const int MaxResponseBytes = ChatCompletionsDefaults.MaxResponseBytes;
}
