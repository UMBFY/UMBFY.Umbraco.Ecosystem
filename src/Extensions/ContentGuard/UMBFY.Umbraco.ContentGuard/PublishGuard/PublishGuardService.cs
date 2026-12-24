using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.Configuration;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Findings;
using UMBFY.Umbraco.ContentGuard.Licensing;
using UMBFY.Umbraco.ContentGuard.Policy;
using UMBFY.Umbraco.ContentGuard.SafeDelete;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentGuard.PublishGuard;

public sealed class PublishGuardFindingView
{
    public required ContentGuardFindingCode Code { get; init; }
    public required ContentGuardFindingSeverity Severity { get; init; }
    public required Guid TargetKey { get; init; }
    public required string TargetKind { get; init; }
    public string? TargetName { get; init; }
    public required string PropertyAlias { get; init; }
    public string? PropertyName { get; init; }
    public required string DependencyPath { get; init; }
    public required string DependencyPathDisplay { get; init; }
    public required string DependencyType { get; init; }
    public string? Culture { get; init; }
    public string? Segment { get; init; }
    public string? TargetState { get; init; }
    public string? EffectiveCulture { get; init; }
    public required bool CanNavigate { get; init; }
}

public sealed class PublishGuardTargetResult
{
    public required Guid SourceKey { get; init; }
    public required ContentGuardDecisionKind Decision { get; init; }
    public required ContentGuardReasonCode Reason { get; init; }
    public required string Fingerprint { get; init; }
    public required string Context { get; init; }
    public required int VisibleFindingTotal { get; init; }
    public required bool HasRestrictedFindings { get; init; }
    public IReadOnlyList<PublishGuardFindingView> VisibleFindings { get; init; } = [];

    /// <summary>Internal count including restricted findings — never mapped to API DTOs.</summary>
    public int TotalFindingCount { get; init; }

    public bool AllowsPublishWithoutConfirmation =>
        Decision is ContentGuardDecisionKind.Safe or ContentGuardDecisionKind.Warning;

    public bool RequiresValidConfirmation =>
        Decision is ContentGuardDecisionKind.RequiresConfirmation;

    public bool MustBlock =>
        Decision is ContentGuardDecisionKind.Blocked or ContentGuardDecisionKind.Indeterminate;
}

public sealed class PublishGuardBulkResult
{
    public IReadOnlyList<PublishGuardTargetResult> Targets { get; init; } = [];
    public bool AnyMustBlock => Targets.Any(t => t.MustBlock);
    public bool AnyRequiresConfirmation => Targets.Any(t => t.RequiresValidConfirmation);
    public bool AllAllowWithoutConfirmation => Targets.All(t => t.AllowsPublishWithoutConfirmation);
}

public interface IPublishGuardService
{
    Task<PublishGuardTargetResult> EvaluateAsync(
        Guid sourceKey,
        IReadOnlyCollection<string>? culturesInScope,
        IUser? user,
        CancellationToken cancellationToken = default);

    Task<PublishGuardBulkResult> EvaluateManyAsync(
        IReadOnlyList<(Guid SourceKey, IReadOnlyCollection<string>? Cultures)> sources,
        IUser? user,
        CancellationToken cancellationToken = default);

    Task<bool> TryConfirmAsync(
        Guid sourceKey,
        string fingerprint,
        string context,
        IUser user,
        IReadOnlyCollection<string>? culturesInScope,
        CancellationToken cancellationToken = default);

    Task<bool> CanProceedWithPublishAsync(
        Guid sourceKey,
        IReadOnlyCollection<string>? culturesInScope,
        IUser? user,
        CancellationToken cancellationToken = default);
}

