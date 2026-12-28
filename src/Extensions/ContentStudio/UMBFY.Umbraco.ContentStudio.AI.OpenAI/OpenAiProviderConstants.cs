using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.AI.OpenAI;

/// <summary>Stable OpenAI provider identity and official API surface used by this package.</summary>
public static class OpenAiProviderConstants
{
    public const string ProviderId = "umbfy.contentstudio.ai.openai";

    public const string DisplayName = "OpenAI";

    /// <summary>
    /// Official OpenAI API host only. Compatible-gateway hosts require a separate future provider package.
    /// </summary>
    public const string OfficialHost = "api.openai.com";

    public const string OfficialBaseUrl = "https://api.openai.com/";

    public const string ApiVersionPrefix = "v1";

    /// <summary>
    /// Must match Content Studio core <c>ContentStudioAiConstants.EgressHttpClientName</c>.
    /// Provider packages must obtain this named client via <c>IHttpClientFactory</c> and never build a private client.
    /// </summary>
    public const string EgressHttpClientName = "UMBFY.ContentStudio.AiEgress";

    public const string ApiKeyFieldId = "apiKey";

    public const string OrganizationFieldId = "organization";

    public const string ProjectFieldId = "project";

    /// <summary>Empty = this connection does not make pictures.</summary>
    public const string ImageModelFieldId = IAiImageGenerator.ImageModelSettingId;

    public const int MaxModelsReturned = 200;

    /// <summary>Hard ceiling when reading responses outside the AiEgress pipeline (unit tests / defence in depth).</summary>
    public const int MaxResponseBytes = 2_000_000;

    public const int MaxResponseCharsLogged = 0; // never log bodies
}
