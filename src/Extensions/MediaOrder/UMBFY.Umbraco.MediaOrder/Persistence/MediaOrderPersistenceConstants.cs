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

    public const string MetaSchemaVersion = "schemaVersion";
    public const string MetaLastIndexSuccessUtc = "lastIndexSuccessUtc";
    public const string MetaLastIndexError = "lastIndexError";
    public const string MetaIndexStatus = "indexStatus";
}
