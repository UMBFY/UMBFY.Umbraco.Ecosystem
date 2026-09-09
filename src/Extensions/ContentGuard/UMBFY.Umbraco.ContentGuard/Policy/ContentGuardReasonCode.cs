namespace UMBFY.Umbraco.ContentGuard.Policy;

public enum ContentGuardReasonCode
{
    None = 0,
    NoDependencies = 1,
    DependenciesFound = 2,
    IndexUnhealthy = 3,
    IndexLookupFailed = 4,
    FeatureDisabled = 5,
    ConfirmationRequired = 6,
    ConfirmationInvalidOrStale = 7,
}
