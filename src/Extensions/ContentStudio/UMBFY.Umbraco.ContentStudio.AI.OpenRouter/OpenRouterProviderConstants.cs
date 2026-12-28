using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.AI.OpenRouter;

/// <summary>Stable identity and settings of the OpenRouter provider.</summary>
public static class OpenRouterProviderConstants
{
    public const string ProviderId = "umbfy.contentstudio.ai.openrouter";

    public const string DisplayName = "OpenRouter";

    public const string Host = "openrouter.ai";

    public const string BaseUrl = "https://openrouter.ai/api/v1";

    public const string ApiKeyFieldId = "apiKey";

    /// <summary>Empty = this connection does not make pictures.</summary>
    public const string ImageModelFieldId = IAiImageGenerator.ImageModelSettingId;

    public const string PrivacyFieldId = "contentPrivacy";

    /// <summary>The default: only services that do not keep content or train on it.</summary>
    public const string PrivacyProtected = "protected";

    public const string PrivacyAny = "any";

    public const string ThinkingFieldId = "thinking";

    /// <summary>The default: thinking can take minutes on a free model, longer than a request may last.</summary>
    public const string ThinkingLeast = "least";

    public const string ThinkingNormal = "normal";
}
