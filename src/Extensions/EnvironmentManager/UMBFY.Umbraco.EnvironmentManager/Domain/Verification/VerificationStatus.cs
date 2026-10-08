namespace UMBFY.Umbraco.EnvironmentManager.Domain.Verification;

public enum VerificationStatus
{
    Pending = 0,
    Running = 1,
    Verified = 2,
    VerifiedWithWarnings = 3,
    Mismatch = 4,
    Incomplete = 5,
    Failed = 6,
}