public sealed class PublishGuardService : IPublishGuardService
{
    private readonly IDependencyIndex _index;
    private readonly IDependencyTargetStateResolver _targetResolver;
    private readonly IDependencyFindingEvaluator _findingEvaluator;
    private readonly IDependencyLanguageFallbackMap _languageFallbackMap;
    private readonly IWhereUsedAuthorizationService _authorization;
    private readonly IContentGuardPolicyEvaluator _policyEvaluator;
    private readonly ISafeDeleteConfirmationStore _confirmationStore;
    private readonly IOptionsMonitor<ContentGuardOptions> _options;
    private readonly IContentGuardEffectivePolicy _effectivePolicy;
    private readonly IContentGuardIndexBootstrap? _indexBootstrap;
    private readonly ILogger<PublishGuardService> _logger;

    private static readonly TimeSpan IndexInitializationPollInterval = TimeSpan.FromMilliseconds(500);

    public PublishGuardService(
        IDependencyIndex index,
        IDependencyTargetStateResolver targetResolver,
        IDependencyFindingEvaluator findingEvaluator,
        IDependencyLanguageFallbackMap languageFallbackMap,
        IWhereUsedAuthorizationService authorization,
        IContentGuardPolicyEvaluator policyEvaluator,
        ISafeDeleteConfirmationStore confirmationStore,
        IOptionsMonitor<ContentGuardOptions> options,
        IContentGuardEffectivePolicy effectivePolicy,
        ILogger<PublishGuardService> logger,
        IContentGuardIndexBootstrap? indexBootstrap = null)
    {
        _index = index;
        _targetResolver = targetResolver;
        _findingEvaluator = findingEvaluator;
        _languageFallbackMap = languageFallbackMap;
        _authorization = authorization;
        _policyEvaluator = policyEvaluator;
        _confirmationStore = confirmationStore;
        _options = options;
        _effectivePolicy = effectivePolicy;
        _logger = logger;
        _indexBootstrap = indexBootstrap;
    }

