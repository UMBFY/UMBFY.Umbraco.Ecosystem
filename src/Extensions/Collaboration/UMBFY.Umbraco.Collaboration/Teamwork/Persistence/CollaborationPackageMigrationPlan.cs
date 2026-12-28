using Umbraco.Cms.Core.Packaging;
using Umbraco.Cms.Infrastructure.Migrations;

namespace UMBFY.Umbraco.Collaboration.Teamwork.Persistence;

public sealed class CollaborationPackageMigrationPlan : PackageMigrationPlan
{
    public CollaborationPackageMigrationPlan()
        : base(CollaborationConstants.PackageId, CollaborationConstants.PackageTitle, "Collaboration Teamwork")
    {
    }

    protected override void DefinePlan() =>
        From(string.Empty).To<CreateDiscussionTables>("collaboration-v2-discussions")
            .To<CreateDiscussionNotificationTable>("collaboration-v2-inbox")
            .To<AddPropertyDiscussionColumns>("collaboration-v2-property-discussions")
            .To<AddEditorialTaskColumns>("collaboration-v2-editorial-tasks")
            .To<AddResourceCultureColumn>("collaboration-v2-resource-culture")
            .To<AddBlockDiscussionColumns>("collaboration-v2-block-discussions")
            .To<CreateNotificationPreferencesTables>("collaboration-v2-notification-preferences")
            .To<CreateEditReservationTable>("collaboration-v2-edit-reservations")
            .To<CreateActivityHistoryTable>("collaboration-v2-activity-history");
}

public sealed class CreateDiscussionTables(IMigrationContext context) : AsyncMigrationBase(context)
{
    protected override Task MigrateAsync()
    {
        if (!TableExists(DiscussionTables.Threads))
            Create.Table<DiscussionThreadDto>().Do();

        if (!TableExists(DiscussionTables.Replies))
            Create.Table<DiscussionReplyDto>().Do();

        return Task.CompletedTask;
    }
}

public sealed class CreateDiscussionNotificationTable(IMigrationContext context) : AsyncMigrationBase(context)
{
    protected override Task MigrateAsync()
    {
        if (!TableExists(DiscussionTables.Notifications))
            Create.Table<DiscussionNotificationDto>().Do();

        return Task.CompletedTask;
    }
}

/// <summary>All new columns are nullable; pre-existing discussions remain resource-level.</summary>
public sealed class AddPropertyDiscussionColumns(IMigrationContext context) : AsyncMigrationBase(context)
{
    protected override Task MigrateAsync()
    {
        foreach (string column in new[] { "propertyKey", "propertyName", "propertyCulture", "requestType", "assigneeKey", "assigneeName", "requestState" })
        {
            if (!ColumnExists(DiscussionTables.Threads, column))
                AddColumn<DiscussionThreadDto>(DiscussionTables.Threads, column);
        }

        if (!ColumnExists(DiscussionTables.Replies, "activityType"))
            AddColumn<DiscussionReplyDto>(DiscussionTables.Replies, "activityType");

        return Task.CompletedTask;
    }
}


/// <summary>Existing assigned field requests automatically participate; no data rewrite.</summary>
public sealed class AddEditorialTaskColumns(IMigrationContext context) : AsyncMigrationBase(context)
{
    protected override Task MigrateAsync()
    {
        foreach (string column in new[] { "taskTitle", "taskPriority", "taskDueDate" })
            if (!ColumnExists(DiscussionTables.Threads, column))
                AddColumn<DiscussionThreadDto>(DiscussionTables.Threads, column);
        return Task.CompletedTask;
    }
}

/// <summary>Existing item-wide threads remain unchanged; only new variant records store a culture.</summary>
public sealed class AddResourceCultureColumn(IMigrationContext context) : AsyncMigrationBase(context)
{
    protected override Task MigrateAsync()
    {
        if (!ColumnExists(DiscussionTables.Threads, "resourceCulture"))
            AddColumn<DiscussionThreadDto>(DiscussionTables.Threads, "resourceCulture");
        return Task.CompletedTask;
    }
}


/// <summary>Optional saved block anchors; null preserves existing page and property discussions.</summary>
public sealed class AddBlockDiscussionColumns(IMigrationContext context) : AsyncMigrationBase(context)
{
    protected override Task MigrateAsync()
    {
        foreach (string column in new[] { "blockKey", "blockTypeKey", "blockName" })
            if (!ColumnExists(DiscussionTables.Threads, column))
                AddColumn<DiscussionThreadDto>(DiscussionTables.Threads, column);
        return Task.CompletedTask;
    }
}

public sealed class CreateNotificationPreferencesTables(IMigrationContext context) : AsyncMigrationBase(context)
{
    protected override Task MigrateAsync()
    {
        if (!TableExists(DiscussionTables.Preferences))
            Create.Table<DiscussionNotificationPreferencesDto>().Do();
        if (!TableExists(DiscussionTables.Receipts))
            Create.Table<DiscussionNotificationReceiptDto>().Do();
        if (!IndexExists("IX_umbfyCollaborationNotifications_expiry"))
        {
            Create.Index("IX_umbfyCollaborationNotifications_expiry")
                .OnTable(DiscussionTables.Notifications)
                .OnColumn("createdUtc").Ascending()
                .WithOptions().NonClustered()
                .Do();
        }
        return Task.CompletedTask;
    }
}

public sealed class CreateEditReservationTable(IMigrationContext context) : AsyncMigrationBase(context)
{
    protected override Task MigrateAsync()
    {
        if (!TableExists(EditReservationDto.Table))
            Create.Table<EditReservationDto>().Do();
        return Task.CompletedTask;
    }
}

public sealed class CreateActivityHistoryTable(IMigrationContext context) : AsyncMigrationBase(context)
{
    protected override Task MigrateAsync()
    {
        if (!TableExists(ActivityHistoryRow.Table))
            Create.Table<ActivityHistoryRow>().Do();
        return Task.CompletedTask;
    }
}
