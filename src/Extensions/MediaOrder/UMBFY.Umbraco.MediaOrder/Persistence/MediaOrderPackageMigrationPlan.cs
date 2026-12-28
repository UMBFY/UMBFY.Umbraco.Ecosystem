using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using Umbraco.Cms.Core.Packaging;
using Umbraco.Cms.Infrastructure.Migrations;

namespace UMBFY.Umbraco.MediaOrder.Persistence;

public sealed class MediaOrderPackageMigrationPlan : PackageMigrationPlan
{
    public MediaOrderPackageMigrationPlan()
        : base(MediaOrderConstants.PackageId, MediaOrderConstants.PackageTitle, "Media Order Persistence")
    {
    }

    protected override void DefinePlan()
    {
        From(string.Empty)
            .To<CreateMediaOrderV2Tables>("media-order-v2-tables")
            .To<AddMediaOrderPathScopeAndImport>("media-order-v2-path-scope-import");
    }
}

public sealed class CreateMediaOrderV2Tables : AsyncMigrationBase
{
    public CreateMediaOrderV2Tables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(MediaOrderPersistenceConstants.MetadataTableName))
            Create.Table<MediaMetadataIndexDto>().Do();

        if (!TableExists(MediaOrderPersistenceConstants.FavoriteTableName))
            Create.Table<MediaFavoriteDto>().Do();

        if (!TableExists(MediaOrderPersistenceConstants.SavedSearchTableName))
            Create.Table<MediaSavedSearchDto>().Do();

        if (!TableExists(MediaOrderPersistenceConstants.FolderPreferenceTableName))
            Create.Table<MediaFolderPreferenceDto>().Do();

        if (!TableExists(MediaOrderPersistenceConstants.OperationTableName))
            Create.Table<MediaOperationDto>().Do();

        if (!TableExists(MediaOrderPersistenceConstants.OperationItemTableName))
            Create.Table<MediaOperationItemDto>().Do();

        if (!TableExists(MediaOrderPersistenceConstants.MetaTableName))
            Create.Table<MediaOrderMetaDto>().Do();

        return Task.CompletedTask;
    }
}

/// <summary>
/// 2.0.0 finalization: path / folder / import columns on the metadata index (start-node scoping, descendants,
/// recycle bin) and the Smart Folder Import tables. Additive and idempotent: sites that ran a 2.0.0 preview keep their
/// rows; the background rebuild fills <c>path</c> and <c>isFolder</c> for them.
/// </summary>
public sealed class AddMediaOrderPathScopeAndImport : AsyncMigrationBase
{
    public AddMediaOrderPathScopeAndImport(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        string table = MediaOrderPersistenceConstants.MetadataTableName;
        if (TableExists(table))
        {
            foreach (string column in new[] { "path", "isFolder", "importOperationKey" })
            {
                if (!ColumnExists(table, column))
                    AddColumn<MediaMetadataIndexDto>(table, column);
            }

            if (!IndexExists("IX_umbfyMediaOrderMetadata_path"))
            {
                Create.Index("IX_umbfyMediaOrderMetadata_path")
                    .OnTable(table)
                    .OnColumn("path").Ascending()
                    .WithOptions().NonClustered()
                    .Do();
            }
        }
        else
        {
            Create.Table<MediaMetadataIndexDto>().Do();
        }

        if (!TableExists(MediaOrderPersistenceConstants.ImportTableName))
            Create.Table<MediaImportDto>().Do();

        if (!TableExists(MediaOrderPersistenceConstants.ImportItemTableName))
            Create.Table<MediaImportItemDto>().Do();

        return Task.CompletedTask;
    }
}
