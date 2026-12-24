using System.Text.Json;
using System.Text.Json.Serialization;
using NPoco;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

public sealed class NPocoApprovalRequestStore : IApprovalRequestStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly IScopeProvider _scopeProvider;

    public NPocoApprovalRequestStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = Ensure.NotNull(scopeProvider, nameof(scopeProvider));
    }

    public Task<ApprovalRequest> SaveAsync(ApprovalRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(request, nameof(request));

        using IScope scope = _scopeProvider.CreateWriteScope();
        ApprovalRequestDto? existing = scope.Database.SingleOrDefault<ApprovalRequestDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.ApprovalRequestsTableName} WHERE id = @0",
            request.Id);
        ApprovalRequestDto dto = ToDto(request);
        if (existing is null)
        {
            scope.Database.Insert(dto);
        }
        else
        {
            scope.Database.Update(dto);
        }

        scope.Complete();
        return Task.FromResult(request);
    }

    public Task<ApprovalRequest?> GetByIdAsync(Guid requestId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        ApprovalRequestDto? dto = scope.Database.SingleOrDefault<ApprovalRequestDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.ApprovalRequestsTableName} WHERE id = @0",
            requestId);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    public Task<ApprovalRequest?> GetLatestForPlanAsync(Guid planId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        ApprovalRequestDto? dto = scope.Database.FirstOrDefault<ApprovalRequestDto>(
            $"""
             SELECT * FROM {EnvironmentManagerConstants.ApprovalRequestsTableName}
             WHERE planId = @0
             ORDER BY requestedUtc DESC
             """,
            planId);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    public Task<IReadOnlyList<ApprovalRequest>> ListForPlanAsync(Guid planId, CancellationToken cancellationToken = default) =>
        ListAsync(planId: planId, take: 100, cancellationToken: cancellationToken);

    public Task<IReadOnlyList<ApprovalRequest>> ListAsync(
        Guid? planId = null,
        Guid? sourceEnvironmentId = null,
        Guid? targetEnvironmentId = null,
        ApprovalRequestStatus? status = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        take = Math.Clamp(take, 1, 200);
        skip = Math.Max(0, skip);

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        var sql = new Sql($"SELECT * FROM {EnvironmentManagerConstants.ApprovalRequestsTableName} WHERE 1=1");
        if (planId is Guid p)
        {
            sql.Append(" AND planId = @0", p);
        }

        if (sourceEnvironmentId is Guid s)
        {
            sql.Append(" AND sourceEnvironmentId = @0", s);
        }

        if (targetEnvironmentId is Guid t)
        {
            sql.Append(" AND targetEnvironmentId = @0", t);
        }

        if (status is ApprovalRequestStatus st)
        {
            sql.Append(" AND status = @0", (int)st);
        }

        sql.Append(" ORDER BY requestedUtc DESC");
        List<ApprovalRequestDto> rows = scope.Database.SkipTake<ApprovalRequestDto>(skip, take, sql);
        return Task.FromResult<IReadOnlyList<ApprovalRequest>>(
            rows.Select(FromDto).ToArray());
    }

    public Task<ApprovalRequest?> TryUpdateAsync(
        ApprovalRequest request,
        int expectedConcurrencyToken,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(request, nameof(request));

        using IScope scope = _scopeProvider.CreateWriteScope();
        ApprovalRequestDto? existing = scope.Database.SingleOrDefault<ApprovalRequestDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.ApprovalRequestsTableName} WHERE id = @0",
            request.Id);
        if (existing is null || existing.ConcurrencyToken != expectedConcurrencyToken)
        {
            scope.Complete();
            return Task.FromResult<ApprovalRequest?>(null);
        }

        ApprovalRequest bumped = request.WithStatus(
            request.Status,
            decisions: request.Decisions,
            events: request.Events,
            concurrencyToken: expectedConcurrencyToken + 1);
        ApprovalRequestDto dto = ToDto(bumped);
        scope.Database.Update(dto);
        scope.Complete();
        return Task.FromResult<ApprovalRequest?>(bumped);
    }

    private static ApprovalRequestDto ToDto(ApprovalRequest request) =>
        new()
        {
            Id = request.Id,
            PlanId = request.PlanId,
            PlanFingerprint = request.PlanFingerprint,
            SourceEnvironmentId = request.SourceEnvironmentId,
            TargetEnvironmentId = request.TargetEnvironmentId,
            RequestedBy = request.RequestedBy,
            RequestedUtc = request.RequestedUtc.UtcDateTime,
            Status = (int)request.Status,
            SchemaVersion = request.SchemaVersion,
            PolicyVersion = request.PolicyVersion,
            RequestFingerprint = request.RequestFingerprint,
            RequiredApprovals = request.Requirement.MinimumApprovals,
            ReceivedApprovals = request.ReceivedApprovals,
            ConcurrencyToken = request.ConcurrencyToken,
            ExpiresUtc = request.ExpiresUtc?.UtcDateTime,
            InvalidationReason = request.InvalidationReason,
            PayloadJson = JsonSerializer.Serialize(ToPayload(request), JsonOptions),
        };

    private static ApprovalRequest FromDto(ApprovalRequestDto dto)
    {
        Payload payload = JsonSerializer.Deserialize<Payload>(dto.PayloadJson, JsonOptions) ?? new Payload();
        var requirement = new ApprovalRequirement(
            required: true,
            minimumApprovals: dto.RequiredApprovals,
            selfApprovalAllowed: payload.SelfApprovalAllowed,
            destructiveAcknowledgementRequired: payload.DestructiveAcknowledgementRequired,
            criticalAcknowledgementRequired: payload.CriticalAcknowledgementRequired,
            reasons: payload.RequirementReasons ?? Array.Empty<string>());

        ApprovalDecision[] decisions = (payload.Decisions ?? Array.Empty<DecisionPayload>())
            .Select(d => new ApprovalDecision(
                d.Id,
                dto.Id,
                d.Decision,
                d.Actor,
                DateTime.SpecifyKind(d.DecidedUtc, DateTimeKind.Utc),
                d.PlanFingerprint,
                d.Comment,
                d.DestructiveAcknowledged,
                d.CriticalRiskAcknowledged))
            .ToArray();

        ApprovalEvent[] events = (payload.Events ?? Array.Empty<EventPayload>())
            .Select(e => new ApprovalEvent(
                e.Id,
                e.Kind,
                e.Actor,
                DateTime.SpecifyKind(e.OccurredUtc, DateTimeKind.Utc),
                e.PlanId,
                e.PlanFingerprint,
                dto.Id,
                e.TargetEnvironmentId,
                e.PolicyVersion,
                e.Reason,
                e.Metadata))
            .OrderBy(e => e.OccurredUtc)
            .ThenBy(e => e.Id)
            .ToArray();

        return new ApprovalRequest(
            dto.Id,
            dto.PlanId,
            dto.PlanFingerprint,
            dto.SourceEnvironmentId,
            dto.TargetEnvironmentId,
            payload.SourceSnapshotFingerprint ?? string.Empty,
            payload.TargetSnapshotFingerprint ?? string.Empty,
            payload.ImpactFingerprint ?? string.Empty,
            payload.PlanSchemaVersion ?? "1",
            payload.PlanPolicyVersion ?? "1",
            dto.SchemaVersion,
            dto.PolicyVersion,
            dto.RequestedBy,
            DateTime.SpecifyKind(dto.RequestedUtc, DateTimeKind.Utc),
            (ApprovalRequestStatus)dto.Status,
            payload.OverallRisk,
            payload.DestructiveSteps,
            payload.CriticalSteps,
            payload.HighSteps,
            requirement,
            dto.RequestFingerprint,
            decisions,
            events,
            dto.ExpiresUtc is DateTime exp ? DateTime.SpecifyKind(exp, DateTimeKind.Utc) : null,
            dto.InvalidationReason,
            payload.CancelledBy,
            payload.CancelledUtc is DateTime c ? DateTime.SpecifyKind(c, DateTimeKind.Utc) : null,
            payload.CancellationReason,
            payload.TargetRemoteIdentity,
            dto.ConcurrencyToken);
    }

    private static Payload ToPayload(ApprovalRequest request) =>
        new()
        {
            SourceSnapshotFingerprint = request.SourceSnapshotFingerprint,
            TargetSnapshotFingerprint = request.TargetSnapshotFingerprint,
            ImpactFingerprint = request.ImpactFingerprint,
            PlanSchemaVersion = request.PlanSchemaVersion,
            PlanPolicyVersion = request.PlanPolicyVersion,
            OverallRisk = request.OverallRisk,
            DestructiveSteps = request.DestructiveSteps,
            CriticalSteps = request.CriticalSteps,
            HighSteps = request.HighSteps,
            SelfApprovalAllowed = request.Requirement.SelfApprovalAllowed,
            DestructiveAcknowledgementRequired = request.Requirement.DestructiveAcknowledgementRequired,
            CriticalAcknowledgementRequired = request.Requirement.CriticalAcknowledgementRequired,
            RequirementReasons = request.Requirement.Reasons.ToArray(),
            TargetRemoteIdentity = request.TargetRemoteIdentity,
            CancelledBy = request.CancelledBy,
            CancelledUtc = request.CancelledUtc?.UtcDateTime,
            CancellationReason = request.CancellationReason,
            Decisions = request.Decisions.Select(d => new DecisionPayload(
                d.Id,
                d.Decision,
                d.Actor,
                d.DecidedUtc.UtcDateTime,
                d.PlanFingerprint,
                d.Comment,
                d.DestructiveAcknowledged,
                d.CriticalRiskAcknowledged)).ToArray(),
            Events = request.Events.Select(e => new EventPayload(
                e.Id,
                e.Kind,
                e.Actor,
                e.OccurredUtc.UtcDateTime,
                e.PlanId,
                e.PlanFingerprint,
                e.TargetEnvironmentId,
                e.PolicyVersion,
                e.Reason,
                e.Metadata)).ToArray(),
        };

    private sealed class Payload
    {
        public string? SourceSnapshotFingerprint { get; set; }
        public string? TargetSnapshotFingerprint { get; set; }
        public string? ImpactFingerprint { get; set; }
        public string? PlanSchemaVersion { get; set; }
        public string? PlanPolicyVersion { get; set; }
        public ImpactRiskLevel OverallRisk { get; set; }
        public int DestructiveSteps { get; set; }
        public int CriticalSteps { get; set; }
        public int HighSteps { get; set; }
        public bool SelfApprovalAllowed { get; set; }
        public bool DestructiveAcknowledgementRequired { get; set; }
        public bool CriticalAcknowledgementRequired { get; set; }
        public string[]? RequirementReasons { get; set; }
        public string? TargetRemoteIdentity { get; set; }
        public string? CancelledBy { get; set; }
        public DateTime? CancelledUtc { get; set; }
        public string? CancellationReason { get; set; }
        public DecisionPayload[]? Decisions { get; set; }
        public EventPayload[]? Events { get; set; }
    }

    private sealed record DecisionPayload(
        Guid Id,
        ApprovalDecisionKind Decision,
        string Actor,
        DateTime DecidedUtc,
        string PlanFingerprint,
        string? Comment,
        bool DestructiveAcknowledged,
        bool CriticalRiskAcknowledged);

    private sealed record EventPayload(
        Guid Id,
        ApprovalEventKind Kind,
        string Actor,
        DateTime OccurredUtc,
        Guid PlanId,
        string PlanFingerprint,
        Guid? TargetEnvironmentId,
        string? PolicyVersion,
        string? Reason,
        string? Metadata);
}
