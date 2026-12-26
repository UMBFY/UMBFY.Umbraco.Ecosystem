using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.Collaboration.Teamwork.Persistence;

internal static class DiscussionTables
{
    public const string Threads = "umbfyCollaborationThreads";
    public const string Replies = "umbfyCollaborationComments";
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

    public DiscussionThread ToDomain() => new(ThreadKey, AuthorKey, AuthorName, Body, Resolved, Deleted, Version,
        DateTime.SpecifyKind(CreatedUtc, DateTimeKind.Utc), DateTime.SpecifyKind(UpdatedUtc, DateTimeKind.Utc));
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

    public DiscussionReply ToDomain() => new(ReplyKey, AuthorKey, AuthorName, Body, Deleted, Version,
        DateTime.SpecifyKind(CreatedUtc, DateTimeKind.Utc), DateTime.SpecifyKind(UpdatedUtc, DateTimeKind.Utc));
}
