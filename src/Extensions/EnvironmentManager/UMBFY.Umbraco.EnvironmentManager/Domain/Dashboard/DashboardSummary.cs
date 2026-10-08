namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dashboard;

/// <summary>
/// Aggregated operator dashboard. Counts are derived only from registered stores — never fabricated.
/// </summary>
public sealed class DashboardSummary
{
    public DashboardSummary(
        DashboardEnvironmentSummary environments,
        DashboardDeploymentSummary deployments,
        DashboardApprovalSummary approvals,
        DashboardDriftSummary drift,
        IReadOnlyList<DashboardActivityItem> recentActivity,
        bool setupIncomplete)
    {
        Environments = environments;
        Deployments = deployments;
        Approvals = approvals;
        Drift = drift;
        RecentActivity = (recentActivity ?? Array.Empty<DashboardActivityItem>()).ToArray();
        SetupIncomplete = setupIncomplete;
    }

    public DashboardEnvironmentSummary Environments { get; }
    public DashboardDeploymentSummary Deployments { get; }
    public DashboardApprovalSummary Approvals { get; }
    public DashboardDriftSummary Drift { get; }
    public IReadOnlyList<DashboardActivityItem> RecentActivity { get; }
    public bool SetupIncomplete { get; }
}

public sealed class DashboardEnvironmentSummary
{
    public DashboardEnvironmentSummary(
        int total,
        int connected,
        int healthy,
        IReadOnlyList<DashboardEnvironmentItem> items)
    {
        Total = total;
        Connected = connected;
        Healthy = healthy;
        Items = (items ?? Array.Empty<DashboardEnvironmentItem>()).ToArray();
    }

    public int Total { get; }
    public int Connected { get; }
    public int Healthy { get; }
    public IReadOnlyList<DashboardEnvironmentItem> Items { get; }
}

public sealed class DashboardEnvironmentItem
{
    public DashboardEnvironmentItem(
        Guid id,
        string name,
        string environmentType,
        string connectionStatus,
        string? verifiedRemoteIdentity,
        DateTimeOffset? lastCheckedUtc,
        DateTimeOffset? lastSnapshotUtc)
    {
        Id = id;
        Name = name ?? string.Empty;
        EnvironmentType = environmentType ?? string.Empty;
        ConnectionStatus = connectionStatus ?? string.Empty;
        VerifiedRemoteIdentity = verifiedRemoteIdentity;
        LastCheckedUtc = lastCheckedUtc;
        LastSnapshotUtc = lastSnapshotUtc;
    }

    public Guid Id { get; }
    public string Name { get; }
    public string EnvironmentType { get; }
    public string ConnectionStatus { get; }
    public string? VerifiedRemoteIdentity { get; }
    public DateTimeOffset? LastCheckedUtc { get; }
    public DateTimeOffset? LastSnapshotUtc { get; }
}

public sealed class DashboardDeploymentSummary
{
    public DashboardDeploymentSummary(
        int active,
        int succeeded,
        int failed,
        int partiallyApplied,
        int recoveryRequired,
        int verificationMismatch,
        IReadOnlyList<DashboardDeploymentItem> recent)
    {
        Active = active;
        Succeeded = succeeded;
        Failed = failed;
        PartiallyApplied = partiallyApplied;
        RecoveryRequired = recoveryRequired;
        VerificationMismatch = verificationMismatch;
        Recent = (recent ?? Array.Empty<DashboardDeploymentItem>()).ToArray();
    }

    public int Active { get; }
    public int Succeeded { get; }
    public int Failed { get; }
    public int PartiallyApplied { get; }
    public int RecoveryRequired { get; }
    public int VerificationMismatch { get; }
    public IReadOnlyList<DashboardDeploymentItem> Recent { get; }
}

public sealed class DashboardDeploymentItem
{
    public DashboardDeploymentItem(
        Guid id,
        Guid planId,
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        string status,
        DateTimeOffset startedUtc,
        DateTimeOffset? completedUtc)
    {
        Id = id;
        PlanId = planId;
        SourceEnvironmentId = sourceEnvironmentId;
        TargetEnvironmentId = targetEnvironmentId;
        Status = status ?? string.Empty;
        StartedUtc = startedUtc;
        CompletedUtc = completedUtc;
    }

    public Guid Id { get; }
    public Guid PlanId { get; }
    public Guid SourceEnvironmentId { get; }
    public Guid TargetEnvironmentId { get; }
    public string Status { get; }
    public DateTimeOffset StartedUtc { get; }
    public DateTimeOffset? CompletedUtc { get; }
}

public sealed class DashboardApprovalSummary
{
    public DashboardApprovalSummary(int pending, int highRisk, int stale)
    {
        Pending = pending;
        HighRisk = highRisk;
        Stale = stale;
    }

    public int Pending { get; }
    public int HighRisk { get; }
    public int Stale { get; }
}

public sealed class DashboardDriftSummary
{
    public DashboardDriftSummary(int environmentsWithActiveFindings)
    {
        EnvironmentsWithActiveFindings = environmentsWithActiveFindings;
    }

    public int EnvironmentsWithActiveFindings { get; }
}

public sealed class DashboardActivityItem
{
    public DashboardActivityItem(
        string kind,
        string summary,
        DateTimeOffset occurredUtc,
        Guid? relatedId = null,
        Guid? environmentId = null)
    {
        Kind = kind ?? string.Empty;
        Summary = summary ?? string.Empty;
        OccurredUtc = occurredUtc;
        RelatedId = relatedId;
        EnvironmentId = environmentId;
    }

    public string Kind { get; }
    public string Summary { get; }
    public DateTimeOffset OccurredUtc { get; }
    public Guid? RelatedId { get; }
    public Guid? EnvironmentId { get; }
}
