namespace UMBFY.Ecosystem.Domain.Enums;

public enum OperationalErrorCategory
{
    None = 0,
    DatabaseUnavailable = 1,
    PaymentProviderUnavailable = 2,
    WebhookRejected = 3,
    ReconciliationConflict = 4,
    LicenseSigningFailure = 5,
    EmailDeliveryFailure = 6,
    OutboxFailure = 7,
    ConfigurationInvalid = 8,
    AuthorizationDenied = 9,
    BackupFailure = 10,
    RestoreFailure = 11,
    Unexpected = 99,
}
