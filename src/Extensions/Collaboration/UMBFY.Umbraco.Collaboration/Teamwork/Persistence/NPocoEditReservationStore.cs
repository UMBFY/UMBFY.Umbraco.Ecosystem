using NPoco;
using Umbraco.Cms.Core;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Collaboration.Teamwork.Persistence;

[TableName(EditReservationDto.Table)]
[PrimaryKey("scopeKey", AutoIncrement = false)]
[ExplicitColumns]
public sealed class EditReservationDto
{
    public const string Table = "umbfyCollaborationEditReservations";

    [Column("scopeKey"), Length(128)]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyCollaborationEditReservations")]
    public string ScopeKey { get; set; } = string.Empty;

    [Column("reservationId")]
    public Guid ReservationId { get; set; }

    [Column("ownerKey")]
    public Guid OwnerKey { get; set; }

    [Column("ownerName"), Length(CollaborationInputLimits.MaxDisplayNameLength)]
    public string OwnerName { get; set; } = string.Empty;

    [Column("expiresUtc")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCollaborationEditReservations_expiry")]
    public DateTime ExpiresUtc { get; set; }

    public EditReservation ToDomain() => new(ReservationId, OwnerKey, OwnerName, DateTime.SpecifyKind(ExpiresUtc, DateTimeKind.Utc));
}

public sealed class NPocoEditReservationStore(IScopeProvider scopeProvider, TimeProvider clock) : IEditReservationStore
{
    private const string Table = EditReservationDto.Table;

    public EditReservation? Get(EditReservationScope key)
    {
        using IScope scope = scopeProvider.CreateScope();
        EditReservationDto? row = Find(scope, key);
        EditReservation? result = row is not null && row.ExpiresUtc > clock.GetUtcNow().UtcDateTime ? row.ToDomain() : null;
        scope.Complete();
        return result;
    }

    public bool Change(EditReservationScope key, DiscussionActor actor, EditReservationAction action, Guid? reservationId, int durationMinutes)
    {
        if (durationMinutes is < 1 or > 120 || actor.Key == Guid.Empty) return false;
        using IScope scope = scopeProvider.CreateScope();
        // Serialize first acquisition, replacement, renewal and release across nodes.
        // Take the same established database write lock before any read.
        scope.EagerWriteLock(Constants.Locks.KeyValues);
        DateTime now = clock.GetUtcNow().UtcDateTime;
        EditReservationDto? row = Find(scope, key);
        bool active = row is not null && row.ExpiresUtc > now;
        bool changed = false;

        if (action == EditReservationAction.Acquire && !active && reservationId is null)
        {
            if (row is not null) scope.Database.Execute($"DELETE FROM {Table} WHERE scopeKey = @0", key.StorageKey);
            scope.Database.Insert(new EditReservationDto
            {
                ScopeKey = key.StorageKey, ReservationId = Guid.NewGuid(),
                OwnerKey = actor.Key, OwnerName = actor.DisplayName, ExpiresUtc = now.AddMinutes(durationMinutes),
            });
            changed = true;
        }
        else if (active && row is not null && reservationId == row.ReservationId)
        {
            if (action == EditReservationAction.Renew && row.OwnerKey == actor.Key)
            {
                scope.Database.Execute($"UPDATE {Table} SET expiresUtc = @0 WHERE scopeKey = @1",
                    now.AddMinutes(durationMinutes), key.StorageKey);
                changed = true;
            }
            else if (action == EditReservationAction.Release && (row.OwnerKey == actor.Key || actor.ManagesTasks))
            {
                scope.Database.Execute($"DELETE FROM {Table} WHERE scopeKey = @0", key.StorageKey);
                changed = true;
            }
        }
        scope.Complete();
        return changed;
    }

    public int DeleteExpired(int take)
    {
        if (take <= 0) return 0;
        using IScope scope = scopeProvider.CreateScope();
        scope.EagerWriteLock(Constants.Locks.KeyValues);
        DateTime now = clock.GetUtcNow().UtcDateTime;
        var expired = scope.Database.SkipTake<EditReservationDto>(0, Math.Min(take, 100),
            new Sql($"SELECT * FROM {Table} WHERE expiresUtc <= @0 ORDER BY expiresUtc ASC, scopeKey ASC", now));
        int removed = 0;
        foreach (EditReservationDto row in expired)
            removed += scope.Database.Execute($"DELETE FROM {Table} WHERE scopeKey = @0 AND reservationId = @1 AND expiresUtc <= @2",
                row.ScopeKey, row.ReservationId, now);
        scope.Complete();
        return removed;
    }

    private static EditReservationDto? Find(IScope scope, EditReservationScope key) =>
        scope.Database.FirstOrDefault<EditReservationDto>($"SELECT * FROM {Table} WHERE scopeKey = @0", key.StorageKey);
}
