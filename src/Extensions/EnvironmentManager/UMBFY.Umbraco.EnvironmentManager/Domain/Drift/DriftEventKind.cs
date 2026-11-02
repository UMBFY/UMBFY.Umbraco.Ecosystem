namespace UMBFY.Umbraco.EnvironmentManager.Domain.Drift;

public enum DriftEventKind
{
    BaselineEstablished = 0,
    BaselineChanged = 1,
    DriftDetected = 2,
    DriftAcknowledged = 3,
    DriftResolved = 4,
    DriftReopened = 5,
    DriftCheckFailed = 6,
    DriftCheckCompleted = 7,
}
