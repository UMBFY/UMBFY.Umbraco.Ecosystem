namespace UMBFY.Ecosystem.Domain.Enums;

public enum InvoiceStatus
{
    Draft = 0,
    Open = 1,
    Paid = 2,
    PastDue = 3,
    Void = 4,
    Uncollectible = 5,
    Refunded = 6,
    PartiallyRefunded = 7,
}

public enum PaymentRecordStatus
{
    Pending = 0,
    Succeeded = 1,
    Failed = 2,
    Canceled = 3,
}

public enum RefundStatus
{
    Pending = 0,
    Succeeded = 1,
    Failed = 2,
    Canceled = 3,
}

public enum CreditNoteStatus
{
    Issued = 0,
    Voided = 1,
}

public enum DunningCaseStatus
{
    Open = 0,
    Retrying = 1,
    Grace = 2,
    Recovered = 3,
    Exhausted = 4,
    Closed = 5,
}

public enum TaxIdVerificationStatus
{
    Unverified = 0,
    Pending = 1,
    Verified = 2,
    Failed = 3,
}

public enum BillingNotificationKind
{
    PaymentFailed = 0,
    GraceStarted = 1,
    GraceEndingSoon = 2,
    PaymentRecovered = 3,
    EntitlementSuspendedForNonPayment = 4,
}