    public async Task<PublishGuardTargetResult> EvaluateAsync(
        Guid sourceKey,
        IReadOnlyCollection<string>? culturesInScope,
        IUser? user,
        CancellationToken cancellationToken = default)
    {
        var options = _options.CurrentValue;
        var context = FormatContext(culturesInScope);

        // Unlicensed, Publish Guard stands down rather than producing a verdict it
        // is not entitled to. Publishing is never refused to enforce a licence.
        var publishGuardEnabled = await _effectivePolicy
            .IsPublishGuardEnabledAsync(options.Enabled && options.PublishGuard.Enabled, cancellationToken)
            .ConfigureAwait(false);
        if (!publishGuardEnabled)
        {
            return DisabledResult(sourceKey, context);
        }

        try
        {
            var diagnostics = await ReadDiagnosticsAfterInitializationAsync(options.PublishGuard, cancellationToken)
                .ConfigureAwait(false);
            var trust = diagnostics.IsHealthy
                ? ContentGuardIndexTrust.Trusted
                : ContentGuardIndexTrust.Unhealthy;

            if (trust != ContentGuardIndexTrust.Trusted)
            {
                return new PublishGuardTargetResult
                {
                    SourceKey = sourceKey,
                    Decision = ContentGuardDecisionKind.Indeterminate,
                    Reason = ContentGuardReasonCode.IndexUnhealthy,
                    Fingerprint = "unhealthy",
                    Context = context,
                    VisibleFindingTotal = 0,
                    HasRestrictedFindings = false,
                    TotalFindingCount = 0,
                };
            }

            var edges = await _index.GetDependenciesFromAsync(sourceKey, cancellationToken).ConfigureAwait(false);
            var cultureSet = culturesInScope is null
                ? null
                : culturesInScope.Where(c => !string.IsNullOrWhiteSpace(c)).ToHashSet(StringComparer.OrdinalIgnoreCase);

            var targetKeys = edges.Select(e => e.TargetKey).Distinct().ToList();
            var metadata = await _targetResolver.ResolveTargetsAsync(targetKeys, cancellationToken).ConfigureAwait(false);
            IReadOnlyDictionary<string, string?>? fallbackMap = null;
            var multilingualEnabled = await _effectivePolicy
                .IsMultilingualValidationEnabledAsync(options.MultilingualValidation.Enabled, cancellationToken)
                .ConfigureAwait(false);
            if (multilingualEnabled)
            {
                fallbackMap = await _languageFallbackMap
                    .GetFallbackMapAsync(cancellationToken)
                    .ConfigureAwait(false);
            }

            var rawFindings = _findingEvaluator.EvaluateOutboundEdges(
                sourceKey,
                edges,
                metadata,
                cultureSet,
                fallbackMap);

            var visible = new List<PublishGuardFindingView>();
            var restricted = 0;
            foreach (var finding in rawFindings)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var canBrowse = false;
                string? name = null;
                if (user is not null
                    && finding.TargetState != WhereUsedSourceState.Missing
                    && finding.TargetSourceKind is not null)
                {
                    canBrowse = await _authorization
                        .CanBrowseSourceAsync(user, finding.TargetKey, finding.TargetSourceKind.Value, cancellationToken)
                        .ConfigureAwait(false);
                    if (canBrowse)
                        name = metadata.TryGetValue(finding.TargetKey, out var meta) ? meta.Name : null;
                }
                else if (finding.TargetState == WhereUsedSourceState.Missing)
                {
                    // Missing targets have no CMS identity to leak.
                    canBrowse = true;
                    name = string.Empty;
                }

                if (!canBrowse)
                {
                    restricted++;
                    continue;
                }

                visible.Add(new PublishGuardFindingView
                {
                    Code = finding.Code,
                    Severity = finding.Severity,
                    TargetKey = finding.TargetState == WhereUsedSourceState.Missing ? Guid.Empty : finding.TargetKey,
                    TargetKind = finding.TargetKind == DependencyTargetKind.Media ? "media" : "content",
                    TargetName = name,
                    PropertyAlias = finding.PropertyAlias,
                    PropertyName = finding.PropertyName,
                    DependencyPath = finding.DependencyPath,
                    DependencyPathDisplay = finding.DependencyPathDisplay,
                    DependencyType = finding.DependencyType.ToString(),
                    Culture = finding.Culture,
                    Segment = finding.Segment,
                    TargetState = finding.TargetState?.ToString(),
                    EffectiveCulture = canBrowse ? finding.EffectiveCulture : null,
                    CanNavigate = canBrowse
                        && finding.TargetState is WhereUsedSourceState.Published
                            or WhereUsedSourceState.Draft
                            or WhereUsedSourceState.Trashed
                        && !string.IsNullOrEmpty(name)
                        && finding.TargetKey != Guid.Empty,
                });
            }

            // For missing targets we zeroed the key in the visible DTO when disclosed as empty name —
            // restore navigable key for non-missing. Already handled above.

            var fingerprint = ComputeFingerprint(rawFindings);
            var decision = _policyEvaluator.EvaluateFindings(
                options.PublishGuard.Policy,
                rawFindings.Count,
                trust);

            return new PublishGuardTargetResult
            {
                SourceKey = sourceKey,
                Decision = decision,
                Reason = MapReason(decision),
                Fingerprint = fingerprint,
                Context = context,
                VisibleFindingTotal = visible.Count,
                HasRestrictedFindings = restricted > 0,
                VisibleFindings = visible.Take(options.PublishGuard.VisibleTake).ToList(),
                TotalFindingCount = rawFindings.Count,
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Publish Guard evaluation failed for {SourceKey}.", sourceKey);
            return new PublishGuardTargetResult
            {
                SourceKey = sourceKey,
                Decision = ContentGuardDecisionKind.Indeterminate,
                Reason = ContentGuardReasonCode.IndexLookupFailed,
                Fingerprint = "failed",
                Context = context,
                VisibleFindingTotal = 0,
                HasRestrictedFindings = false,
                TotalFindingCount = 0,
            };
        }
    }

