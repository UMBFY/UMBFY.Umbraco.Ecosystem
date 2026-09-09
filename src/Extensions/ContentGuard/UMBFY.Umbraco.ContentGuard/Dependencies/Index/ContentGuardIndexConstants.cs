namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

public static class ContentGuardIndexConstants
{
    public const string SchemaVersion = "1";
    public const string DependencyTableName = "umbfyContentGuardDependency";
    public const string MetaTableName = "umbfyContentGuardIndexMeta";
    public const string MetaLastRebuildUtc = "LastRebuildCompletedUtc";
    public const string MetaLastSuccessUtc = "LastSuccessfulIndexUtc";
    public const string MetaSchemaVersion = "SchemaVersion";
    public const string MetaLastError = "LastError";
    public const string MetaRebuildInProgress = "RebuildInProgress";
    public const string MetaRebuildStartedUtc = "RebuildStartedUtc";
    public const string MetaRebuildProcessedSources = "RebuildProcessedSources";
    public const string MetaRebuildTotalSources = "RebuildTotalSources";
    public const string MetaRebuildLastProgressUtc = "RebuildLastProgressUtc";
    public const int DefaultRebuildBatchSize = 50;
    public const int EdgePageBatchSize = 500;
}
