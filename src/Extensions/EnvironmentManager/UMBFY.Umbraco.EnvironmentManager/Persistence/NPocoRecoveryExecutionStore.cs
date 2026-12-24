using System.Text.Json;
using System.Text.Json.Serialization;
using NPoco;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Domain.Verification;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

public sealed class NPocoRecoveryExecutionStore : IRecoveryExecutionStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly HashSet<RecoveryExecutionStatus> MutableStatuses =
    [
        RecoveryExecutionStatus.Pending,
        RecoveryExecutionStatus.Validating,
        RecoveryExecutionStatus.Running,
    ];

    private readonly IScopeProvider _scopeProvider;

    public NPocoRecoveryExecutionStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = Ensure.NotNull(scopeProvider, nameof(scopeProvider));
    }

    public Task<RecoveryExecution> SaveAsync(RecoveryExecution execution, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(execution, nameof(execution));

        using IScope scope = _scopeProvider.CreateWriteScope();
        RecoveryExecutionDto? existing = scope.Database.SingleOrDefault<RecoveryExecutionDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.RecoveryExecutionsTableName} WHERE id = @0",
            execution.Id);
        RecoveryExecutionDto dto = ToDto(execution);
        if (existing is null)
        {
            scope.Database.Insert(dto);
        }
        else
        {
            if (existing.CompletedUtc is not null
                || !MutableStatuses.Contains((RecoveryExecutionStatus)existing.Status))
            {
                throw new InvalidOperationException($"Recovery execution '{execution.Id:D}' is immutable.");
            }

            scope.Database.Update(dto);
        }

        scope.Complete();
        return Task.FromResult(execution);
    }

    public Task<RecoveryExecution?> TryUpdateAsync(
        RecoveryExecution execution,
        int expectedConcurrencyToken,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(execution, nameof(execution));

        using IScope scope = _scopeProvider.CreateWriteScope();
        RecoveryExecutionDto? existing = scope.Database.SingleOrDefault<RecoveryExecutionDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.RecoveryExecutionsTableName} WHERE id = @0",
            execution.Id);
        if (existing is null || existing.ConcurrencyToken != expectedConcurrencyToken)
        {
            scope.Complete();
            return Task.FromResult<RecoveryExecution?>(null);
        }

        if (existing.CompletedUtc is not null
            && MutableStatuses.Contains((RecoveryExecutionStatus)existing.Status) == false
            && execution.IsTerminal == false)
        {
            scope.Complete();
            return Task.FromResult<RecoveryExecution?>(null);
        }

        RecoveryExecution bumped = execution.With(concurrencyToken: expectedConcurrencyToken + 1);
        scope.Database.Update(ToDto(bumped));
        scope.Complete();
        return Task.FromResult<RecoveryExecution?>(bumped);
    }

    public Task<RecoveryExecution?> GetByIdAsync(Guid executionId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        RecoveryExecutionDto? dto = scope.Database.SingleOrDefault<RecoveryExecutionDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.RecoveryExecutionsTableName} WHERE id = @0",
            executionId);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    public Task<RecoveryExecution?> GetRestoredForPlanAsync(
        Guid recoveryPlanId,
        string recoveryPlanFingerprint,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        RecoveryExecutionDto? dto = scope.Database.FirstOrDefault<RecoveryExecutionDto>(
            $"""
             SELECT * FROM {EnvironmentManagerConstants.RecoveryExecutionsTableName}
             WHERE recoveryPlanId = @0
               AND recoveryPlanFingerprint = @1
               AND status = @2
             ORDER BY startedUtc DESC
             """,
            recoveryPlanId,
            recoveryPlanFingerprint,
            (int)RecoveryExecutionStatus.Restored);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    public Task<IReadOnlyList<RecoveryExecution>> ListAsync(
        Guid? deploymentId = null,
        Guid? recoveryPlanId = null,
        Guid? targetEnvironmentId = null,
        RecoveryExecutionStatus? status = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        take = Math.Clamp(take, 1, 200);
        skip = Math.Max(0, skip);

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        var sql = new Sql($"SELECT * FROM {EnvironmentManagerConstants.RecoveryExecutionsTableName} WHERE 1=1");
        if (deploymentId is Guid d)
        {
            sql.Append(" AND deploymentId = @0", d);
        }

        if (recoveryPlanId is Guid p)
        {
            sql.Append(" AND recoveryPlanId = @0", p);
        }

        if (targetEnvironmentId is Guid t)
        {
            sql.Append(" AND targetEnvironmentId = @0", t);
        }

        if (status is RecoveryExecutionStatus st)
        {
            sql.Append(" AND status = @0", (int)st);
        }

        sql.Append(" ORDER BY startedUtc DESC");
        List<RecoveryExecutionDto> rows = scope.Database.SkipTake<RecoveryExecutionDto>(skip, take, sql);
        return Task.FromResult<IReadOnlyList<RecoveryExecution>>(
            rows.Select(FromDto).ToArray());
    }

    private static RecoveryExecutionDto ToDto(RecoveryExecution e) =>
        new()
        {
            Id = e.Id,
            RecoveryPlanId = e.RecoveryPlanId,
            RecoveryPlanFingerprint = e.RecoveryPlanFingerprint,
            DeploymentId = e.DeploymentId,
            AssessmentId = e.AssessmentId,
            TargetEnvironmentId = e.TargetEnvironmentId,
            Status = (int)e.Status,
            StartedBy = e.StartedBy,
            StartedUtc = e.StartedUtc.UtcDateTime,
            CompletedUtc = e.CompletedUtc?.UtcDateTime,
            SchemaVersion = e.SchemaVersion,
            PolicyVersion = e.PolicyVersion,
            ExecutionFingerprint = e.ExecutionFingerprint,
            FailureCode = (int)e.FailureCode,
            ConcurrencyToken = e.ConcurrencyToken,
            PayloadJson = JsonSerializer.Serialize(ToPayload(e), JsonOptions),
        };

    private static RecoveryExecution FromDto(RecoveryExecutionDto dto)
    {
        ExecutionPayload payload = JsonSerializer.Deserialize<ExecutionPayload>(dto.PayloadJson, JsonOptions)
            ?? throw new InvalidOperationException($"Recovery execution '{dto.Id:D}' payload is corrupt.");

        RecoveryVerification? verification = payload.Verification is null
            ? null
            : new RecoveryVerification(
                payload.Verification.Id,
                payload.Verification.ExecutionId,
                payload.Verification.Status,
                payload.Verification.ObservedSnapshotId,
                payload.Verification.Fingerprint,
                (payload.Verification.StepResults ?? Array.Empty<StepVerificationPayload>()).Select(s =>
                    new RecoveryStepVerification(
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
                (payload.Verification.Findings ?? Array.Empty<FindingPayload>()).Select(f =>
                    new RecoveryFinding(
                        f.Code,
                        f.Severity,
                        f.Kind,
                        f.Identity,
                        f.Expected,
                        f.Observed,
                        f.FieldPath,
                        f.Message,
                        f.Evidence)).ToArray(),
                payload.Verification.Summary,
                payload.Verification.StartedUtc,
                payload.Verification.CompletedUtc);

        return new RecoveryExecution(
            dto.Id,
            dto.RecoveryPlanId,
            dto.RecoveryPlanFingerprint,
            dto.DeploymentId,
            dto.AssessmentId,
            dto.TargetEnvironmentId,
            payload.TargetRemoteIdentity,
            (RecoveryExecutionStatus)dto.Status,
            dto.StartedBy,
            new DateTimeOffset(DateTime.SpecifyKind(dto.StartedUtc, DateTimeKind.Utc)),
            dto.CompletedUtc is DateTime c
                ? new DateTimeOffset(DateTime.SpecifyKind(c, DateTimeKind.Utc))
                : null,
            dto.SchemaVersion,
            dto.PolicyVersion,
            dto.ExecutionFingerprint,
            (payload.Steps ?? Array.Empty<StepPayload>()).Select(s => new RecoveryExecutionStep(
                s.Id,
                s.ExecutionId,
                s.PlanStepId,
                s.PlanStepFingerprint,
                s.Sequence,
                s.Operation,
                s.Kind,
                s.Identity,
                s.DisplayName,
                s.Status,
                s.StartedUtc,
                s.CompletedUtc,
                s.Result is null
                    ? null
                    : new StepResult(
                        s.Result.Success,
                        s.Result.Operation,
                        s.Result.Kind,
                        s.Result.Identity,
                        s.Result.BeforeFingerprint,
                        s.Result.ExpectedFingerprint,
                        s.Result.ObservedFingerprint,
                        s.Result.Message,
                        s.Result.FailureCode,
                        s.Result.Evidence),
                s.FailureMessage)).ToArray(),
            (payload.Events ?? Array.Empty<EventPayload>()).Select(e => new RecoveryAuditEvent(
                e.Id,
                e.Kind,
                e.Actor,
                e.OccurredUtc,
                e.ExecutionId,
                e.PlanId,
                e.Message,
                e.FailureCode)).ToArray(),
            (RecoveryFailureCode)dto.FailureCode,
            payload.FailureMessage,
            payload.SucceededSteps,
            payload.FailedSteps,
            payload.ObservedPostSnapshotId,
            payload.VerificationId ?? verification?.Id,
            verification,
            dto.ConcurrencyToken);
    }

    private static ExecutionPayload ToPayload(RecoveryExecution e) =>
        new()
        {
            TargetRemoteIdentity = e.TargetRemoteIdentity,
            FailureMessage = e.FailureMessage,
            SucceededSteps = e.SucceededSteps,
            FailedSteps = e.FailedSteps,
            ObservedPostSnapshotId = e.ObservedPostSnapshotId,
            VerificationId = e.VerificationId,
            Steps = e.Steps.Select(s => new StepPayload
            {
                Id = s.Id,
                ExecutionId = s.ExecutionId,
                PlanStepId = s.PlanStepId,
                PlanStepFingerprint = s.PlanStepFingerprint,
                Sequence = s.Sequence,
                Operation = s.Operation,
                Kind = s.Kind,
                Identity = s.Identity,
                DisplayName = s.DisplayName,
                Status = s.Status,
                StartedUtc = s.StartedUtc,
                CompletedUtc = s.CompletedUtc,
                FailureMessage = s.FailureMessage,
                Result = s.Result is null
                    ? null
                    : new StepResultPayload
                    {
                        Success = s.Result.Success,
                        Operation = s.Result.Operation,
                        Kind = s.Result.Kind,
                        Identity = s.Result.Identity,
                        BeforeFingerprint = s.Result.BeforeFingerprint,
                        ExpectedFingerprint = s.Result.ExpectedFingerprint,
                        ObservedFingerprint = s.Result.ObservedFingerprint,
                        Message = s.Result.Message,
                        FailureCode = s.Result.FailureCode,
                        Evidence = s.Result.Evidence,
                    },
            }).ToArray(),
            Events = e.Events.Select(ev => new EventPayload
            {
                Id = ev.Id,
                Kind = ev.Kind,
                Actor = ev.Actor,
                OccurredUtc = ev.OccurredUtc,
                ExecutionId = ev.ExecutionId,
                PlanId = ev.PlanId,
                Message = ev.Message,
                FailureCode = ev.FailureCode,
            }).ToArray(),
            Verification = e.Verification is null
                ? null
                : new VerificationPayload
                {
                    Id = e.Verification.Id,
                    ExecutionId = e.Verification.ExecutionId,
                    Status = e.Verification.Status,
                    ObservedSnapshotId = e.Verification.ObservedSnapshotId,
                    Fingerprint = e.Verification.Fingerprint,
                    Summary = e.Verification.Summary,
                    StartedUtc = e.Verification.StartedUtc,
                    CompletedUtc = e.Verification.CompletedUtc,
                    StepResults = e.Verification.StepResults.Select(s => new StepVerificationPayload
                    {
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
                    Findings = e.Verification.Findings.Select(f => new FindingPayload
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
                },
        };

    private sealed class ExecutionPayload
    {
        public string? TargetRemoteIdentity { get; set; }
        public string? FailureMessage { get; set; }
        public int SucceededSteps { get; set; }
        public int FailedSteps { get; set; }
        public Guid? ObservedPostSnapshotId { get; set; }
        public Guid? VerificationId { get; set; }
        public StepPayload[]? Steps { get; set; }
        public EventPayload[]? Events { get; set; }
        public VerificationPayload? Verification { get; set; }
    }

    private sealed class StepPayload
    {
        public Guid Id { get; set; }
        public Guid ExecutionId { get; set; }
        public Guid PlanStepId { get; set; }
        public string PlanStepFingerprint { get; set; } = string.Empty;
        public int Sequence { get; set; }
        public RecoveryOperation Operation { get; set; }
        public SnapshotItemKind Kind { get; set; }
        public string Identity { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public RecoveryStepStatus Status { get; set; }
        public DateTimeOffset? StartedUtc { get; set; }
        public DateTimeOffset? CompletedUtc { get; set; }
        public string? FailureMessage { get; set; }
        public StepResultPayload? Result { get; set; }
    }

    private sealed class StepResultPayload
    {
        public bool Success { get; set; }
        public PlanOperation Operation { get; set; }
        public SnapshotItemKind Kind { get; set; }
        public string Identity { get; set; } = string.Empty;
        public string? BeforeFingerprint { get; set; }
        public string? ExpectedFingerprint { get; set; }
        public string? ObservedFingerprint { get; set; }
        public string Message { get; set; } = string.Empty;
        public DeploymentFailureCode FailureCode { get; set; }
        public string? Evidence { get; set; }
    }

    private sealed class EventPayload
    {
        public Guid Id { get; set; }
        public string Kind { get; set; } = string.Empty;
        public string Actor { get; set; } = string.Empty;
        public DateTimeOffset OccurredUtc { get; set; }
        public Guid? ExecutionId { get; set; }
        public Guid? PlanId { get; set; }
        public string? Message { get; set; }
        public RecoveryFailureCode FailureCode { get; set; }
    }

    private sealed class VerificationPayload
    {
        public Guid Id { get; set; }
        public Guid ExecutionId { get; set; }
        public VerificationStatus Status { get; set; }
        public Guid ObservedSnapshotId { get; set; }
        public string Fingerprint { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public DateTimeOffset StartedUtc { get; set; }
        public DateTimeOffset CompletedUtc { get; set; }
        public StepVerificationPayload[]? StepResults { get; set; }
        public FindingPayload[]? Findings { get; set; }
    }

    private sealed class StepVerificationPayload
    {
        public Guid PlanStepId { get; set; }
        public string PlanStepFingerprint { get; set; } = string.Empty;
        public int Sequence { get; set; }
        public RecoveryOperation Operation { get; set; }
        public SnapshotItemKind Kind { get; set; }
        public string Identity { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string? ExpectedState { get; set; }
        public string? ObservedState { get; set; }
        public StepVerificationStatus Status { get; set; }
        public string[] Differences { get; set; } = Array.Empty<string>();
        public string[] Evidence { get; set; } = Array.Empty<string>();
    }

    private sealed class FindingPayload
    {
        public string Code { get; set; } = string.Empty;
        public RecoveryFindingSeverity Severity { get; set; }
        public SnapshotItemKind? Kind { get; set; }
        public string? Identity { get; set; }
        public string? Expected { get; set; }
        public string? Observed { get; set; }
        public string? FieldPath { get; set; }
        public string Message { get; set; } = string.Empty;
        public string[] Evidence { get; set; } = Array.Empty<string>();
    }
}
