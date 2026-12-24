using System.Text.Json;
using System.Text.Json.Serialization;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

public sealed class NPocoRecoveryApprovalStore : IRecoveryApprovalStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly IScopeProvider _scopeProvider;

    public NPocoRecoveryApprovalStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = Ensure.NotNull(scopeProvider, nameof(scopeProvider));
    }

    public Task<RecoveryApproval> SaveAsync(RecoveryApproval approval, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(approval, nameof(approval));

        using IScope scope = _scopeProvider.CreateWriteScope();
        RecoveryApprovalDto? existing = scope.Database.SingleOrDefault<RecoveryApprovalDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.RecoveryApprovalsTableName} WHERE id = @0",
            approval.Id);
        RecoveryApprovalDto dto = ToDto(approval);
        if (existing is null)
        {
            scope.Database.Insert(dto);
        }
        else
        {
            // Allow updates only while Pending; completed approvals are immutable.
            if ((RecoveryApprovalStatus)existing.Status != RecoveryApprovalStatus.Pending)
            {
                throw new InvalidOperationException($"Recovery approval '{approval.Id:D}' is immutable.");
            }

            scope.Database.Update(dto);
        }

        scope.Complete();
        return Task.FromResult(approval);
    }

    public Task<RecoveryApproval?> GetByIdAsync(Guid approvalId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        RecoveryApprovalDto? dto = scope.Database.SingleOrDefault<RecoveryApprovalDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.RecoveryApprovalsTableName} WHERE id = @0",
            approvalId);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    public Task<RecoveryApproval?> GetLatestForPlanAsync(
        Guid recoveryPlanId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        RecoveryApprovalDto? dto = scope.Database.FirstOrDefault<RecoveryApprovalDto>(
            $"""
             SELECT * FROM {EnvironmentManagerConstants.RecoveryApprovalsTableName}
             WHERE recoveryPlanId = @0
             ORDER BY requestedUtc DESC
             """,
            recoveryPlanId);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    public Task<IReadOnlyList<RecoveryApproval>> ListForPlanAsync(
        Guid recoveryPlanId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        take = Math.Clamp(take, 1, 200);
        skip = Math.Max(0, skip);

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<RecoveryApprovalDto> rows = scope.Database.SkipTake<RecoveryApprovalDto>(
            skip,
            take,
            $"""
             SELECT * FROM {EnvironmentManagerConstants.RecoveryApprovalsTableName}
             WHERE recoveryPlanId = @0
             ORDER BY requestedUtc DESC
             """,
            recoveryPlanId);
        return Task.FromResult<IReadOnlyList<RecoveryApproval>>(
            rows.Select(FromDto).ToArray());
    }

    private static RecoveryApprovalDto ToDto(RecoveryApproval a) =>
        new()
        {
            Id = a.Id,
            RecoveryPlanId = a.RecoveryPlanId,
            RecoveryPlanFingerprint = a.RecoveryPlanFingerprint,
            Status = (int)a.Status,
            RequestedBy = a.RequestedBy,
            RequestedUtc = a.RequestedUtc.UtcDateTime,
            DecidedBy = a.DecidedBy,
            DecidedUtc = a.DecidedUtc?.UtcDateTime,
            Fingerprint = a.Fingerprint,
            PayloadJson = JsonSerializer.Serialize(
                new ApprovalPayload
                {
                    Comment = a.Comment,
                    DestructiveAcknowledged = a.DestructiveAcknowledged,
                    CriticalAcknowledged = a.CriticalAcknowledged,
                },
                JsonOptions),
        };

    private static RecoveryApproval FromDto(RecoveryApprovalDto dto)
    {
        ApprovalPayload payload = JsonSerializer.Deserialize<ApprovalPayload>(dto.PayloadJson, JsonOptions)
            ?? new ApprovalPayload();

        return new RecoveryApproval(
            dto.Id,
            dto.RecoveryPlanId,
            dto.RecoveryPlanFingerprint,
            (RecoveryApprovalStatus)dto.Status,
            dto.RequestedBy,
            new DateTimeOffset(DateTime.SpecifyKind(dto.RequestedUtc, DateTimeKind.Utc)),
            dto.DecidedBy,
            dto.DecidedUtc is DateTime d
                ? new DateTimeOffset(DateTime.SpecifyKind(d, DateTimeKind.Utc))
                : null,
            payload.Comment,
            payload.DestructiveAcknowledged,
            payload.CriticalAcknowledged,
            dto.Fingerprint);
    }

    private sealed class ApprovalPayload
    {
        public string? Comment { get; set; }
        public bool DestructiveAcknowledged { get; set; }
        public bool CriticalAcknowledged { get; set; }
    }
}
