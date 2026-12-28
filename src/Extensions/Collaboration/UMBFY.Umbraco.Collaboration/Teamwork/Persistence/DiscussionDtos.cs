using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.Collaboration.Teamwork.Persistence;

internal static class DiscussionTables
{
    public const string Threads = "umbfyCollaborationThreads";
    public const string Replies = "umbfyCollaborationComments";
    public const string Notifications = "umbfyCollaborationNotifications";
    public const string Preferences = "umbfyCollaborationNotificationPreferences";
    public const string Receipts = "umbfyCollaborationNotificationReceipts";
}

[TableName(DiscussionTables.Threads)]
[PrimaryKey("threadKey", AutoIncrement = false)]
[ExplicitColumns]
public sealed class DiscussionThreadDto
{
    [Column("threadKey")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyCollaborationThreads")]
    public Guid ThreadKey { get; set; }

    [Column("resourceKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCollaborationThreads_resource", ForColumns = "resourceKey,resourceType")]
    public Guid ResourceKey { get; set; }

    [Column("resourceType"), Length(16)]
    public string ResourceType { get; set; } = string.Empty;

    [Column("authorKey")]
    public Guid AuthorKey { get; set; }

    [Column("authorName"), Length(CollaborationInputLimits.MaxDisplayNameLength)]
    public string AuthorName { get; set; } = string.Empty;

    [Column("body"), SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string Body { get; set; } = string.Empty;

    [Column("isResolved")]
    public bool Resolved { get; set; }

    [Column("isDeleted")]
    public bool Deleted { get; set; }

    [Column("version")]
    public int Version { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    [Column("resourceCulture"), Length(80), NullSetting(NullSetting = NullSettings.Null)]
    public string? ResourceCulture { get; set; }

    [Column("propertyKey"), NullSetting(NullSetting = NullSettings.Null)]
    public Guid? PropertyKey { get; set; }

    [Column("propertyName"), Length(256), NullSetting(NullSetting = NullSettings.Null)]
    public string? PropertyName { get; set; }

    [Column("propertyCulture"), Length(80), NullSetting(NullSetting = NullSettings.Null)]
    public string? PropertyCulture { get; set; }

    [Column("blockKey"), NullSetting(NullSetting = NullSettings.Null)]
    public Guid? BlockKey { get; set; }

    [Column("blockTypeKey"), NullSetting(NullSetting = NullSettings.Null)]
    public Guid? BlockTypeKey { get; set; }

    [Column("blockName"), Length(256), NullSetting(NullSetting = NullSettings.Null)]
    public string? BlockName { get; set; }

    [Column("requestType"), Length(24), NullSetting(NullSetting = NullSettings.Null)]
    public string? RequestType { get; set; }

    [Column("assigneeKey"), NullSetting(NullSetting = NullSettings.Null)]
    public Guid? AssigneeKey { get; set; }

    [Column("assigneeName"), Length(CollaborationInputLimits.MaxDisplayNameLength), NullSetting(NullSetting = NullSettings.Null)]
    public string? AssigneeName { get; set; }

    [Column("requestState"), Length(24), NullSetting(NullSetting = NullSettings.Null)]
    public string? RequestState { get; set; }

    [Column("taskTitle"), Length(160), NullSetting(NullSetting = NullSettings.Null)]
    public string? TaskTitle { get; set; }

    [Column("taskPriority"), Length(12), NullSetting(NullSetting = NullSettings.Null)]
    public string? TaskPriority { get; set; }

    [Column("taskDueDate"), Length(10), NullSetting(NullSetting = NullSettings.Null)]
    public string? TaskDueDate { get; set; }

    public DiscussionThread ToDomain() => new(ThreadKey, AuthorKey, AuthorName, Body, Resolved, Deleted, Version,
        DateTime.SpecifyKind(CreatedUtc, DateTimeKind.Utc), DateTime.SpecifyKind(UpdatedUtc, DateTimeKind.Utc),
        PropertyKey is Guid key ? new PropertyDiscussion(key, PropertyName ?? "Property", PropertyCulture,
            RequestType ?? "note", AssigneeKey, AssigneeName, RequestState, BlockKey, BlockTypeKey, BlockName) : null,
        RequestType == "change-request" && AssigneeKey is Guid assigned
            ? new EditorialTask(assigned, AssigneeName ?? "Editor", RequestState ?? "open", TaskTitle,
                TaskPriority ?? "normal", TaskDueDate) : null, ResourceCulture);
}

[TableName(DiscussionTables.Replies)]
[PrimaryKey("replyKey", AutoIncrement = false)]
[ExplicitColumns]
public sealed class DiscussionReplyDto
{
    [Column("replyKey")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyCollaborationComments")]
    public Guid ReplyKey { get; set; }

    [Column("threadKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCollaborationComments_thread", ForColumns = "threadKey")]
    public Guid ThreadKey { get; set; }

    [Column("authorKey")]
    public Guid AuthorKey { get; set; }

    [Column("authorName"), Length(CollaborationInputLimits.MaxDisplayNameLength)]
    public string AuthorName { get; set; } = string.Empty;

    [Column("body"), SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string Body { get; set; } = string.Empty;

    [Column("isDeleted")]
    public bool Deleted { get; set; }

    [Column("version")]
    public int Version { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    [Column("activityType"), Length(24), NullSetting(NullSetting = NullSettings.Null)]
    public string? ActivityType { get; set; }

    public DiscussionReply ToDomain() => new(ReplyKey, AuthorKey, AuthorName, Body, Deleted, Version,
        DateTime.SpecifyKind(CreatedUtc, DateTimeKind.Utc), DateTime.SpecifyKind(UpdatedUtc, DateTimeKind.Utc), ActivityType);
}

[TableName(DiscussionTables.Notifications)]
[PrimaryKey("id", AutoIncrement = true)]
[ExplicitColumns]
public sealed class DiscussionNotificationDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = true, Name = "PK_umbfyCollaborationNotifications")]
    public long Id { get; set; }

    [Column("notificationKey")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCollaborationNotifications_key")]
    public Guid NotificationKey { get; set; }

    [Column("recipientKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCollaborationNotifications_inbox", ForColumns = "recipientKey,isDismissed,id")]
    public Guid RecipientKey { get; set; }

    [Column("eventKey")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCollaborationNotifications_event", ForColumns = "recipientKey,eventKey")]
    public Guid EventKey { get; set; }

    [Column("threadKey")]
    public Guid ThreadKey { get; set; }

    [Column("resourceKey")]
    public Guid ResourceKey { get; set; }

    [Column("resourceType"), Length(16)]
    public string ResourceType { get; set; } = string.Empty;

    [Column("eventType"), Length(16)]
    public string EventType { get; set; } = string.Empty;

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("isRead")]
    public bool Read { get; set; }

    [Column("isDismissed")]
    public bool Dismissed { get; set; }

    public DiscussionInboxItem ToDomain() => new(Id, NotificationKey, new(ResourceType, ResourceKey),
        ThreadKey, EventType, DateTime.SpecifyKind(CreatedUtc, DateTimeKind.Utc), Read);
}

[TableName(DiscussionTables.Preferences)]
[PrimaryKey("recipientKey", AutoIncrement = false)]
[ExplicitColumns]
public sealed class DiscussionNotificationPreferencesDto
{
    [Column("recipientKey")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyCollaborationNotificationPreferences")]
    public Guid RecipientKey { get; set; }

    [Column("mentions")]
    public bool Mentions { get; set; }

    [Column("replies")]
    public bool Replies { get; set; }

    [Column("taskReminders")]
    public bool TaskReminders { get; set; }

    public DiscussionNotificationPreferences ToDomain() => new(Mentions, Replies, TaskReminders);
}

/// <summary>Minimal non-inbox state: expired or muted mentions still identify participants; reminder keys prevent re-emission.</summary>
[TableName(DiscussionTables.Receipts)]
[PrimaryKey("notificationKey", AutoIncrement = false)]
[ExplicitColumns]
public sealed class DiscussionNotificationReceiptDto
{
    [Column("notificationKey")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyCollaborationNotificationReceipts")]
    public Guid NotificationKey { get; set; }

    [Column("recipientKey")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCollaborationNotificationReceipts_event", ForColumns = "recipientKey,eventKey")]
    public Guid RecipientKey { get; set; }

    [Column("eventKey")]
    public Guid EventKey { get; set; }

    [Column("threadKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCollaborationNotificationReceipts_thread")]
    public Guid ThreadKey { get; set; }

    [Column("eventType"), Length(16)]
    public string EventType { get; set; } = string.Empty;
}
