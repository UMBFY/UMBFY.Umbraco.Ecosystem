namespace UMBFY.Umbraco.ContentStudio.Persistence;

public static class ContentStudioPersistenceConstants
{
    public const string SchemaVersion = "1";

    public const string MappingTableName = "umbfyContentStudioSemanticMapping";
    public const string GuidanceTableName = "umbfyContentStudioSemanticGuidance";
    public const string AuditTableName = "umbfyContentStudioSemanticAudit";

    /// <summary>Empty string sentinel for "all cultures" so unique indexes behave identically on SQL Server and SQLite.</summary>
    public const string AllCulturesSentinel = "";

    /// <summary>Guidance length cap (customer text that may later be sent to a provider).</summary>
    public const int MaxGuidanceLength = 4000;
}
