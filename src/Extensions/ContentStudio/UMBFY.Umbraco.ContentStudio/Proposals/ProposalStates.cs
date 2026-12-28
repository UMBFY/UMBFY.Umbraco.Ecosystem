namespace UMBFY.Umbraco.ContentStudio.Proposals;

/// <summary>Proposal state machine (M3-JOBS-PROPOSALS §3). M3.4 creates ReadyForReview only.</summary>
public static class ProposalStates
{
    public const string Draft = "Draft";
    public const string ReadyForReview = "ReadyForReview";
    public const string PartiallyAccepted = "PartiallyAccepted";
    public const string Rejected = "Rejected";
    public const string Applied = "Applied";
    public const string Stale = "Stale";

    public static bool IsReviewable(string state) =>
        state is ReadyForReview or PartiallyAccepted;

    public static bool IsTerminal(string state) =>
        state is Rejected or Applied or Stale;
}

/// <summary>Per-item decision/lifecycle states.</summary>
public static class ProposalItemStates
{
    public const string Pending = "Pending";
    public const string Accepted = "Accepted";
    public const string Rejected = "Rejected";
    public const string Unsupported = "Unsupported";
    public const string Applied = "Applied";
    public const string Reverted = "Reverted";
    public const string RevertConflict = "RevertConflict";

    public static bool IsDecidable(string itemState) =>
        itemState is Pending or Accepted or Rejected;
}

/// <summary>Append-only audit action names for proposal review (stored on the job audit table).</summary>
public static class ProposalAuditActions
{
    public const string ItemAccepted = "proposal.item-accepted";
    public const string ItemRejected = "proposal.item-rejected";
    public const string ItemCleared = "proposal.item-cleared";
    public const string AcceptAll = "proposal.accept-all";
    public const string RejectAll = "proposal.reject-all";
    public const string MarkedStale = "proposal.marked-stale";
    public const string Applied = "proposal.applied";
    public const string Reverted = "proposal.reverted";
    public const string ApplyBookkeepingIncomplete = "proposal.apply-bookkeeping-incomplete";
    public const string ApplyBookkeepingReconciled = "proposal.apply-bookkeeping-reconciled";
    public const string RetentionPurged = "proposal.apply-values-purged";
}
