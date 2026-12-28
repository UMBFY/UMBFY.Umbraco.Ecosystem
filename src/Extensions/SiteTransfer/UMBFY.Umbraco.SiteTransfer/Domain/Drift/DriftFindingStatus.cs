namespace UMBFY.Umbraco.SiteTransfer.Domain.Drift;

/// <summary>Lifecycle status of a single drift finding.</summary>
public enum DriftFindingStatus
{
    Active = 0,
    Acknowledged = 1,
    Resolved = 2,
}
