using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.Configuration;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Licensing;
using UMBFY.Umbraco.ContentGuard.Policy;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentGuard.SafeDelete;

public sealed class SafeDeleteService : ISafeDeleteService
{
    private readonly ISafeDeleteImpactQuery _impactQuery;
    private readonly IContentGuardPolicyEvaluator _policyEvaluator;
    private readonly IContentGuardEffectivePolicy _effectivePolicy;
    private readonly ISafeDeleteConfirmationStore _confirmationStore;
    private readonly IOptionsMonitor<ContentGuardOptions> _options;
    private readonly ILogger<SafeDeleteService> _logger;

    public SafeDeleteService(
        ISafeDeleteImpactQuery impactQuery,
        IContentGuardPolicyEvaluator policyEvaluator,
        IContentGuardEffectivePolicy effectivePolicy,
        ISafeDeleteConfirmationStore confirmationStore,
        IOptionsMonitor<ContentGuardOptions> options,
        ILogger<SafeDeleteService> logger)
    {
        _impactQuery = impactQuery;
        _policyEvaluator = policyEvaluator;
        _effectivePolicy = effectivePolicy;
        _confirmationStore = confirmationStore;
        _options = options;
        _logger = logger;
    }

    public async Task<SafeDeleteTargetResult> EvaluateAsync(
        Guid targetKey,
        DependencyTargetKind targetKind,
        IUser? user,
        CancellationToken cancellationToken = default)
    {
        var options = _options.CurrentValue;
        if (!options.Enabled || !options.SafeDelete.Enabled)
        {
            return new SafeDeleteTargetResult
            {
                TargetKey = targetKey,
                TargetKind = targetKind,
                Decision = ContentGuardDecisionKind.Safe,
                Reason = ContentGuardReasonCode.FeatureDisabled,
                Fingerprint = "disabled",
                TargetDisplayName = null,
                VisibleDependencyTotal = 0,
                HasRestrictedDependencies = false,
                TotalDependencyCount = 0,
            };
        }

        var impact = await _impactQuery
            .GetImpactAsync(targetKey, targetKind, user, options.SafeDelete.VisibleTake, cancellationToken)
            .ConfigureAwait(false);

        // Licensing downgrades the mode, it never refuses the operation.
        var effectiveMode = await _effectivePolicy
            .GetSafeDeleteModeAsync(options.SafeDelete.Policy, cancellationToken)
            .ConfigureAwait(false);

        var decision = _policyEvaluator.EvaluateSafeDelete(
            effectiveMode,
            impact.TotalDependencyCount,
            impact.IndexTrust);

        var reason = MapReason(decision, impact);

        return new SafeDeleteTargetResult
        {
            TargetKey = targetKey,
            TargetKind = targetKind,
            Decision = decision,
            Reason = reason,
            Fingerprint = impact.Fingerprint,
            TargetDisplayName = impact.TargetDisplayName,
            VisibleDependencyTotal = impact.VisibleDependencyTotal,
            HasRestrictedDependencies = impact.HasRestrictedDependencies,
            VisibleItems = impact.VisibleItems,
            TotalDependencyCount = impact.TotalDependencyCount,
        };
    }

    public async Task<SafeDeleteBulkResult> EvaluateManyAsync(
        IReadOnlyList<(Guid TargetKey, DependencyTargetKind TargetKind)> targets,
        IUser? user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(targets);
        var results = new List<SafeDeleteTargetResult>(targets.Count);
        foreach (var (key, kind) in targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            results.Add(await EvaluateAsync(key, kind, user, cancellationToken).ConfigureAwait(false));
        }

        return new SafeDeleteBulkResult { Targets = results };
    }

    public async Task<bool> TryConfirmAsync(
        Guid targetKey,
        DependencyTargetKind targetKind,
        string fingerprint,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentException.ThrowIfNullOrWhiteSpace(fingerprint);

        var options = _options.CurrentValue;
        if (!options.Enabled || !options.SafeDelete.Enabled)
            return true;

        var effectiveMode = await _effectivePolicy
            .GetSafeDeleteModeAsync(options.SafeDelete.Policy, cancellationToken)
            .ConfigureAwait(false);

        if (effectiveMode != SafeDeletePolicyMode.RequireConfirmation)
            return false;

        var current = await EvaluateAsync(targetKey, targetKind, user, cancellationToken).ConfigureAwait(false);
        if (current.Decision is ContentGuardDecisionKind.Safe or ContentGuardDecisionKind.Warning)
            return true;

        if (current.Decision is ContentGuardDecisionKind.Blocked or ContentGuardDecisionKind.Indeterminate)
            return false;

        if (!string.Equals(current.Fingerprint, fingerprint, StringComparison.Ordinal))
        {
            _logger.LogInformation(
                "Safe Delete confirmation rejected for {TargetKey}: fingerprint mismatch (stale dependency state).",
                targetKey);
            return false;
        }

        _confirmationStore.Register(user.Key, targetKey, current.Fingerprint);
        return true;
    }

    public async Task<bool> CanProceedWithDestructionAsync(
        Guid targetKey,
        DependencyTargetKind targetKind,
        IUser? user,
        CancellationToken cancellationToken = default)
    {
        var options = _options.CurrentValue;
        if (!options.Enabled || !options.SafeDelete.Enabled)
            return true;

        var evaluation = await EvaluateAsync(targetKey, targetKind, user, cancellationToken).ConfigureAwait(false);

        if (evaluation.AllowsDestructiveOperationWithoutConfirmation)
            return true;

        if (evaluation.MustBlock)
        {
            _logger.LogWarning(
                "Safe Delete blocked destruction of {TargetKey} ({Kind}). Reason={Reason}.",
                targetKey,
                targetKind,
                evaluation.Reason);
            return false;
        }

        // RequiresConfirmation
        if (user is null)
        {
            _logger.LogWarning(
                "Safe Delete cancelled destruction of {TargetKey}: confirmation required but no backoffice user is present.",
                targetKey);
            return false;
        }

        if (_confirmationStore.TryConsume(user.Key, targetKey, evaluation.Fingerprint))
            return true;

        _logger.LogWarning(
            "Safe Delete cancelled destruction of {TargetKey}: missing or stale confirmation (reason={Reason}).",
            targetKey,
            ContentGuardReasonCode.ConfirmationInvalidOrStale);
        return false;
    }

    private static ContentGuardReasonCode MapReason(ContentGuardDecisionKind decision, SafeDeleteImpact impact) =>
        decision switch
        {
            ContentGuardDecisionKind.Safe => ContentGuardReasonCode.NoDependencies,
            ContentGuardDecisionKind.Warning => ContentGuardReasonCode.DependenciesFound,
            ContentGuardDecisionKind.RequiresConfirmation => ContentGuardReasonCode.ConfirmationRequired,
            ContentGuardDecisionKind.Blocked => ContentGuardReasonCode.DependenciesFound,
            ContentGuardDecisionKind.Indeterminate when impact.IndexTrust == ContentGuardIndexTrust.Failed
                => ContentGuardReasonCode.IndexLookupFailed,
            ContentGuardDecisionKind.Indeterminate => ContentGuardReasonCode.IndexUnhealthy,
            _ => ContentGuardReasonCode.None,
        };
}
