namespace UMBFY.Umbraco.MediaOrder.Persistence;

public static class MediaOrderPersistenceConstants
{
    public const string SchemaVersion = "2";

    public const string MetadataTableName = "umbfyMediaOrderMetadata";
    public const string FavoriteTableName = "umbfyMediaOrderFavorite";
    public const string SavedSearchTableName = "umbfyMediaOrderSavedSearch";
    public const string FolderPreferenceTableName = "umbfyMediaOrderFolderPreference";
    public const string OperationTableName = "umbfyMediaOrderOperation";
    public const string OperationItemTableName = "umbfyMediaOrderOperationItem";
    public const string MetaTableName = "umbfyMediaOrderMeta";
    public const string ImportTableName = "umbfyMediaOrderImport";
    public const string ImportItemTableName = "umbfyMediaOrderImportItem";

    /// <summary>Same width as Umbraco's own <c>umbracoNode.path</c>.</summary>
    public const int PathLength = 150;

    /// <summary>Umbraco's media recycle bin node id; trashed media have paths starting <c>-1,-21,</c>.</summary>
    public const string RecycleBinPathPrefix = "-1,-21,";

    public const string MetaSchemaVersion = "schemaVersion";
    public const string MetaLastIndexSuccessUtc = "lastIndexSuccessUtc";
    public const string MetaLastIndexError = "lastIndexError";
    public const string MetaIndexStatus = "indexStatus";

    // Background index rebuild (backfill) state, written by MediaOrderIndexJob.
    public const string MetaRebuildState = "rebuild.state";
    public const string MetaRebuildGeneration = "rebuild.generation";
    public const string MetaRebuildPage = "rebuild.page";
    public const string MetaRebuildProcessed = "rebuild.processed";
    public const string MetaRebuildTotal = "rebuild.total";
    public const string MetaRebuildStartedUtc = "rebuild.startedUtc";
    public const string MetaRebuildCompletedUtc = "rebuild.completedUtc";
    public const string MetaRebuildRequestedBy = "rebuild.requestedBy";
}
