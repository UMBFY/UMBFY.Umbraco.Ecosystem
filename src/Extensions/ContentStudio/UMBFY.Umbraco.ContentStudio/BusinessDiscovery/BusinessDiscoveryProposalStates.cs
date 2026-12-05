namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public static class BusinessDiscoveryProposalStates
{
    public const string ReadyForReview = "ReadyForReview";
    public const string PartiallyAccepted = "PartiallyAccepted";
    public const string Rejected = "Rejected";
    public const string PartiallyApplied = "PartiallyApplied";
    public const string Applied = "Applied";
    public const string Applying = "Applying";
    public const string NeedsReconciliation = "NeedsReconciliation";
    public const string Stale = "Stale";
    public const string Failed = "Failed";

    public static bool IsReviewable(string? state) =>
        !string.Equals(state, Applying, StringComparison.Ordinal)
        && (string.Equals(state, ReadyForReview, StringComparison.Ordinal)
            || string.Equals(state, PartiallyAccepted, StringComparison.Ordinal)
            || string.Equals(state, PartiallyApplied, StringComparison.Ordinal));

    public static bool CanBeginApply(string? state) =>
        string.Equals(state, ReadyForReview, StringComparison.Ordinal)
        || string.Equals(state, PartiallyAccepted, StringComparison.Ordinal)
        || string.Equals(state, PartiallyApplied, StringComparison.Ordinal);

    public static bool CanCompleteApplyBookkeeping(string? state) =>
        string.Equals(state, Applying, StringComparison.Ordinal)
        || string.Equals(state, NeedsReconciliation, StringComparison.Ordinal)
        || string.Equals(state, PartiallyApplied, StringComparison.Ordinal)
        || string.Equals(state, PartiallyAccepted, StringComparison.Ordinal);
}