    public async Task<PublishGuardBulkResult> EvaluateManyAsync(
        IReadOnlyList<(Guid SourceKey, IReadOnlyCollection<string>? Cultures)> sources,
        IUser? user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var results = new List<PublishGuardTargetResult>(sources.Count);
        foreach (var (key, cultures) in sources)
        {
            cancellationToken.ThrowIfCancellationRequested();
            results.Add(await EvaluateAsync(key, cultures, user, cancellationToken).ConfigureAwait(false));
        }

        return new PublishGuardBulkResult { Targets = results };
    }

    public async Task<bool> TryConfirmAsync(
        Guid sourceKey,
        string fingerprint,
        string context,
        IUser user,
        IReadOnlyCollection<string>? culturesInScope,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentException.ThrowIfNullOrWhiteSpace(fingerprint);

        var options = _options.CurrentValue;
        var publishGuardEnabled = await _effectivePolicy
            .IsPublishGuardEnabledAsync(options.Enabled && options.PublishGuard.Enabled, cancellationToken)
            .ConfigureAwait(false);
        if (!publishGuardEnabled)
            return true;

        if (options.PublishGuard.Policy != SafeDeletePolicyMode.RequireConfirmation)
            return false;

        var current = await EvaluateAsync(sourceKey, culturesInScope, user, cancellationToken).ConfigureAwait(false);
        if (current.AllowsPublishWithoutConfirmation)
            return true;
        if (current.MustBlock)
            return false;

        var expectedContext = FormatContext(culturesInScope);
        if (!string.Equals(current.Fingerprint, fingerprint, StringComparison.Ordinal)
            || !string.Equals(current.Context, context, StringComparison.Ordinal)
            || !string.Equals(current.Context, expectedContext, StringComparison.Ordinal))
        {
            _logger.LogInformation(
                "Publish Guard confirmation rejected for {SourceKey}: stale fingerprint/context.",
                sourceKey);
            return false;
        }

        _confirmationStore.Register(
            user.Key,
            sourceKey,
            current.Fingerprint,
            operation: ContentGuardOperation.Publish,
            context: current.Context);
        return true;
    }

    public async Task<bool> CanProceedWithPublishAsync(
        Guid sourceKey,
        IReadOnlyCollection<string>? culturesInScope,
        IUser? user,
        CancellationToken cancellationToken = default)
    {
        var options = _options.CurrentValue;
        var publishGuardEnabled = await _effectivePolicy
            .IsPublishGuardEnabledAsync(options.Enabled && options.PublishGuard.Enabled, cancellationToken)
            .ConfigureAwait(false);
        if (!publishGuardEnabled)
            return true;

        var evaluation = await EvaluateAsync(sourceKey, culturesInScope, user, cancellationToken).ConfigureAwait(false);
        if (evaluation.AllowsPublishWithoutConfirmation)
            return true;
        if (evaluation.MustBlock)
        {
            _logger.LogWarning(
                "Publish Guard blocked publish of {SourceKey}. Reason={Reason}.",
                sourceKey,
                evaluation.Reason);
            return false;
        }

        if (user is null)
        {
            _logger.LogWarning(
                "Publish Guard cancelled publish of {SourceKey}: confirmation required but no backoffice user present.",
                sourceKey);
            return false;
        }

        if (_confirmationStore.TryConsume(
                user.Key,
                sourceKey,
                evaluation.Fingerprint,
                ContentGuardOperation.Publish,
                evaluation.Context))
        {
            return true;
        }

        _logger.LogWarning(
            "Publish Guard cancelled publish of {SourceKey}: missing or stale confirmation.",
            sourceKey);
        return false;
    }

