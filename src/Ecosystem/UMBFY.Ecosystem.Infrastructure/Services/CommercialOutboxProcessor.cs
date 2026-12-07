using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Operations;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class CommercialOutboxProcessor : ICommercialOutboxProcessor
{
    private readonly EcosystemDbContext _db;
    private readonly ILicenseIssuanceService _licenseIssuance;
    private readonly IEntitlementAutoAssignmentService _autoAssignment;
    private readonly IPlanBundleExpansionService _bundles;
    private readonly INotificationDeliveryService _notificationDelivery;
    private readonly EcosystemHostingOptions _hosting;
    private readonly IOperationalAlertSink _alerts;
    private readonly ILogger<CommercialOutboxProcessor> _logger;

    public CommercialOutboxProcessor(
        EcosystemDbContext db,
        ILicenseIssuanceService licenseIssuance,
        IEntitlementAutoAssignmentService autoAssignment,
        IPlanBundleExpansionService bundles,
        INotificationDeliveryService notificationDelivery,
        IOptions<EcosystemHostingOptions> hosting,
        IOperationalAlertSink alerts,
        ILogger<CommercialOutboxProcessor> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _licenseIssuance = licenseIssuance ?? throw new ArgumentNullException(nameof(licenseIssuance));
        _autoAssignment = autoAssignment ?? throw new ArgumentNullException(nameof(autoAssignment));
        _bundles = bundles ?? throw new ArgumentNullException(nameof(bundles));
        _notificationDelivery = notificationDelivery ?? throw new ArgumentNullException(nameof(notificationDelivery));
        _hosting = hosting?.Value ?? throw new ArgumentNullException(nameof(hosting));
        _alerts = alerts ?? throw new ArgumentNullException(nameof(alerts));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task ProcessPendingAsync(CancellationToken cancellationToken = default)
    {
        await RefreshMetricsAndDetectStuckAsync(cancellationToken).ConfigureAwait(false);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        List<Guid> candidateIds;

        if (_db.Database.IsSqlServer())
        {
            // SQL Server translates DateTimeOffset comparisons server-side.
            candidateIds = await _db.CommercialOutboxMessages
                .AsNoTracking()
                .Where(x => x.Status == CommercialOutboxStatus.Pending && x.AvailableUtc <= now)
                .OrderBy(x => x.CreatedUtc)
                .Take(20)
                .Select(x => x.Id)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            // SQLite: DateTimeOffset comparisons are not reliably translated — filter in memory.
            candidateIds = (await _db.CommercialOutboxMessages
                    .AsNoTracking()
                    .Where(x => x.Status == CommercialOutboxStatus.Pending)
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false))
                .Where(x => x.AvailableUtc <= now)
                .OrderBy(x => x.CreatedUtc)
                .Select(x => x.Id)
                .Take(20)
                .ToList();
        }

        foreach (Guid id in candidateIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            int claimed = await _db.CommercialOutboxMessages
                .Where(x => x.Id == id && x.Status == CommercialOutboxStatus.Pending)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(x => x.Status, CommercialOutboxStatus.Processing)
                        .SetProperty(x => x.Attempts, x => x.Attempts + 1)
                        .SetProperty(x => x.LastAttemptUtc, now),
                    cancellationToken)
                .ConfigureAwait(false);

            if (claimed == 0)
            {
                continue;
            }

            CommercialOutboxMessage? message = await _db.CommercialOutboxMessages
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
                .ConfigureAwait(false);
            if (message is null)
            {
                continue;
            }

            using var activity = EcosystemMetrics.ActivitySource.StartActivity("outbox.process");
            activity?.SetTag("umbfy.outbox.type", message.Type);
            activity?.SetTag("umbfy.correlation_id", message.CorrelationId);

            try
            {
                switch (message.Type)
                {
                    case CommercialOutboxTypes.EntitlementActivated:
                        await ProcessEntitlementActivatedAsync(message, cancellationToken).ConfigureAwait(false);
                        break;
                    case CommercialOutboxTypes.AssignmentCreated:
                        await ProcessAssignmentCreatedAsync(message, cancellationToken).ConfigureAwait(false);
                        break;
                    case CommercialOutboxTypes.DeliverNotification:
                        await _notificationDelivery
                            .ProcessOutboxPayloadAsync(message.PayloadJson, cancellationToken)
                            .ConfigureAwait(false);
                        break;
                    default:
                        throw new InvalidOperationException("Unknown outbox type.");
                }

                message.Status = CommercialOutboxStatus.Completed;
                message.ProcessedUtc = DateTimeOffset.UtcNow;
                message.LastError = null;
                message.ErrorCategory = OperationalErrorCategory.None;
                activity?.SetStatus(System.Diagnostics.ActivityStatusCode.Ok);
            }
            catch (Exception ex)
            {
                OperationalErrorCategory category = Classify(ex);
                message.ErrorCategory = category;
                message.LastError = Truncate(ex.Message);
                message.LastAttemptUtc = DateTimeOffset.UtcNow;

                int maxAttempts = Math.Max(1, _hosting.OutboxMaxAttempts);
                if (message.Attempts >= maxAttempts || IsPermanent(category))
                {
                    message.Status = CommercialOutboxStatus.DeadLetter;
                    await _alerts.RaiseAsync(
                        new OperationalAlert
                        {
                            DedupeKey = "outbox-dead-letter",
                            Title = "Outbox message dead-lettered",
                            Detail = $"Type={message.Type}; attempts={message.Attempts}; category={category}",
                            Severity = OperationalAlertSeverity.High,
                            Category = OperationalErrorCategory.OutboxFailure,
                            CorrelationId = message.CorrelationId,
                        },
                        cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    message.Status = CommercialOutboxStatus.Pending;
                    message.AvailableUtc = DateTimeOffset.UtcNow.AddMinutes(Math.Min(message.Attempts * 2, 30));
                }

                activity?.SetStatus(System.Diagnostics.ActivityStatusCode.Error, category.ToString());
                _logger.LogWarning(
                    ex,
                    "Outbox processing failed. Category={ErrorCategory} Attempts={Attempts} Outcome={Outcome}",
                    category,
                    message.Attempts,
                    message.Status);
            }

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        await RefreshMetricsAndDetectStuckAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task RefreshMetricsAndDetectStuckAsync(CancellationToken cancellationToken)
    {
        List<CommercialOutboxMessage> snapshot = await _db.CommercialOutboxMessages
            .AsNoTracking()
            .Where(x => x.Status != CommercialOutboxStatus.Completed)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        long pending = snapshot.Count(x => x.Status == CommercialOutboxStatus.Pending);
        long failed = snapshot.Count(x => x.Status == CommercialOutboxStatus.Failed);
        long dead = snapshot.Count(x => x.Status == CommercialOutboxStatus.DeadLetter);
        DateTimeOffset? oldestPending = snapshot
            .Where(x => x.Status == CommercialOutboxStatus.Pending)
            .Select(x => (DateTimeOffset?)x.CreatedUtc)
            .DefaultIfEmpty()
            .Min();

        EcosystemMetrics.OutboxSnapshot.Pending = pending;
        EcosystemMetrics.OutboxSnapshot.Failed = failed;
        EcosystemMetrics.OutboxSnapshot.DeadLetter = dead;
        EcosystemMetrics.OutboxSnapshot.OldestPendingSeconds = oldestPending is null
            ? 0
            : Math.Max(0, (now - oldestPending.Value).TotalSeconds);

        int stuckMinutes = Math.Max(1, _hosting.OutboxStuckMinutes);
        bool stuck = (oldestPending is not null && now - oldestPending.Value > TimeSpan.FromMinutes(stuckMinutes))
            || snapshot.Any(x =>
                x.Status == CommercialOutboxStatus.Processing
                && x.LastAttemptUtc is not null
                && now - x.LastAttemptUtc.Value > TimeSpan.FromMinutes(stuckMinutes));

        if (stuck)
        {
            await _alerts.RaiseAsync(
                new OperationalAlert
                {
                    DedupeKey = "outbox-stuck",
                    Title = "Outbox work stuck",
                    Detail = $"pending={pending}; deadLetter={dead}; oldestSeconds={EcosystemMetrics.OutboxSnapshot.OldestPendingSeconds:0}",
                    Severity = OperationalAlertSeverity.High,
                    Category = OperationalErrorCategory.OutboxFailure,
                },
                cancellationToken).ConfigureAwait(false);
        }
        else if (pending == 0 && dead == 0)
        {
            await _alerts.ResolveAsync("outbox-stuck", cancellationToken).ConfigureAwait(false);
        }

        DateTimeOffset leaseCutoff = now.AddMinutes(-stuckMinutes);
        List<CommercialOutboxMessage> processing = await _db.CommercialOutboxMessages
            .Where(x => x.Status == CommercialOutboxStatus.Processing)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        bool recoveredLease = false;
        foreach (CommercialOutboxMessage abandoned in processing.Where(x =>
                     x.LastAttemptUtc is not null && x.LastAttemptUtc < leaseCutoff))
        {
            abandoned.Status = CommercialOutboxStatus.Pending;
            abandoned.AvailableUtc = now;
            abandoned.LastError = "Recovered after abandoned processing lease.";
            recoveredLease = true;
        }

        if (recoveredLease)
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task ProcessEntitlementActivatedAsync(
        CommercialOutboxMessage message,
        CancellationToken cancellationToken)
    {
        Guid entitlementId = message.AggregateId;

        // A bundle hands over the plans it includes. Each part raises its own activation, so it
        // reaches the customer's sites by the same path as anything bought on its own.
        await _bundles.ExpandAsync(entitlementId, cancellationToken).ConfigureAwait(false);

        // Capacity on its own licenses nothing. Where the organization's sites fit inside what this
        // entitlement covers, claim them here rather than leaving a paid-for plan unused because
        // nobody knew a second step existed. Doing it on the outbox covers every path that creates
        // an entitlement -- checkout, trial, webhook, operator grant, reconciliation -- in one place,
        // off the request, and with the retries this processor already provides.
        await _autoAssignment.AutoAssignAsync(entitlementId, cancellationToken).ConfigureAwait(false);

        List<EntitlementAssignment> assignments = await _db.EntitlementAssignments
            .Where(x => x.EntitlementId == entitlementId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (EntitlementAssignment assignment in assignments)
        {
            await _licenseIssuance.EnsureLicenseForAssignmentAsync(assignment.Id, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private async Task ProcessAssignmentCreatedAsync(
        CommercialOutboxMessage message,
        CancellationToken cancellationToken)
    {
        Guid assignmentId = message.AggregateId;
        if (assignmentId == Guid.Empty)
        {
            using JsonDocument doc = JsonDocument.Parse(message.PayloadJson);
            if (doc.RootElement.TryGetProperty("entitlementAssignmentId", out JsonElement idElement)
                && Guid.TryParse(idElement.GetString(), out Guid parsed))
            {
                assignmentId = parsed;
            }
        }

        if (assignmentId != Guid.Empty)
        {
            await _licenseIssuance.EnsureLicenseForAssignmentAsync(assignmentId, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private static OperationalErrorCategory Classify(Exception ex) =>
        ex switch
        {
            OperationCanceledException => OperationalErrorCategory.Unexpected,
            InvalidOperationException when ex.Message.Contains("license", StringComparison.OrdinalIgnoreCase)
                => OperationalErrorCategory.LicenseSigningFailure,
            DbUpdateException => OperationalErrorCategory.DatabaseUnavailable,
            _ => OperationalErrorCategory.OutboxFailure,
        };

    private static bool IsPermanent(OperationalErrorCategory category) =>
        category is OperationalErrorCategory.ConfigurationInvalid
            or OperationalErrorCategory.AuthorizationDenied;

    private static string Truncate(string message) =>
        message.Length <= 500 ? message : message[..500];
}
