using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface INotificationPublisher
{
    /// <summary>Persists a notification event and enqueues delivery when DedupeKey is new. Returns false on dedupe hit.</summary>
    Task<bool> PublishAsync(NotificationPublishRequest request, CancellationToken cancellationToken = default);
}

public interface INotificationDeliveryService
{
    Task ProcessOutboxPayloadAsync(string payloadJson, CancellationToken cancellationToken = default);

    Task DeliverEventAsync(Guid notificationEventId, CancellationToken cancellationToken = default);
}

public interface INotificationTemplateRenderer
{
    NotificationRenderedTemplate Render(string templateKey, IReadOnlyDictionary<string, string?> model);
}

public sealed class NotificationRenderedTemplate
{
    public required string Subject { get; init; }

    public required string PlainTextBody { get; init; }

    public string? HtmlBody { get; init; }
}

public interface IOnboardingStatusService
{
    Task<OnboardingStatusDto> GetAsync(Guid userId, Guid? organizationId, CancellationToken cancellationToken = default);
}

public interface INotificationPreferenceService
{
    Task<IReadOnlyList<NotificationPreferenceDto>> GetAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NotificationPreferenceDto>> UpdateAsync(
        Guid userId,
        IReadOnlyList<NotificationPreferenceUpdateRequest> updates,
        CancellationToken cancellationToken = default);
}

public interface IAdminNotificationQueryService
{
    Task<(IReadOnlyList<AdminNotificationListItemDto> Items, int Total)> ListAsync(
        string? status,
        string? eventType,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<NotificationEventDto?> GetAsync(Guid eventId, CancellationToken cancellationToken = default);

    Task<bool> RetryAsync(Guid eventId, Guid operatorId, string operatorEmail, CancellationToken cancellationToken = default);
}
