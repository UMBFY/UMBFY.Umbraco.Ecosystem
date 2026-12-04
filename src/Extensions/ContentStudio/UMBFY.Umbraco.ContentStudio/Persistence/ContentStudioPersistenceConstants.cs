namespace UMBFY.Umbraco.ContentStudio.Persistence;

public static class ContentStudioPersistenceConstants
{
    /// <summary>
    /// Package schema generation. <c>1</c> = semantic mapping tables (M3.1); <c>2</c> = AI connection, credential,
    /// consent, connection audit and key-ring canary tables (M3.2.2).
    /// </summary>
    public const string SchemaVersion = "2";

    public const string MappingTableName = "umbfyContentStudioSemanticMapping";
    public const string GuidanceTableName = "umbfyContentStudioSemanticGuidance";
    public const string AuditTableName = "umbfyContentStudioSemanticAudit";

    public const string AiConnectionTableName = "umbfyContentStudioAiConnection";
    public const string AiCredentialTableName = "umbfyContentStudioAiCredential";
    public const string AiConsentTableName = "umbfyContentStudioAiConsent";
    public const string AiConnectionAuditTableName = "umbfyContentStudioAiConnectionAudit";
    public const string AiKeyRingCanaryTableName = "umbfyContentStudioAiKeyRingCanary";

    /// <summary>Empty string sentinel for "all cultures" so unique indexes behave identically on SQL Server and SQLite.</summary>
    public const string AllCulturesSentinel = "";

    /// <summary>
    /// <see cref="Guid.Empty"/> sentinel for "installation-wide" (connection site scope / consent site root) so unique
    /// keys never contain <c>NULL</c>.
    /// </summary>
    public static readonly Guid InstallationWideSentinel = Guid.Empty;

    /// <summary>
    /// <see cref="Guid.Empty"/> in <c>activeSlot</c> marks the single active consent for a (connection, site) pair.
    /// Revoked or invalidated rows move their slot to their own id so history never collides with the unique key.
    /// </summary>
    public static readonly Guid ActiveConsentSlot = Guid.Empty;

    /// <summary>Guidance length cap (customer text that may later be sent to a provider).</summary>
    public const int MaxGuidanceLength = 4000;
}
