namespace UMBFY.Umbraco.SiteTransfer.Domain.Verification;

public enum StepVerificationStatus
{
    Matched = 0,
    Mismatch = 1,
    NotExecuted = 2,
    NotFound = 3,
    UnexpectedPresent = 4,
    Unverifiable = 5,
}
