namespace UMBFY.Umbraco.ContentStudio.Ai;

public static class ContentStudioAiConstants
{
    /// <summary>Data Protection purpose for provider credentials; each credential adds its id as a sub-purpose.</summary>
    public const string CredentialProtectionPurpose = "UMBFY.Umbraco.ContentStudio.ProviderCredential.v1";

    public const string KeyRingCanaryPurpose = "UMBFY.Umbraco.ContentStudio.KeyRingCanary.v1";

    /// <summary>Data Protection purpose for OAuth PKCE code verifiers bound to a transaction id sub-purpose.</summary>
    public const string OAuthCodeVerifierPurpose = "UMBFY.Umbraco.ContentStudio.OAuthCodeVerifier.v1";

    public static readonly Guid KeyRingCanaryId = Guid.Parse("6f1d5c2e-3b8a-4e57-9a43-0c5d2b7e9f11");

    public const string ConsentPolicyVersion = "content-studio-transmission-consent-v3";

    /// <summary>
    /// The only outbound HTTP pipeline for AI providers. Provider packages obtain it with
    /// <c>IHttpClientFactory.CreateClient("UMBFY.ContentStudio.AiEgress")</c> and must never build their own client.
    /// </summary>
    public const string EgressHttpClientName = "UMBFY.ContentStudio.AiEgress";

    public const int MaxDisplayNameLength = 128;
    public const int MaxModelIdLength = 255;
    public const int MaxEndpointLength = 1024;
    public const int MaxSettingsCount = 32;
    public const int MaxSettingValueLength = 1024;
    public const int MaxSecretLength = 8192;
    public const int MaxSanitizedMessageLength = 300;
}
