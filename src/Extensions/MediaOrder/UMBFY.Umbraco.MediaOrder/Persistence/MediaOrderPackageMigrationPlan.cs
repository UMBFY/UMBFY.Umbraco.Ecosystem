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
            .To<CreateMediaOrderV2Tables>("media-order-v2-tables");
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
