using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Policy;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentGuard.SafeDelete;

public sealed class SafeDeleteTargetResult
{
    public required Guid TargetKey { get; init; }
    public required DependencyTargetKind TargetKind { get; init; }
    public required ContentGuardDecisionKind Decision { get; init; }
    public required ContentGuardReasonCode Reason { get; init; }
    public required string Fingerprint { get; init; }
    public string? TargetDisplayName { get; init; }
    public required int VisibleDependencyTotal { get; init; }
    public required bool HasRestrictedDependencies { get; init; }
    public IReadOnlyList<WhereUsedItem> VisibleItems { get; init; } = [];

    /// <summary>
    /// Total inbound edges including unauthorized sources.
    /// Used for enforcement/tests only — never serialized to client DTOs.
    /// </summary>
    public int TotalDependencyCount { get; init; }

    public bool AllowsDestructiveOperationWithoutConfirmation =>
        Decision is ContentGuardDecisionKind.Safe or ContentGuardDecisionKind.Warning;

    public bool RequiresValidConfirmation =>
        Decision is ContentGuardDecisionKind.RequiresConfirmation;

    public bool MustBlock =>
        Decision is ContentGuardDecisionKind.Blocked or ContentGuardDecisionKind.Indeterminate;
}

public sealed class SafeDeleteBulkResult
{
    public IReadOnlyList<SafeDeleteTargetResult> Targets { get; init; } = [];

    public bool AnyMustBlock => Targets.Any(t => t.MustBlock);
    public bool AnyRequiresConfirmation => Targets.Any(t => t.RequiresValidConfirmation);
    public bool AllAllowWithoutConfirmation => Targets.All(t => t.AllowsDestructiveOperationWithoutConfirmation);
}

public interface ISafeDeleteService
{
    Task<SafeDeleteTargetResult> EvaluateAsync(
        Guid targetKey,
        DependencyTargetKind targetKind,
        IUser? user,
        CancellationToken cancellationToken = default);

    Task<SafeDeleteBulkResult> EvaluateManyAsync(
        IReadOnlyList<(Guid TargetKey, DependencyTargetKind TargetKind)> targets,
        IUser? user,
        CancellationToken cancellationToken = default);

    Task<bool> TryConfirmAsync(
        Guid targetKey,
        DependencyTargetKind targetKind,
        string fingerprint,
        IUser user,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Authoritative check used by delete/recycle lifecycle handlers.
    /// Returns false when the destructive operation must be cancelled.
    /// </summary>
    Task<bool> CanProceedWithDestructionAsync(
        Guid targetKey,
        DependencyTargetKind targetKind,
        IUser? user,
        CancellationToken cancellationToken = default);
}
