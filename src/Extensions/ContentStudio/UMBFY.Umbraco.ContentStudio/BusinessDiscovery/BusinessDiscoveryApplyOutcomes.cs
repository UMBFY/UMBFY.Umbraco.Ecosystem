namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public static class BusinessDiscoveryApplyStates
{
    public const string Pending = "Pending";
    public const string InProgress = "InProgress";
    public const string Succeeded = "Succeeded";
    public const string PartiallySucceeded = "PartiallySucceeded";
    public const string NeedsReconciliation = "NeedsReconciliation";
    public const string Failed = "Failed";
}

public static class BusinessDiscoveryApplyDocumentOutcomes
{
    public const string NotAttempted = "NotAttempted";
    public const string Succeeded = "Succeeded";
    public const string Failed = "Failed";
    public const string Skipped = "Skipped";
}

public static class BusinessDiscoveryApplyItemOutcomes
{
    public const string Pending = "Pending";
    public const string Staged = "Staged";
    public const string Applied = "Applied";
    public const string Conflict = "Conflict";
    public const string Failed = "Failed";
    public const string Skipped = "Skipped";
}