    /// <summary>
    /// Reads index diagnostics, first giving an index that has never been built the chance to finish its first
    /// build. On a fresh install the bootstrap rebuild is scheduled in the background once the host reaches
    /// RuntimeLevel.Run, so a publish arriving before it ran would meet an index that has never been built and be
    /// refused as IndexUnhealthy with nothing an editor could do about it. This is an ordering fix, not a bypass:
    /// a recorded index error, a rebuild that does not finish in time, or a policy verdict on real dependency data
    /// all still refuse the publish.
    /// </summary>
    private async Task<DependencyIndexDiagnostics> ReadDiagnosticsAfterInitializationAsync(
        PublishGuardOptions publishGuard,
        CancellationToken cancellationToken)
    {
        var diagnostics = await _index.GetDiagnosticsAsync(cancellationToken).ConfigureAwait(false);
        if (diagnostics.IsHealthy || publishGuard.IndexInitializationWaitSeconds <= 0)
            return diagnostics;

        // Only "never built" is an ordering problem. An index that has completed a rebuild before, or that
        // recorded an error, has given a real answer and is left exactly as it is.
        if (diagnostics.LastRebuildCompletedUtc is not null || !string.IsNullOrEmpty(diagnostics.LastError))
            return diagnostics;

        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(publishGuard.IndexInitializationWaitSeconds);

        if (!diagnostics.IsRebuilding && _indexBootstrap is not null)
        {
            _logger.LogInformation(
                "Publish Guard found a dependency index that has never been built; running the bootstrap before deciding.");
            try
            {
                await _indexBootstrap.RunAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Publish Guard could not initialise the dependency index; the guard stays closed.");
                return diagnostics;
            }

            diagnostics = await _index.GetDiagnosticsAsync(cancellationToken).ConfigureAwait(false);
        }

        // A bootstrap started elsewhere (host startup, or another request) is already doing this work: wait for it
        // rather than start a second rebuild.
        while (!diagnostics.IsHealthy && diagnostics.IsRebuilding && DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(IndexInitializationPollInterval, cancellationToken).ConfigureAwait(false);
            diagnostics = await _index.GetDiagnosticsAsync(cancellationToken).ConfigureAwait(false);
        }

        if (!diagnostics.IsHealthy)
        {
            _logger.LogWarning(
                "Publish Guard waited {Seconds}s for the dependency index to finish its first build and it is still not ready (rebuilding={Rebuilding}, error='{Error}').",
                publishGuard.IndexInitializationWaitSeconds,
                diagnostics.IsRebuilding,
                diagnostics.LastError);
        }

        return diagnostics;
    }

    internal static string ComputeFingerprint(IReadOnlyList<ContentGuardFinding> findings)
    {
        if (findings.Count == 0)
            return "empty";

        var payload = string.Join(
            '|',
            findings
                .Select(f => $"{f.EdgeKey}:{f.Code}:{f.TargetState}:{f.Culture}:{f.Segment}:{f.EffectiveCulture}")
                .OrderBy(s => s, StringComparer.Ordinal));
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    internal static string FormatContext(IReadOnlyCollection<string>? cultures)
    {
        if (cultures is null || cultures.Count == 0)
            return "*";
        return string.Join(',', cultures.Where(c => !string.IsNullOrWhiteSpace(c)).OrderBy(c => c, StringComparer.OrdinalIgnoreCase));
    }

    private static PublishGuardTargetResult DisabledResult(Guid sourceKey, string context) =>
        new()
        {
            SourceKey = sourceKey,
            Decision = ContentGuardDecisionKind.Safe,
            Reason = ContentGuardReasonCode.FeatureDisabled,
            Fingerprint = "disabled",
            Context = context,
            VisibleFindingTotal = 0,
            HasRestrictedFindings = false,
            TotalFindingCount = 0,
        };

    private static ContentGuardReasonCode MapReason(ContentGuardDecisionKind decision) =>
        decision switch
        {
            ContentGuardDecisionKind.Safe => ContentGuardReasonCode.NoDependencies,
            ContentGuardDecisionKind.Warning => ContentGuardReasonCode.DependenciesFound,
            ContentGuardDecisionKind.RequiresConfirmation => ContentGuardReasonCode.ConfirmationRequired,
            ContentGuardDecisionKind.Blocked => ContentGuardReasonCode.DependenciesFound,
            ContentGuardDecisionKind.Indeterminate => ContentGuardReasonCode.IndexUnhealthy,
            _ => ContentGuardReasonCode.None,
        };
}
