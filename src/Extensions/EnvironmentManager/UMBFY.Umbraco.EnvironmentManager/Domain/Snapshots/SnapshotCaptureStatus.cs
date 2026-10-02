namespace UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

/// <summary>Lifecycle state of a snapshot capture.</summary>
public enum SnapshotCaptureStatus
{
    Pending = 0,
    Collecting = 1,
    Completed = 2,
    Failed = 3,
    Cancelled = 4,
}
