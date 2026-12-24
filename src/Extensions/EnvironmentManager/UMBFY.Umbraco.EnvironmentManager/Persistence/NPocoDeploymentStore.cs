using System.Text.Json;
using System.Text.Json.Serialization;
using NPoco;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

public sealed class NPocoDeploymentStore : IDeploymentStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly IScopeProvider _scopeProvider;

    public NPocoDeploymentStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = Ensure.NotNull(scopeProvider, nameof(scopeProvider));
    }

    public Task<Deployment> SaveAsync(Deployment deployment, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(deployment, nameof(deployment));
        using IScope scope = _scopeProvider.CreateWriteScope();
        DeploymentDto? existing = scope.Database.SingleOrDefault<DeploymentDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.DeploymentsTableName} WHERE id = @0",
            deployment.Id);
        DeploymentDto dto = ToDto(deployment);
        if (existing is null)
        {
            scope.Database.Insert(dto);
        }
        else
        {
            scope.Database.Update(dto);
        }

        scope.Complete();
        return Task.FromResult(deployment);
    }

    public Task<Deployment?> TryUpdateAsync(
        Deployment deployment,
        int expectedConcurrencyToken,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(deployment, nameof(deployment));
        using IScope scope = _scopeProvider.CreateWriteScope();
        DeploymentDto? existing = scope.Database.SingleOrDefault<DeploymentDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.DeploymentsTableName} WHERE id = @0",
            deployment.Id);
        if (existing is null || existing.ConcurrencyToken != expectedConcurrencyToken)
        {
            scope.Complete();
            return Task.FromResult<Deployment?>(null);
        }

        Deployment bumped = deployment.With(concurrencyToken: expectedConcurrencyToken + 1);
        scope.Database.Update(ToDto(bumped));
        scope.Complete();
        return Task.FromResult<Deployment?>(bumped);
    }

    public Task<Deployment?> GetByIdAsync(Guid deploymentId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        DeploymentDto? dto = scope.Database.SingleOrDefault<DeploymentDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.DeploymentsTableName} WHERE id = @0",
            deploymentId);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    public Task<Deployment?> GetActiveForTargetAsync(Guid targetEnvironmentId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        DeploymentDto? dto = scope.Database.FirstOrDefault<DeploymentDto>(
            $"""
             SELECT * FROM {EnvironmentManagerConstants.DeploymentsTableName}
             WHERE targetEnvironmentId = @0 AND status IN (@1,@2,@3)
             ORDER BY startedUtc DESC
             """,
            targetEnvironmentId,
            (int)DeploymentStatus.Pending,
            (int)DeploymentStatus.Validating,
            (int)DeploymentStatus.Running);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    public Task<Deployment?> GetSuccessfulForPlanAsync(
        Guid planId,
        string planFingerprint,
        Guid targetEnvironmentId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        DeploymentDto? dto = scope.Database.FirstOrDefault<DeploymentDto>(
            $"""
             SELECT * FROM {EnvironmentManagerConstants.DeploymentsTableName}
             WHERE planId = @0 AND planFingerprint = @1 AND targetEnvironmentId = @2 AND status = @3
             ORDER BY startedUtc DESC
             """,
            planId,
            planFingerprint,
            targetEnvironmentId,
            (int)DeploymentStatus.Succeeded);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    public Task<IReadOnlyList<Deployment>> ListAsync(
        Guid? sourceEnvironmentId = null,
        Guid? targetEnvironmentId = null,
        Guid? planId = null,
        DeploymentStatus? status = null,
        bool? activeOnly = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        take = Math.Clamp(take, 1, 200);
        skip = Math.Max(0, skip);
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        Sql sql = AppendListFilters(
            new Sql($"SELECT * FROM {EnvironmentManagerConstants.DeploymentsTableName} WHERE 1=1"),
            sourceEnvironmentId,
            targetEnvironmentId,
            planId,
            status,
            activeOnly);

        sql.Append(" ORDER BY startedUtc DESC");

        // Paged in SQL: the deployment history grows for the life of the site, so
        // fetching it all to page in memory would read the whole table per request.
        List<DeploymentDto> rows = scope.Database.SkipTake<DeploymentDto>(skip, take, sql);
        return Task.FromResult<IReadOnlyList<Deployment>>(
            rows.Select(FromDto).ToArray());
    }

    public Task<int> CountAsync(
        Guid? sourceEnvironmentId = null,
        Guid? targetEnvironmentId = null,
        Guid? planId = null,
        DeploymentStatus? status = null,
        bool? activeOnly = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        Sql sql = AppendListFilters(
            new Sql($"SELECT COUNT(*) FROM {EnvironmentManagerConstants.DeploymentsTableName} WHERE 1=1"),
            sourceEnvironmentId,
            targetEnvironmentId,
            planId,
            status,
            activeOnly);
        return Task.FromResult(scope.Database.ExecuteScalar<int>(sql));
    }

    /// <summary>
    /// One place for the list filters so <see cref="ListAsync"/> and
    /// <see cref="CountAsync"/> can never disagree about what matches.
    /// </summary>
    private static Sql AppendListFilters(
        Sql sql,
        Guid? sourceEnvironmentId,
        Guid? targetEnvironmentId,
        Guid? planId,
        DeploymentStatus? status,
        bool? activeOnly)
    {
        if (sourceEnvironmentId is Guid s)
        {
            sql.Append(" AND sourceEnvironmentId = @0", s);
        }

        if (targetEnvironmentId is Guid t)
        {
            sql.Append(" AND targetEnvironmentId = @0", t);
        }

        if (planId is Guid p)
        {
            sql.Append(" AND planId = @0", p);
        }

        if (status is DeploymentStatus st)
        {
            sql.Append(" AND status = @0", (int)st);
        }

        // "Active" / "History" is decided here from DeploymentStatusGroups, so the
        // backoffice tabs page over the server's own classification.
        if (activeOnly is bool active)
        {
            int[] activeStatuses = DeploymentStatusGroups.Active.Select(x => (int)x).ToArray();
            sql.Append(active ? " AND status IN (@0)" : " AND status NOT IN (@0)", activeStatuses);
        }

        return sql;
    }

    public Task<DeploymentLock?> TryAcquireLockAsync(DeploymentLock deploymentLock, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(deploymentLock, nameof(deploymentLock));
        using IScope scope = _scopeProvider.CreateWriteScope();
        string table = EnvironmentManagerConstants.DeploymentLocksTableName;
        DateTime now = DateTime.UtcNow;
        DeploymentLockDto? existing = scope.Database.SingleOrDefault<DeploymentLockDto>(
            $"SELECT * FROM {table} WHERE targetEnvironmentId = @0",
            deploymentLock.TargetEnvironmentId);

        if (existing is null)
        {
            var inserted = new DeploymentLockDto
            {
                TargetEnvironmentId = deploymentLock.TargetEnvironmentId,
                DeploymentId = deploymentLock.DeploymentId,
                Owner = deploymentLock.Owner,
                AcquiredUtc = deploymentLock.AcquiredUtc.UtcDateTime,
                LeaseExpiresUtc = deploymentLock.LeaseExpiresUtc.UtcDateTime,
                TargetRemoteIdentity = deploymentLock.TargetRemoteIdentity,
                FencingToken = 1,
                CoordinatorNodeIdentity = deploymentLock.CoordinatorNodeIdentity,
                LastRenewedUtc = now,
            };
            try
            {
                scope.Database.Insert(inserted);
                scope.Complete();
                return Task.FromResult<DeploymentLock?>(ToLock(inserted));
            }
            catch
            {
                // Concurrent insert lost the race — fail closed.
                scope.Complete();
                return Task.FromResult<DeploymentLock?>(null);
            }
        }

        bool expired = existing.LeaseExpiresUtc <= now;
        bool sameDeployment = existing.DeploymentId == deploymentLock.DeploymentId;
        if (!expired && !sameDeployment)
        {
            scope.Complete();
            return Task.FromResult<DeploymentLock?>(null);
        }

        long nextFence = sameDeployment && !expired
            ? Math.Max(1, existing.FencingToken)
            : Math.Max(1, existing.FencingToken) + 1;

        // Conditional ownership transfer / re-acquire — prevents lost updates without fencing.
        int affected = scope.Database.Execute(
            $"""
             UPDATE {table}
             SET deploymentId = @0,
                 owner = @1,
                 acquiredUtc = @2,
                 leaseExpiresUtc = @3,
                 targetRemoteIdentity = @4,
                 fencingToken = @5,
                 coordinatorNodeIdentity = @6,
                 lastRenewedUtc = @7
             WHERE targetEnvironmentId = @8
               AND deploymentId = @9
               AND fencingToken = @10
               AND (@11 = 1 OR leaseExpiresUtc <= @12)
             """,
            deploymentLock.DeploymentId,
            deploymentLock.Owner,
            sameDeployment && !expired ? existing.AcquiredUtc : deploymentLock.AcquiredUtc.UtcDateTime,
            deploymentLock.LeaseExpiresUtc.UtcDateTime,
            deploymentLock.TargetRemoteIdentity ?? (object)DBNull.Value,
            nextFence,
            deploymentLock.CoordinatorNodeIdentity ?? (object)DBNull.Value,
            now,
            deploymentLock.TargetEnvironmentId,
            existing.DeploymentId,
            existing.FencingToken,
            sameDeployment ? 1 : 0,
            now);

        if (affected != 1)
        {
            scope.Complete();
            return Task.FromResult<DeploymentLock?>(null);
        }

        scope.Complete();
        return Task.FromResult<DeploymentLock?>(new DeploymentLock(
            deploymentLock.TargetEnvironmentId,
            deploymentLock.DeploymentId,
            deploymentLock.Owner,
            sameDeployment && !expired
                ? DateTime.SpecifyKind(existing.AcquiredUtc, DateTimeKind.Utc)
                : deploymentLock.AcquiredUtc,
            deploymentLock.LeaseExpiresUtc,
            deploymentLock.TargetRemoteIdentity,
            nextFence,
            deploymentLock.CoordinatorNodeIdentity,
            now));
    }

    public Task<bool> TryRenewLockAsync(
        Guid targetEnvironmentId,
        Guid deploymentId,
        long fencingToken,
        DateTimeOffset leaseExpiresUtc,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        DateTime now = DateTime.UtcNow;
        int affected = scope.Database.Execute(
            $"""
             UPDATE {EnvironmentManagerConstants.DeploymentLocksTableName}
             SET leaseExpiresUtc = @0, lastRenewedUtc = @1
             WHERE targetEnvironmentId = @2
               AND deploymentId = @3
               AND fencingToken = @4
               AND leaseExpiresUtc > @1
             """,
            leaseExpiresUtc.UtcDateTime,
            now,
            targetEnvironmentId,
            deploymentId,
            fencingToken);
        scope.Complete();
        return Task.FromResult(affected == 1);
    }

    public Task<bool> ValidateFenceAsync(
        Guid targetEnvironmentId,
        Guid deploymentId,
        long fencingToken,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        DeploymentLockDto? dto = scope.Database.SingleOrDefault<DeploymentLockDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.DeploymentLocksTableName} WHERE targetEnvironmentId = @0",
            targetEnvironmentId);
        if (dto is null)
        {
            return Task.FromResult(false);
        }

        DateTime now = DateTime.UtcNow;
        bool valid = dto.DeploymentId == deploymentId
                     && dto.FencingToken == fencingToken
                     && dto.LeaseExpiresUtc > now;
        return Task.FromResult(valid);
    }

    public Task ReleaseLockAsync(
        Guid targetEnvironmentId,
        Guid deploymentId,
        long? fencingToken = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        if (fencingToken is long fence)
        {
            scope.Database.Execute(
                $"""
                 DELETE FROM {EnvironmentManagerConstants.DeploymentLocksTableName}
                 WHERE targetEnvironmentId = @0 AND deploymentId = @1 AND fencingToken = @2
                 """,
                targetEnvironmentId,
                deploymentId,
                fence);
        }
        else
        {
            scope.Database.Execute(
                $"DELETE FROM {EnvironmentManagerConstants.DeploymentLocksTableName} WHERE targetEnvironmentId = @0 AND deploymentId = @1",
                targetEnvironmentId,
                deploymentId);
        }

        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<DeploymentLock?> GetLockAsync(Guid targetEnvironmentId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        DeploymentLockDto? dto = scope.Database.SingleOrDefault<DeploymentLockDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.DeploymentLocksTableName} WHERE targetEnvironmentId = @0",
            targetEnvironmentId);
        return Task.FromResult(dto is null ? null : ToLock(dto));
    }

    public async Task MarkStaleLockRecoveryAsync(
        Guid targetEnvironmentId,
        Guid deploymentId,
        CancellationToken cancellationToken = default)
    {
        Deployment? deployment = await GetByIdAsync(deploymentId, cancellationToken).ConfigureAwait(false);
        if (deployment is null || deployment.IsTerminal)
        {
            await ReleaseLockAsync(targetEnvironmentId, deploymentId, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        var evt = new DeploymentEvent(
            Guid.NewGuid(),
            DeploymentEventKind.RecoveryRequired,
            "system",
            DateTimeOffset.UtcNow,
            deployment.Id,
            deployment.PlanId,
            deployment.PlanFingerprint,
            deployment.TargetEnvironmentId,
            deployment.ApprovalRequestId,
            failureCode: DeploymentFailureCode.RecoveryRequired,
            reason: "StaleLock");
        Deployment updated = deployment.With(
            status: DeploymentStatus.RecoveryRequired,
            completedUtc: DateTimeOffset.UtcNow,
            events: deployment.Events.Concat([evt]).ToArray(),
            failureCode: DeploymentFailureCode.RecoveryRequired,
            failureMessage: "Execution outcome requires reconciliation after abandoned lock.");
        await TryUpdateAsync(updated, deployment.ConcurrencyToken, cancellationToken).ConfigureAwait(false);
        await ReleaseLockAsync(targetEnvironmentId, deploymentId, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    private static DeploymentLock ToLock(DeploymentLockDto dto) =>
        new(
            dto.TargetEnvironmentId,
            dto.DeploymentId,
            dto.Owner,
            DateTime.SpecifyKind(dto.AcquiredUtc, DateTimeKind.Utc),
            DateTime.SpecifyKind(dto.LeaseExpiresUtc, DateTimeKind.Utc),
            dto.TargetRemoteIdentity,
            dto.FencingToken < 1 ? 1 : dto.FencingToken,
            dto.CoordinatorNodeIdentity,
            dto.LastRenewedUtc is DateTime renewed
                ? DateTime.SpecifyKind(renewed, DateTimeKind.Utc)
                : DateTime.SpecifyKind(dto.AcquiredUtc, DateTimeKind.Utc));

    public Task<RemoteExecutionReceipt?> GetReceiptAsync(
        Guid deploymentId,
        string stepFingerprint,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        RemoteExecutionReceiptDto? dto = scope.Database.SingleOrDefault<RemoteExecutionReceiptDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.RemoteExecutionReceiptsTableName} WHERE deploymentId = @0 AND stepFingerprint = @1",
            deploymentId,
            stepFingerprint);
        if (dto is null)
        {
            return Task.FromResult<RemoteExecutionReceipt?>(null);
        }

        StepResult? result = JsonSerializer.Deserialize<StepResultPayload>(dto.PayloadJson, JsonOptions) is { } p
            ? new StepResult(
                p.Success,
                p.Operation,
                p.Kind,
                p.Identity,
                p.BeforeFingerprint,
                p.ExpectedFingerprint,
                p.ObservedFingerprint,
                p.Message,
                p.FailureCode,
                p.Evidence)
            : null;
        return Task.FromResult<RemoteExecutionReceipt?>(new RemoteExecutionReceipt(
            dto.DeploymentId,
            dto.StepFingerprint,
            dto.TargetIdentity,
            (DeploymentStepStatus)dto.Status,
            result,
            DateTime.SpecifyKind(dto.RecordedUtc, DateTimeKind.Utc)));
    }

    public Task SaveReceiptAsync(RemoteExecutionReceipt receipt, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(receipt, nameof(receipt));
        using IScope scope = _scopeProvider.CreateWriteScope();
        RemoteExecutionReceiptDto? existing = scope.Database.SingleOrDefault<RemoteExecutionReceiptDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.RemoteExecutionReceiptsTableName} WHERE deploymentId = @0 AND stepFingerprint = @1",
            receipt.DeploymentId,
            receipt.StepFingerprint);
        var dto = new RemoteExecutionReceiptDto
        {
            Id = existing?.Id ?? Guid.NewGuid(),
            DeploymentId = receipt.DeploymentId,
            StepFingerprint = receipt.StepFingerprint,
            TargetIdentity = receipt.TargetIdentity,
            Status = (int)receipt.Status,
            RecordedUtc = receipt.RecordedUtc.UtcDateTime,
            PayloadJson = JsonSerializer.Serialize(
                receipt.Result is null
                    ? new StepResultPayload()
                    : new StepResultPayload
                    {
                        Success = receipt.Result.Success,
                        Operation = receipt.Result.Operation,
                        Kind = receipt.Result.Kind,
                        Identity = receipt.Result.Identity,
                        BeforeFingerprint = receipt.Result.BeforeFingerprint,
                        ExpectedFingerprint = receipt.Result.ExpectedFingerprint,
                        ObservedFingerprint = receipt.Result.ObservedFingerprint,
                        Message = receipt.Result.Message,
                        FailureCode = receipt.Result.FailureCode,
                        Evidence = receipt.Result.Evidence,
                    },
                JsonOptions),
        };
        if (existing is null)
        {
            scope.Database.Insert(dto);
        }
        else
        {
            scope.Database.Update(dto);
        }

        scope.Complete();
        return Task.CompletedTask;
    }

    private static DeploymentDto ToDto(Deployment d) =>
        new()
        {
            Id = d.Id,
            PlanId = d.PlanId,
            PlanFingerprint = d.PlanFingerprint,
            SourceEnvironmentId = d.SourceEnvironmentId,
            TargetEnvironmentId = d.TargetEnvironmentId,
            Status = (int)d.Status,
            StartedBy = d.StartedBy,
            StartedUtc = d.StartedUtc.UtcDateTime,
            CompletedUtc = d.CompletedUtc?.UtcDateTime,
            SchemaVersion = d.SchemaVersion,
            PolicyVersion = d.PolicyVersion,
            DeploymentFingerprint = d.DeploymentFingerprint,
            ConcurrencyToken = d.ConcurrencyToken,
            FailureCode = (int)d.FailureCode,
            PayloadJson = JsonSerializer.Serialize(ToPayload(d), JsonOptions),
        };

    private static Deployment FromDto(DeploymentDto dto)
    {
        Payload payload = JsonSerializer.Deserialize<Payload>(dto.PayloadJson, JsonOptions) ?? new Payload();
        DeploymentStep[] steps = (payload.Steps ?? Array.Empty<StepPayload>())
            .Select(s => new DeploymentStep(
                s.Id,
                dto.Id,
                s.PlanStepId,
                s.PlanStepFingerprint,
                s.Sequence,
                s.Operation,
                s.Kind,
                s.Identity,
                s.DisplayName,
                s.Status,
                s.StartedUtc is DateTime st ? DateTime.SpecifyKind(st, DateTimeKind.Utc) : null,
                s.CompletedUtc is DateTime ct ? DateTime.SpecifyKind(ct, DateTimeKind.Utc) : null,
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
                s.FailureCode,
                s.FailureMessage))
            .ToArray();
        DeploymentEvent[] events = (payload.Events ?? Array.Empty<EventPayload>())
            .Select(e => new DeploymentEvent(
                e.Id,
                e.Kind,
                e.Actor,
                DateTime.SpecifyKind(e.OccurredUtc, DateTimeKind.Utc),
                e.DeploymentId,
                e.PlanId,
                e.PlanFingerprint,
                e.TargetEnvironmentId,
                e.ApprovalRequestId,
                e.StepId,
                e.StepSequence,
                e.FailureCode,
                e.Reason,
                e.Metadata))
            .ToArray();

        return new Deployment(
            dto.Id,
            dto.PlanId,
            dto.PlanFingerprint,
            payload.ApprovalRequestId,
            dto.SourceEnvironmentId,
            dto.TargetEnvironmentId,
            payload.SourceSnapshotId,
            payload.TargetSnapshotId,
            payload.SourceSnapshotFingerprint ?? string.Empty,
            payload.TargetSnapshotFingerprint ?? string.Empty,
            payload.TargetRemoteIdentity,
            (DeploymentStatus)dto.Status,
            dto.StartedBy,
            DateTime.SpecifyKind(dto.StartedUtc, DateTimeKind.Utc),
            dto.CompletedUtc is DateTime c ? DateTime.SpecifyKind(c, DateTimeKind.Utc) : null,
            dto.SchemaVersion,
            dto.PolicyVersion,
            dto.DeploymentFingerprint,
            steps,
            events,
            (DeploymentFailureCode)dto.FailureCode,
            payload.FailureMessage,
            payload.ProductionConfirmed,
            payload.CancellationRequested,
            dto.ConcurrencyToken);
    }

    private static Payload ToPayload(Deployment d) =>
        new()
        {
            ApprovalRequestId = d.ApprovalRequestId,
            SourceSnapshotId = d.SourceSnapshotId,
            TargetSnapshotId = d.TargetSnapshotId,
            SourceSnapshotFingerprint = d.SourceSnapshotFingerprint,
            TargetSnapshotFingerprint = d.TargetSnapshotFingerprint,
            TargetRemoteIdentity = d.TargetRemoteIdentity,
            FailureMessage = d.FailureMessage,
            ProductionConfirmed = d.ProductionConfirmed,
            CancellationRequested = d.CancellationRequested,
            Steps = d.Steps.Select(s => new StepPayload
            {
                Id = s.Id,
                PlanStepId = s.PlanStepId,
                PlanStepFingerprint = s.PlanStepFingerprint,
                Sequence = s.Sequence,
                Operation = s.Operation,
                Kind = s.Kind,
                Identity = s.Identity,
                DisplayName = s.DisplayName,
                Status = s.Status,
                StartedUtc = s.StartedUtc?.UtcDateTime,
                CompletedUtc = s.CompletedUtc?.UtcDateTime,
                FailureCode = s.FailureCode,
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
            Events = d.Events.Select(e => new EventPayload
            {
                Id = e.Id,
                Kind = e.Kind,
                Actor = e.Actor,
                OccurredUtc = e.OccurredUtc.UtcDateTime,
                DeploymentId = e.DeploymentId,
                PlanId = e.PlanId,
                PlanFingerprint = e.PlanFingerprint,
                TargetEnvironmentId = e.TargetEnvironmentId,
                ApprovalRequestId = e.ApprovalRequestId,
                StepId = e.StepId,
                StepSequence = e.StepSequence,
                FailureCode = e.FailureCode,
                Reason = e.Reason,
                Metadata = e.Metadata,
            }).ToArray(),
        };

    private sealed class Payload
    {
        public Guid? ApprovalRequestId { get; set; }
        public Guid SourceSnapshotId { get; set; }
        public Guid TargetSnapshotId { get; set; }
        public string? SourceSnapshotFingerprint { get; set; }
        public string? TargetSnapshotFingerprint { get; set; }
        public string? TargetRemoteIdentity { get; set; }
        public string? FailureMessage { get; set; }
        public bool ProductionConfirmed { get; set; }
        public bool CancellationRequested { get; set; }
        public StepPayload[]? Steps { get; set; }
        public EventPayload[]? Events { get; set; }
    }

    private sealed class StepPayload
    {
        public Guid Id { get; set; }
        public Guid PlanStepId { get; set; }
        public string PlanStepFingerprint { get; set; } = string.Empty;
        public int Sequence { get; set; }
        public PlanOperation Operation { get; set; }
        public SnapshotItemKind Kind { get; set; }
        public string Identity { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public DeploymentStepStatus Status { get; set; }
        public DateTime? StartedUtc { get; set; }
        public DateTime? CompletedUtc { get; set; }
        public DeploymentFailureCode FailureCode { get; set; }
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
        public DeploymentEventKind Kind { get; set; }
        public string Actor { get; set; } = string.Empty;
        public DateTime OccurredUtc { get; set; }
        public Guid DeploymentId { get; set; }
        public Guid PlanId { get; set; }
        public string PlanFingerprint { get; set; } = string.Empty;
        public Guid TargetEnvironmentId { get; set; }
        public Guid? ApprovalRequestId { get; set; }
        public Guid? StepId { get; set; }
        public int? StepSequence { get; set; }
        public DeploymentFailureCode FailureCode { get; set; }
        public string? Reason { get; set; }
        public string? Metadata { get; set; }
    }
}
