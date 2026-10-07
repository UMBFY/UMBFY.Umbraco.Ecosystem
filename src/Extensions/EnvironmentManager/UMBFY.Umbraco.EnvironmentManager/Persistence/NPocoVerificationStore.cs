using System.Text.Json;
using System.Text.Json.Serialization;
using NPoco;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Domain.Verification;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

public sealed class NPocoVerificationStore : IVerificationStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly IScopeProvider _scopeProvider;

    public NPocoVerificationStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = Ensure.NotNull(scopeProvider, nameof(scopeProvider));
    }

    public Task<DeploymentVerification> SaveAsync(DeploymentVerification verification, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(verification, nameof(verification));

        using IScope scope = _scopeProvider.CreateScope();
        VerificationDto? existing = scope.Database.SingleOrDefault<VerificationDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.VerificationsTableName} WHERE id = @0",
            verification.Id);
        VerificationDto dto = ToDto(verification);
        if (existing is null)
        {
            scope.Database.Insert(dto);
        }
        else
        {
            // Immutable: do not overwrite completed historical records.
            if (existing.CompletedUtc is not null)
            {
                throw new InvalidOperationException($"Verification '{verification.Id:D}' is immutable.");
            }

            scope.Database.Update(dto);
        }

        scope.Complete();
        return Task.FromResult(verification);
    }

    public Task<DeploymentVerification?> GetByIdAsync(Guid verificationId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        VerificationDto? dto = scope.Database.SingleOrDefault<VerificationDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.VerificationsTableName} WHERE id = @0",
            verificationId);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    public Task<IReadOnlyList<DeploymentVerification>> ListForDeploymentAsync(
        Guid deploymentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default) =>
        ListAsync(deploymentId: deploymentId, skip: skip, take: take, cancellationToken: cancellationToken);

    public Task<IReadOnlyList<DeploymentVerification>> ListAsync(
        Guid? deploymentId = null,
        Guid? planId = null,
        Guid? targetEnvironmentId = null,
        VerificationStatus? status = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        take = Math.Clamp(take, 1, 200);
        skip = Math.Max(0, skip);

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        var sql = new Sql($"SELECT * FROM {EnvironmentManagerConstants.VerificationsTableName} WHERE 1=1");
        if (deploymentId is Guid d)
        {
            sql.Append(" AND deploymentId = @0", d);
        }

        if (planId is Guid p)
        {
            sql.Append(" AND planId = @0", p);
        }

        if (targetEnvironmentId is Guid t)
        {
            sql.Append(" AND targetEnvironmentId = @0", t);
        }

        if (status is VerificationStatus st)
        {
            sql.Append(" AND status = @0", (int)st);
        }

        sql.Append(" ORDER BY startedUtc DESC");
        List<VerificationDto> rows = scope.Database.Fetch<VerificationDto>(sql);
        return Task.FromResult<IReadOnlyList<DeploymentVerification>>(
            rows.Skip(skip).Take(take).Select(FromDto).ToArray());
    }

    private static VerificationDto ToDto(DeploymentVerification v) =>
        new()
        {
            Id = v.Id,
            DeploymentId = v.DeploymentId,
            PlanId = v.PlanId,
            PlanFingerprint = v.PlanFingerprint,
            TargetEnvironmentId = v.TargetEnvironmentId,
            Status = (int)v.Status,
            StartedBy = v.StartedBy,
            StartedUtc = v.StartedUtc.UtcDateTime,
            CompletedUtc = v.CompletedUtc?.UtcDateTime,
            SchemaVersion = v.SchemaVersion,
            PolicyVersion = v.PolicyVersion,
            VerificationFingerprint = v.Fingerprint,
            ObservedSnapshotId = v.ObservedTargetSnapshotId,
            FailureCode = (int)v.FailureCode,
            PayloadJson = JsonSerializer.Serialize(ToPayload(v), JsonOptions),
        };

    private static DeploymentVerification FromDto(VerificationDto dto)
    {
        VerificationPayload payload = JsonSerializer.Deserialize<VerificationPayload>(dto.PayloadJson, JsonOptions)
            ?? throw new InvalidOperationException($"Verification '{dto.Id:D}' payload is corrupt.");

        return new DeploymentVerification(
            dto.Id,
            dto.DeploymentId,
            payload.DeploymentFingerprint,
            dto.PlanId,
            dto.PlanFingerprint,
            payload.SourceEnvironmentId,
            dto.TargetEnvironmentId,
            payload.TargetRemoteIdentity,
            payload.PlannedTargetSnapshotId,
            payload.PlannedTargetSnapshotFingerprint,
            dto.ObservedSnapshotId,
            payload.ObservedTargetSnapshotFingerprint,
            payload.ExpectedStateDescriptor,
            dto.SchemaVersion,
            dto.PolicyVersion,
            (VerificationStatus)dto.Status,
            dto.StartedBy,
            new DateTimeOffset(DateTime.SpecifyKind(dto.StartedUtc, DateTimeKind.Utc)),
            payload.SnapshotCapturedUtc,
            dto.CompletedUtc is DateTime c
                ? new DateTimeOffset(DateTime.SpecifyKind(c, DateTimeKind.Utc))
                : null,
            payload.StepVerifications.Select(s => new StepVerification(
                s.DeploymentStepId,
                s.PlanStepId,
                s.PlanStepFingerprint,
                s.Sequence,
                s.Operation,
                s.Kind,
                s.Identity,
                s.DisplayName,
                s.ExpectedState,
                s.ObservedState,
                s.Status,
                s.Differences,
                s.Evidence)).ToArray(),
            payload.UnexpectedChanges.Select(u => new UnexpectedChange(
                u.Kind, u.ItemKind, u.Identity, u.DisplayName, u.BaselineFingerprint, u.ObservedFingerprint, u.Evidence)).ToArray(),
            payload.Findings.Select(f => new VerificationFinding(
                f.Code, f.Severity, f.Kind, f.Identity, f.Expected, f.Observed, f.FieldPath, f.Message, f.Evidence)).ToArray(),
            new VerificationSummary(
                payload.Summary.TotalPlannedSteps,
                payload.Summary.Matched,
                payload.Summary.Mismatched,
                payload.Summary.NotExecuted,
                payload.Summary.Unverifiable,
                payload.Summary.UnexpectedAdded,
                payload.Summary.UnexpectedModified,
                payload.Summary.UnexpectedRemoved,
                payload.Summary.DependencyIssues,
                payload.Summary.DriftFindings,
                payload.Summary.Warnings,
                payload.Summary.Errors),
            dto.VerificationFingerprint,
            (VerificationFailureCode)dto.FailureCode,
            payload.FailureMessage);
    }

    private static VerificationPayload ToPayload(DeploymentVerification v) =>
        new()
        {
            DeploymentFingerprint = v.DeploymentFingerprint,
            SourceEnvironmentId = v.SourceEnvironmentId,
            TargetRemoteIdentity = v.TargetRemoteIdentity,
            PlannedTargetSnapshotId = v.PlannedTargetSnapshotId,
            PlannedTargetSnapshotFingerprint = v.PlannedTargetSnapshotFingerprint,
            ObservedTargetSnapshotFingerprint = v.ObservedTargetSnapshotFingerprint,
            ExpectedStateDescriptor = v.ExpectedStateDescriptor,
            SnapshotCapturedUtc = v.SnapshotCapturedUtc,
            FailureMessage = v.FailureMessage,
            StepVerifications = v.StepVerifications.Select(s => new StepVerificationPayload
            {
                DeploymentStepId = s.DeploymentStepId,
                PlanStepId = s.PlanStepId,
                PlanStepFingerprint = s.PlanStepFingerprint,
                Sequence = s.Sequence,
                Operation = s.Operation,
                Kind = s.Kind,
                Identity = s.Identity,
                DisplayName = s.DisplayName,
                ExpectedState = s.ExpectedState,
                ObservedState = s.ObservedState,
                Status = s.Status,
                Differences = s.Differences.ToArray(),
                Evidence = s.Evidence.ToArray(),
            }).ToArray(),
            UnexpectedChanges = v.UnexpectedChanges.Select(u => new UnexpectedChangePayload
            {
                Kind = u.Kind,
                ItemKind = u.ItemKind,
                Identity = u.Identity,
                DisplayName = u.DisplayName,
                BaselineFingerprint = u.BaselineFingerprint,
                ObservedFingerprint = u.ObservedFingerprint,
                Evidence = u.Evidence.ToArray(),
            }).ToArray(),
            Findings = v.Findings.Select(f => new FindingPayload
            {
                Code = f.Code,
                Severity = f.Severity,
                Kind = f.Kind,
                Identity = f.Identity,
                Expected = f.Expected,
                Observed = f.Observed,
                FieldPath = f.FieldPath,
                Message = f.Message,
                Evidence = f.Evidence.ToArray(),
            }).ToArray(),
            Summary = new SummaryPayload
            {
                TotalPlannedSteps = v.Summary.TotalPlannedSteps,
                Matched = v.Summary.Matched,
                Mismatched = v.Summary.Mismatched,
                NotExecuted = v.Summary.NotExecuted,
                Unverifiable = v.Summary.Unverifiable,
                UnexpectedAdded = v.Summary.UnexpectedAdded,
                UnexpectedModified = v.Summary.UnexpectedModified,
                UnexpectedRemoved = v.Summary.UnexpectedRemoved,
                DependencyIssues = v.Summary.DependencyIssues,
                DriftFindings = v.Summary.DriftFindings,
                Warnings = v.Summary.Warnings,
                Errors = v.Summary.Errors,
            },
        };

    private sealed class VerificationPayload
    {
        public string DeploymentFingerprint { get; set; } = string.Empty;
        public Guid SourceEnvironmentId { get; set; }
        public string? TargetRemoteIdentity { get; set; }
        public Guid PlannedTargetSnapshotId { get; set; }
        public string PlannedTargetSnapshotFingerprint { get; set; } = string.Empty;
        public string? ObservedTargetSnapshotFingerprint { get; set; }
        public string? ExpectedStateDescriptor { get; set; }
        public DateTimeOffset? SnapshotCapturedUtc { get; set; }
        public string? FailureMessage { get; set; }
        public StepVerificationPayload[] StepVerifications { get; set; } = Array.Empty<StepVerificationPayload>();
        public UnexpectedChangePayload[] UnexpectedChanges { get; set; } = Array.Empty<UnexpectedChangePayload>();
        public FindingPayload[] Findings { get; set; } = Array.Empty<FindingPayload>();
        public SummaryPayload Summary { get; set; } = new();
    }

    private sealed class StepVerificationPayload
    {
        public Guid DeploymentStepId { get; set; }
        public Guid PlanStepId { get; set; }
        public string PlanStepFingerprint { get; set; } = string.Empty;
        public int Sequence { get; set; }
        public PlanOperation Operation { get; set; }
        public SnapshotItemKind Kind { get; set; }
        public string Identity { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string? ExpectedState { get; set; }
        public string? ObservedState { get; set; }
        public StepVerificationStatus Status { get; set; }
        public string[] Differences { get; set; } = Array.Empty<string>();
        public string[] Evidence { get; set; } = Array.Empty<string>();
    }

    private sealed class UnexpectedChangePayload
    {
        public UnexpectedChangeKind Kind { get; set; }
        public SnapshotItemKind ItemKind { get; set; }
        public string Identity { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string? BaselineFingerprint { get; set; }
        public string? ObservedFingerprint { get; set; }
        public string[] Evidence { get; set; } = Array.Empty<string>();
    }

    private sealed class FindingPayload
    {
        public string Code { get; set; } = string.Empty;
        public VerificationFindingSeverity Severity { get; set; }
        public SnapshotItemKind? Kind { get; set; }
        public string? Identity { get; set; }
        public string? Expected { get; set; }
        public string? Observed { get; set; }
        public string? FieldPath { get; set; }
        public string Message { get; set; } = string.Empty;
        public string[] Evidence { get; set; } = Array.Empty<string>();
    }

    private sealed class SummaryPayload
    {
        public int TotalPlannedSteps { get; set; }
        public int Matched { get; set; }
        public int Mismatched { get; set; }
        public int NotExecuted { get; set; }
        public int Unverifiable { get; set; }
        public int UnexpectedAdded { get; set; }
        public int UnexpectedModified { get; set; }
        public int UnexpectedRemoved { get; set; }
        public int DependencyIssues { get; set; }
        public int DriftFindings { get; set; }
        public int Warnings { get; set; }
        public int Errors { get; set; }
    }
}
