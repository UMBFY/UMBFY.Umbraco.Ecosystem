using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace UMBFY.Ecosystem.Infrastructure.Operations;

public static class EcosystemMetrics
{
    public const string MeterName = "UMBFY.Ecosystem";

    private static readonly Meter Meter = new(MeterName, "1.0.0");

    public static readonly Counter<long> HttpRequests = Meter.CreateCounter<long>("umbfy_http_requests_total");
    public static readonly Counter<long> HttpErrors = Meter.CreateCounter<long>("umbfy_http_errors_total");
    public static readonly Histogram<double> HttpDurationMs = Meter.CreateHistogram<double>("umbfy_http_request_duration_ms");

    public static readonly Counter<long> WebhooksReceived = Meter.CreateCounter<long>("umbfy_webhooks_received_total");
    public static readonly Counter<long> WebhooksRejected = Meter.CreateCounter<long>("umbfy_webhooks_rejected_total");
    public static readonly Counter<long> WebhooksDuplicate = Meter.CreateCounter<long>("umbfy_webhooks_duplicate_total");
    public static readonly Counter<long> CheckoutFailures = Meter.CreateCounter<long>("umbfy_checkout_failures_total");
    public static readonly Counter<long> PaymentProviderFailures = Meter.CreateCounter<long>("umbfy_payment_provider_failures_total");
    public static readonly Counter<long> RefundFailures = Meter.CreateCounter<long>("umbfy_refund_failures_total");
    public static readonly Counter<long> LicenseIssuanceFailures = Meter.CreateCounter<long>("umbfy_license_issuance_failures_total");
    public static readonly Counter<long> ReconciliationFailures = Meter.CreateCounter<long>("umbfy_reconciliation_failures_total");

    public static readonly ObservableGauge<long> OutboxPending = Meter.CreateObservableGauge(
        "umbfy_outbox_pending",
        () => OutboxSnapshot.Pending);
    public static readonly ObservableGauge<long> OutboxFailed = Meter.CreateObservableGauge(
        "umbfy_outbox_failed",
        () => OutboxSnapshot.Failed);
    public static readonly ObservableGauge<long> OutboxDeadLetter = Meter.CreateObservableGauge(
        "umbfy_outbox_dead_letter",
        () => OutboxSnapshot.DeadLetter);
    public static readonly ObservableGauge<double> OutboxOldestPendingSeconds = Meter.CreateObservableGauge(
        "umbfy_outbox_oldest_pending_seconds",
        () => OutboxSnapshot.OldestPendingSeconds);

    public static readonly Counter<long> BackupSuccess = Meter.CreateCounter<long>("umbfy_backup_success_total");
    public static readonly Counter<long> BackupFailure = Meter.CreateCounter<long>("umbfy_backup_failure_total");

    public static class OutboxSnapshot
    {
        public static long Pending;
        public static long Failed;
        public static long DeadLetter;
        public static double OldestPendingSeconds;
    }

    public static ActivitySource ActivitySource { get; } = new("UMBFY.Ecosystem", "1.0.0");
}
