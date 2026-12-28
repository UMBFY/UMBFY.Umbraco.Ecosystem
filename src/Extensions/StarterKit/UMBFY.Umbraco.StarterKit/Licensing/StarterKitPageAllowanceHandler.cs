using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.StarterKit.Licensing;

/// <summary>
/// The <see cref="StarterKitAllowanceKeys.Pages"/> limit: a new Page or Article (created or copied) needs a unit from
/// the plan. Only asked when the plan limits pages, so other plans add nothing to a save. Pages that Create a website,
/// Clone and the Component Showcase add are not counted again (<see cref="IStarterKitAllowances.SuppressPages"/>).
/// Deleting a page does not give its unit back: the limit is a lifetime total.
/// </summary>
public sealed class StarterKitPageAllowanceHandler :
    INotificationHandler<ContentSavingNotification>,
    INotificationHandler<ContentSavedNotification>,
    INotificationHandler<ContentCopyingNotification>,
    INotificationHandler<ContentCopiedNotification>
{
    internal const string Category = "UMBFY plan";
    private const string StateKey = "UMBFY.StarterKit.PageAllowance";

    private readonly IStarterKitAllowances _allowances;

    public StarterKitPageAllowanceHandler(IStarterKitAllowances allowances) => _allowances = allowances;

    public void Handle(ContentSavingNotification notification) =>
        Reserve(notification.State, notification.CancelOperation, notification.SavedEntities.Where(c => !c.HasIdentity));

    public void Handle(ContentSavedNotification notification) => Confirm(notification);

    public void Handle(ContentCopyingNotification notification) =>
        Reserve(notification.State, notification.CancelOperation, [notification.Copy]);

    public void Handle(ContentCopiedNotification notification) => Confirm(notification);

    internal static bool IsPage(IContent content) =>
        content.ContentType.Alias is SiteBuilderAliases.PageDocumentType or SiteBuilderAliases.ArticleDocumentType;

    private void Reserve(IDictionary<string, object?> state, Action<EventMessage> cancel, IEnumerable<IContent> candidates)
    {
        if (_allowances.PagesSuppressed || _allowances.Limit(StarterKitAllowanceKeys.Pages) is null)
        {
            return;
        }

        string[] pages = candidates.Where(IsPage).Select(c => c.Key.ToString("D")).ToArray();
        if (pages.Length == 0)
        {
            return;
        }

        // Saving notifications are synchronous; the portal is only asked on a plan that limits pages.
        StarterKitAllowanceReservation reservation = Task.Run(() => _allowances.ReserveAsync(StarterKitAllowanceKeys.Pages, pages, CancellationToken.None))
            .GetAwaiter()
            .GetResult();
        if (!reservation.Allowed)
        {
            cancel(new EventMessage(Category, reservation.Error ?? "Your plan does not allow more pages.", EventMessageType.Error));
            return;
        }

        state[StateKey] = reservation;
    }

    private void Confirm(StatefulNotification notification)
    {
        if (notification.State.TryGetValue(StateKey, out object? value) && value is StarterKitAllowanceReservation { Key: not null } reservation)
        {
            // Off the request: a confirmation the portal misses is given back after 7 days, never charged twice.
            _ = Task.Run(() => _allowances.CompleteAsync(reservation, succeeded: true, CancellationToken.None));
        }
    }
}
