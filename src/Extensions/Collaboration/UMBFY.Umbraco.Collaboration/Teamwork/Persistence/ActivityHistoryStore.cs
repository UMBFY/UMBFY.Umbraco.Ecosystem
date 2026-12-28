using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Collaboration.Teamwork.Persistence;

[TableName(ActivityHistoryRow.Table)]
[PrimaryKey("id", AutoIncrement = true)]
[ExplicitColumns]
public sealed class ActivityHistoryRow
{
    public const string Table = "umbfyCollaborationActivity";
    [Column("id"), PrimaryKeyColumn(AutoIncrement = true, Name = "PK_umbfyCollaborationActivity")]
    public long Id { get; set; }
    [Column("resourceKey")]
    public Guid ResourceKey { get; set; }
    [Column("resourceType"), Length(16)]
    public string ResourceType { get; set; } = string.Empty;
    [Column("culture"), Length(80), NullSetting(NullSetting = NullSettings.Null)]
    public string? Culture { get; set; }
    [Column("threadKey"), NullSetting(NullSetting = NullSettings.Null)]
    public Guid? ThreadKey { get; set; }
    [Column("actorKey")]
    public Guid ActorKey { get; set; }
    [Column("eventType"), Length(32)]
    public string EventType { get; set; } = string.Empty;
    [Column("createdUtc"), Index(IndexTypes.NonClustered, Name = "IX_umbfyCollaborationActivity_created")]
    public DateTime CreatedUtc { get; set; }
}

public sealed class ActivityHistoryStore(IScopeProvider scopes)
{
    public void Append(ActivityHistoryRow row)
    {
        using IScope scope = scopes.CreateScope();
        scope.Database.Insert(row);
        scope.Complete();
    }

    public IReadOnlyList<ActivityHistoryRow> List(long before, DateTime cutoff, DateTime? until,
        string? kind, string? eventType, Guid? actor)
    {
        using IScope scope = scopes.CreateScope();
        Sql sql = new($"SELECT * FROM {ActivityHistoryRow.Table} WHERE id < @0 AND createdUtc >= @1", before, cutoff);
        if (until is not null) sql.Append("AND createdUtc < @0", until.Value);
        if (kind is not null) sql.Append("AND resourceType = @0", kind);
        if (eventType is not null) sql.Append("AND eventType = @0", eventType);
        if (actor is not null) sql.Append("AND actorKey = @0", actor.Value);
        sql.Append("ORDER BY id DESC");
        List<ActivityHistoryRow> rows = scope.Database.SkipTake<ActivityHistoryRow>(0, 100, sql);
        scope.Complete();
        return rows;
    }

    public void DeleteExpired(DateTime cutoff)
    {
        using IScope scope = scopes.CreateScope();
        List<ActivityHistoryRow> rows = scope.Database.SkipTake<ActivityHistoryRow>(0, 100,
            new Sql($"SELECT * FROM {ActivityHistoryRow.Table} WHERE createdUtc < @0 ORDER BY createdUtc, id", cutoff));
        foreach (ActivityHistoryRow row in rows)
            scope.Database.Execute($"DELETE FROM {ActivityHistoryRow.Table} WHERE id = @0 AND createdUtc < @1", row.Id, cutoff);
        scope.Complete();
    }
}
