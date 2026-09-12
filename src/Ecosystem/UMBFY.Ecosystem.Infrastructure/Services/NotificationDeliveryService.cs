using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class NotificationDeliveryService : INotificationDeliveryService
{
    private readonly EcosystemDbContext _db;
    private readonly IEmailSender _email;
    private readonly INotificationTemplateRenderer _renderer;
    private readonly EcosystemNotificationOptions _options;
    private readonly EcosystemPortalOptions _portal;
    private readonly ILogger<NotificationDeliveryService> _logger;

    public NotificationDeliveryService(
        EcosystemDbContext db,
        IEmailSender email,
        INotificationTemplateRenderer renderer,
        IOptions<EcosystemNotificationOptions> options,
        IOptions<EcosystemPortalOptions> portal,
        ILogger<NotificationDeliveryService> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _email = email ?? throw new ArgumentNullException(nameof(email));
        _renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _portal = portal?.Value ?? throw new ArgumentNullException(nameof(portal));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task ProcessOutboxPayloadAsync(string payloadJson, CancellationToken cancellationToken = default)
    {
        Guid eventId = Guid.Empty;
        if (!string.IsNullOrWhiteSpace(payloadJson))
        {
            using JsonDocument doc = JsonDocument.Parse(payloadJson);
            if (doc.RootElement.TryGetProperty("notificationEventId", out JsonElement idElement)
                && Guid.TryParse(idElement.GetString(), out Guid parsed))
            {
                eventId = parsed;
            }
        }

        if (eventId == Guid.Empty)
        {
            throw new InvalidOperationException("DeliverNotification payload missing notificationEventId.");
        }

        await DeliverEventAsync(eventId, cancellationToken).ConfigureAwait(false);
    }

    public async Task DeliverEventAsync(Guid notificationEventId, CancellationToken cancellationToken = default)
    {
        NotificationEvent? evt = await _db.NotificationEvents
            .FirstOrDefaultAsync(x => x.Id == notificationEventId, cancellationToken)
            .ConfigureAwait(false);
        if (evt is null)
        {
            throw new InvalidOperationException($"Notification event {notificationEventId:D} not found.");
        }

        if (evt.Status is NotificationLifecycleStatus.Delivered or NotificationLifecycleStatus.Suppressed)
        {
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        evt.Status = NotificationLifecycleStatus.Processing;
        evt.AttemptCount += 1;
        evt.LastAttemptUtc = now;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        NotificationCategory category = NotificationCatalog.CategoryFor(evt.EventType);
        string templateKey = NotificationCatalog.TemplateKeyFor(evt.EventType);

        if (!await IsEmailAllowedAsync(evt.UserId, category, cancellationToken).ConfigureAwait(false))
        {
            evt.Status = NotificationLifecycleStatus.Suppressed;
            evt.LastError = null;
            evt.LastErrorCategory = null;
            await EnsureDeliveryAsync(
                    evt,
                    templateKey,
                    recipient: "(suppressed)",
                    NotificationDeliveryStatus.Skipped,
                    now,
                    failureCategory: null,
                    failureDetail: "Preference suppressed",
                    cancellationToken)
                .ConfigureAwait(false);
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            _logger.LogInformation(
                "Notification suppressed NotificationId={NotificationId} TemplateKey={TemplateKey} Category={Category} Outcome=Suppressed CorrelationId={CorrelationId}",
                evt.Id,
                templateKey,
                category,
                evt.CorrelationId);
            return;
        }

        string? recipient = await ResolveRecipientAsync(evt, category, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(recipient))
        {
            await FailAsync(
                    evt,
                    templateKey,
                    recipient: "(none)",
                    NotificationFailureCategory.InvalidRecipient,
                    "No recipient resolved",
                    now,
                    cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        IReadOnlyDictionary<string, string?> model = BuildModel(evt);
        if (IsTruthy(model.GetValueOrDefault("SyncSent")))
        {
            await EnsureDeliveryAsync(
                    evt,
                    templateKey,
                    recipient,
                    NotificationDeliveryStatus.Delivered,
                    now,
                    failureCategory: null,
                    failureDetail: "SyncAlreadySent",
                    cancellationToken)
                .ConfigureAwait(false);
            evt.Status = NotificationLifecycleStatus.Delivered;
            evt.DeliveredUtc = now;
            evt.LastError = null;
            evt.LastErrorCategory = null;
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            _logger.LogInformation(
                "Notification recorded (sync-sent) NotificationId={NotificationId} TemplateKey={TemplateKey} Category={Category} Outcome=Delivered CorrelationId={CorrelationId}",
                evt.Id,
                templateKey,
                category,
                evt.CorrelationId);
            return;
        }

        NotificationDelivery delivery = await EnsureDeliveryAsync(
                evt,
                templateKey,
                recipient,
                NotificationDeliveryStatus.Sending,
                now,
                failureCategory: null,
                failureDetail: null,
                cancellationToken)
            .ConfigureAwait(false);
        delivery.AttemptCount += 1;
        delivery.UpdatedUtc = now;

        try
        {
            if (!_email.IsConfigured)
            {
                throw new InvalidOperationException("Email provider is not configured.");
            }

            NotificationRenderedTemplate rendered = _renderer.Render(templateKey, model);
            await _email.SendAsync(
                    new EmailMessage
                    {
                        To = recipient,
                        Subject = rendered.Subject,
                        PlainTextBody = rendered.PlainTextBody,
                        HtmlBody = rendered.HtmlBody,
                    },
                    cancellationToken)
                .ConfigureAwait(false);

            delivery.Status = NotificationDeliveryStatus.Delivered;
            delivery.SentUtc = now;
            delivery.FailureCategory = null;
            delivery.FailureDetail = null;
            delivery.UpdatedUtc = now;
            evt.Status = NotificationLifecycleStatus.Delivered;
            evt.DeliveredUtc = now;
            evt.LastError = null;
            evt.LastErrorCategory = null;
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            _logger.LogInformation(
                "Notification delivered NotificationId={NotificationId} TemplateKey={TemplateKey} Category={Category} Outcome=Delivered CorrelationId={CorrelationId}",
                evt.Id,
                templateKey,
                category,
                evt.CorrelationId);
        }
        catch (Exception ex)
        {
            NotificationFailureCategory failureCategory = Classify(ex);
            delivery.Status = NotificationDeliveryStatus.Failed;
            delivery.FailureCategory = failureCategory;
            delivery.FailureDetail = Truncate(ex.Message, 4000);
            delivery.UpdatedUtc = now;
            evt.LastErrorCategory = failureCategory;
            evt.LastError = Truncate(ex.Message, 4000);

            int maxAttempts = Math.Max(1, _options.MaxDeliveryAttempts);
            if (evt.AttemptCount >= maxAttempts)
            {
                evt.Status = NotificationLifecycleStatus.DeadLetter;
                await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                _logger.LogError(
                    ex,
                    "Notification dead-letter NotificationId={NotificationId} TemplateKey={TemplateKey} Category={Category} Outcome=DeadLetter CorrelationId={CorrelationId}",
                    evt.Id,
                    templateKey,
                    category,
                    evt.CorrelationId);
                return;
            }

            evt.Status = NotificationLifecycleStatus.Failed;
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            _logger.LogWarning(
                ex,
                "Notification failed NotificationId={NotificationId} TemplateKey={TemplateKey} Category={Category} Outcome=Failed Attempt={Attempt} CorrelationId={CorrelationId}",
                evt.Id,
                templateKey,
                category,
                evt.AttemptCount,
                evt.CorrelationId);
            throw;
        }
    }

    private async Task<bool> IsEmailAllowedAsync(
        Guid? userId,
        NotificationCategory category,
        CancellationToken cancellationToken)
    {
        if (NotificationCatalog.IsMandatory(category))
        {
            return true;
        }

        if (userId is null)
        {
            return NotificationCatalog.DefaultEmailEnabled(category);
        }

        NotificationPreference? pref = await _db.NotificationPreferences.AsNoTracking()
            .FirstOrDefaultAsync(x => x.UserId == userId.Value && x.Category == category, cancellationToken)
            .ConfigureAwait(false);
        if (pref is null)
        {
            return NotificationCatalog.DefaultEmailEnabled(category);
        }

        return pref.EmailEnabled;
    }

    private async Task<string?> ResolveRecipientAsync(
        NotificationEvent evt,
        NotificationCategory category,
        CancellationToken cancellationToken)
    {
        if (evt.UserId is Guid userId)
        {
            PortalUser? user = await _db.PortalUsers.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == userId, cancellationToken)
                .ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(user?.Email))
            {
                return user!.Email.Trim();
            }
        }

        if (category == NotificationCategory.Billing && evt.OrganizationId is Guid orgId)
        {
            BillingAccount? account = await _db.BillingAccounts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.OrganizationId == orgId, cancellationToken)
                .ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(account?.BillingEmail))
            {
                return account!.BillingEmail.Trim();
            }

            string? owner = (await (
                    from m in _db.OrganizationMemberships.AsNoTracking()
                    join u in _db.PortalUsers.AsNoTracking() on m.UserId equals u.Id
                    where m.OrganizationId == orgId && m.Role == OrganizationMembershipRole.Owner
                    select new { m.CreatedUtc, u.Email })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
                .OrderBy(x => x.CreatedUtc)
                .Select(x => x.Email)
                .FirstOrDefault();
            return string.IsNullOrWhiteSpace(owner) ? null : owner.Trim();
        }

        if (evt.OrganizationId is Guid organizationId)
        {
            string? ownerEmail = (await (
                    from m in _db.OrganizationMemberships.AsNoTracking()
                    join u in _db.PortalUsers.AsNoTracking() on m.UserId equals u.Id
                    where m.OrganizationId == organizationId && m.Role == OrganizationMembershipRole.Owner
                    select new { m.CreatedUtc, u.Email })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
                .OrderBy(x => x.CreatedUtc)
                .Select(x => x.Email)
                .FirstOrDefault();
            return string.IsNullOrWhiteSpace(ownerEmail) ? null : ownerEmail.Trim();
        }

        return null;
    }

    private Dictionary<string, string?> BuildModel(NotificationEvent evt)
    {
        string portalBase = string.IsNullOrWhiteSpace(_portal.PublicPortalBaseUrl)
            ? "https://portal.umbfy.com"
            : _portal.PublicPortalBaseUrl.TrimEnd('/');

        var model = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["EventType"] = evt.EventType,
            ["OrganizationId"] = evt.OrganizationId?.ToString("D"),
            ["PackageId"] = evt.PackageId,
            ["CtaUrl"] = portalBase,
            ["CtaLabel"] = "Open portal",
        };

        if (!string.IsNullOrWhiteSpace(evt.PayloadJson) && evt.PayloadJson != "{}")
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(evt.PayloadJson);
                foreach (JsonProperty prop in doc.RootElement.EnumerateObject())
                {
                    model[prop.Name] = prop.Value.ValueKind switch
                    {
                        JsonValueKind.String => prop.Value.GetString(),
                        JsonValueKind.Number => prop.Value.ToString(),
                        JsonValueKind.True => "true",
                        JsonValueKind.False => "false",
                        _ => prop.Value.ToString(),
                    };
                }
            }
            catch (JsonException)
            {
                // ignore malformed payload for rendering
            }
        }

        if (evt.EventType is NotificationEventTypes.EmailVerificationRequested
            && model.TryGetValue("VerificationUrl", out string? verifyUrl)
            && !string.IsNullOrWhiteSpace(verifyUrl))
        {
            model["CtaUrl"] = verifyUrl;
            model["CtaLabel"] = "Verify email";
        }

        return model;
    }

    private async Task<NotificationDelivery> EnsureDeliveryAsync(
        NotificationEvent evt,
        string templateKey,
        string recipient,
        NotificationDeliveryStatus status,
        DateTimeOffset now,
        NotificationFailureCategory? failureCategory,
        string? failureDetail,
        CancellationToken cancellationToken)
    {
        List<NotificationDelivery> existingRows = await _db.NotificationDeliveries
            .Where(x => x.NotificationEventId == evt.Id && x.Channel == NotificationChannel.Email)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        NotificationDelivery? existing = existingRows
            .OrderByDescending(x => x.CreatedUtc)
            .FirstOrDefault();
        if (existing is not null)
        {
            existing.Recipient = Truncate(recipient, 320);
            existing.TemplateKey = templateKey;
            existing.Status = status;
            existing.FailureCategory = failureCategory;
            existing.FailureDetail = TruncateNullable(failureDetail, 4000);
            existing.UpdatedUtc = now;
            existing.CorrelationId = evt.CorrelationId;
            return existing;
        }

        var delivery = new NotificationDelivery
        {
            Id = Guid.NewGuid(),
            NotificationEventId = evt.Id,
            Channel = NotificationChannel.Email,
            Recipient = Truncate(recipient, 320),
            TemplateKey = templateKey,
            Status = status,
            FailureCategory = failureCategory,
            FailureDetail = TruncateNullable(failureDetail, 4000),
            CorrelationId = evt.CorrelationId,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        _db.NotificationDeliveries.Add(delivery);
        return delivery;
    }

    private async Task FailAsync(
        NotificationEvent evt,
        string templateKey,
        string recipient,
        NotificationFailureCategory category,
        string detail,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await EnsureDeliveryAsync(evt, templateKey, recipient, NotificationDeliveryStatus.Failed, now, category, detail, cancellationToken)
            .ConfigureAwait(false);
        evt.LastErrorCategory = category;
        evt.LastError = Truncate(detail, 4000);
        int maxAttempts = Math.Max(1, _options.MaxDeliveryAttempts);
        evt.Status = evt.AttemptCount >= maxAttempts
            ? NotificationLifecycleStatus.DeadLetter
            : NotificationLifecycleStatus.Failed;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        if (evt.Status == NotificationLifecycleStatus.DeadLetter)
        {
            return;
        }

        throw new InvalidOperationException(detail);
    }

    private static NotificationFailureCategory Classify(Exception ex)
    {
        string message = ex.Message;
        if (message.Contains("not configured", StringComparison.OrdinalIgnoreCase)
            || message.Contains("Configuration", StringComparison.OrdinalIgnoreCase))
        {
            return NotificationFailureCategory.ConfigurationInvalid;
        }

        if (message.Contains("template", StringComparison.OrdinalIgnoreCase))
        {
            return NotificationFailureCategory.TemplateFailure;
        }

        if (message.Contains("recipient", StringComparison.OrdinalIgnoreCase)
            || message.Contains("address", StringComparison.OrdinalIgnoreCase))
        {
            return NotificationFailureCategory.InvalidRecipient;
        }

        if (message.Contains("auth", StringComparison.OrdinalIgnoreCase)
            || message.Contains("credential", StringComparison.OrdinalIgnoreCase))
        {
            return NotificationFailureCategory.AuthenticationFailed;
        }

        if (message.Contains("unavailable", StringComparison.OrdinalIgnoreCase)
            || message.Contains("timeout", StringComparison.OrdinalIgnoreCase)
            || message.Contains("connect", StringComparison.OrdinalIgnoreCase))
        {
            return NotificationFailureCategory.ProviderUnavailable;
        }

        if (message.Contains("reject", StringComparison.OrdinalIgnoreCase))
        {
            return NotificationFailureCategory.Rejected;
        }

        return NotificationFailureCategory.Unknown;
    }

    private static bool IsTruthy(string? value) =>
        string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, "1", StringComparison.OrdinalIgnoreCase);

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];

    private static string? TruncateNullable(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : Truncate(value, max);
}
