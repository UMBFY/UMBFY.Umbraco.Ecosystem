namespace UMBFY.Ecosystem.Ui;

/// <summary>
/// Maps the status words used across the platform (subscriptions, licences, invoices, installations, support,
/// outbox, audit) to a badge tone, so the same status looks the same in the Portal and the Admin.
/// </summary>
public static class UiStatus
{
    public const string Ok = "ok";
    public const string Info = "info";
    public const string Warn = "warn";
    public const string Danger = "danger";
    public const string Neutral = "neutral";

    public static string Tone(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return Neutral;
        }

        string key = status.Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .ToLowerInvariant();

        return key switch
        {
            "active" or "healthy" or "resolved" or "published" or "submitted" or "succeeded" or "success"
                or "paid" or "licensed" or "verified" or "completed" or "complete" or "connected" or "enabled"
                or "stable" or "current" or "ok" or "done" or "approved" or "configured" or "live" or "sent"
                or "delivered" or "processed" or "issued" or "pass" or "passed" or "synced" => Ok,

            "trial" or "trialing" or "open" or "inprogress" or "triaged" or "received" or "info" or "preview"
                or "beta" or "rc" or "scheduled" or "owner" or "new" or "planned" or "low" => Info,

            "pending" or "needsattention" or "inreview" or "expiringsoon" or "expiring" or "grace" or "pastdue"
                or "stale" or "denied" or "degraded" or "warning" or "unverified" or "processing" or "retrying"
                or "partiallyrefunded" or "incomplete" or "notconfigured" or "missing" or "dunning" or "notactivated"
                or "unknownversion" or "updateavailable" or "breaking" or "medium" => Warn,

            "expired" or "suspended" or "invalid" or "revoked" or "disabled" or "critical" or "error" or "failed"
                or "failure" or "rejected" or "offline" or "unhealthy" or "uncollectible" or "deadletter"
                or "deadlettered" or "blocked" or "unpaid" or "unreachable" or "securityupdate" or "fail"
                or "high" => Danger,

            // Ended rather than wrong: a refund or a cancellation is a completed outcome, not a fault.
            // "Canceled" is the spelling the enums use; both are accepted so a display string from
            // elsewhere does not fall through to the default.
            "refunded" or "canceled" or "cancelled" or "closed" or "retired" or "draft"
                or "notrequired" or "archived" => Neutral,

            _ => Neutral,
        };
    }
}
