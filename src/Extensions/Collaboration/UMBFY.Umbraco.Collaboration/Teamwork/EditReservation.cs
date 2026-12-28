namespace UMBFY.Umbraco.Collaboration.Teamwork;

public sealed record EditReservation(Guid ReservationId, Guid OwnerKey, string OwnerName, DateTime ExpiresUtc);

public sealed record EditReservationScope(DiscussionResource Resource, string? Culture)
{
    public string StorageKey => Resource.Kind + ":" + Resource.Key.ToString("D") + ":" + Culture?.ToLowerInvariant();
}

public enum EditReservationAction { Acquire, Renew, Release }

public interface IEditReservationStore
{
    EditReservation? Get(EditReservationScope scope);
    bool Change(EditReservationScope scope, DiscussionActor actor, EditReservationAction action, Guid? reservationId, int durationMinutes);
    int DeleteExpired(int take);
}
