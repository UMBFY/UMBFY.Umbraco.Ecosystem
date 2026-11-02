using Microsoft.Extensions.Logging;

namespace UMBFY.Umbraco.EnvironmentManager.Observability;

/// <summary>Structured operational log helpers — never log secrets.</summary>
public static class EnvironmentManagerTelemetry
{
    public static void LogCoordination(
        ILogger logger,
        string eventName,
        string? environmentIdentity,
        Guid? deploymentId,
        string? planFingerprint,
        Guid? executionId,
        string? stepId,
        string? coordinatorIdentity,
        string? nodeIdentity,
        long? fencingToken,
        long? durationMs,
        string? outcome)
    {
        logger.LogInformation(
            "UMBFY.EM {Event} env={EnvironmentIdentity} deployment={DeploymentId} planFp={PlanFingerprint} execution={ExecutionId} step={StepId} coordinator={Coordinator} node={Node} fence={Fence} durationMs={DurationMs} outcome={Outcome}",
            eventName,
            environmentIdentity,
            deploymentId,
            RedactFingerprint(planFingerprint),
            executionId,
            stepId,
            coordinatorIdentity,
            nodeIdentity,
            fencingToken,
            durationMs,
            outcome);
    }

    private static string? RedactFingerprint(string? fingerprint)
    {
        if (string.IsNullOrWhiteSpace(fingerprint))
        {
            return fingerprint;
        }

        // Fingerprints are not secrets but keep log volume bounded.
        return fingerprint.Length <= 16 ? fingerprint : fingerprint[..16] + "…";
    }
}
