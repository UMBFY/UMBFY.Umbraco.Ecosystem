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
}
