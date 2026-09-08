using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.Configuration;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Findings;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentGuard.ContentHealth;

/// <summary>
/// Authorization-aware Content Health read model over the CG-02 index and CG-05 findings.
/// Does not scan Umbraco content repositories and does not invoke lifecycle policy enforcement.
/// </summary>
public sealed class ContentHealthService : IContentHealthService
{
    private readonly IDependencyIndex _index;
    private readonly IDependencyTargetStateResolver _targetResolver;
    private readonly IDependencyFindingEvaluator _findingEvaluator;
    private readonly IDependencyLanguageFallbackMap _languageFallbackMap;
    private readonly IWhereUsedSourceResolver _sourceResolver;
    private readonly IWhereUsedAuthorizationService _authorization;
    private readonly IContentGuardIndexAdminAccess _adminAccess;
    private readonly IOptionsMonitor<ContentGuardOptions> _options;
    private readonly ILogger<ContentHealthService> _logger;

    public ContentHealthService(
        IDependencyIndex index,
        IDependencyTargetStateResolver targetResolver,
        IDependencyFindingEvaluator findingEvaluator,
        IDependencyLanguageFallbackMap languageFallbackMap,
        IWhereUsedSourceResolver sourceResolver,
        IWhereUsedAuthorizationService authorization,
        IContentGuardIndexAdminAccess adminAccess,
        IOptionsMonitor<ContentGuardOptions> options,
        ILogger<ContentHealthService> logger)
    {
        _index = index;
        _targetResolver = targetResolver;
        _findingEvaluator = findingEvaluator;
        _languageFallbackMap = languageFallbackMap;
        _sourceResolver = sourceResolver;
        _authorization = authorization;
        _adminAccess = adminAccess;
        _options = options;
        _logger = logger;
    }

    public async Task<ContentHealthResult> QueryAsync(
        ContentHealthQueryOptions options,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(user);

        try
        {
            var diagnostics = await _index.GetDiagnosticsAsync(cancellationToken).ConfigureAwait(false);
            var indexStatus = MapIndexStatus(diagnostics);
            var canRebuild = _adminAccess.CanRebuildIndex(user);
            if (indexStatus != ContentHealthIndexStatus.Healthy)
            {
                return Indeterminate(indexStatus, diagnostics, options, canRebuild);
            }

            var edges = await LoadAllEdgesAsync(cancellationToken).ConfigureAwait(false);
            var targetKeys = edges.Select(e => e.TargetKey).Where(k => k != Guid.Empty).Distinct().ToList();
            var targetMeta = await _targetResolver
                .ResolveTargetsAsync(targetKeys, cancellationToken)
                .ConfigureAwait(false);

            IReadOnlyDictionary<string, string?>? fallbackMap = null;
            if (_options.CurrentValue.MultilingualValidation.Enabled)
            {
                fallbackMap = await _languageFallbackMap
                    .GetFallbackMapAsync(cancellationToken)
                    .ConfigureAwait(false);
            }

            var findings = new List<ContentGuardFinding>();
            foreach (var group in edges.GroupBy(e => e.SourceKey))
            {
                cancellationToken.ThrowIfCancellationRequested();
                findings.AddRange(
                    _findingEvaluator.EvaluateOutboundEdges(
                        group.Key,
                        group.ToList(),
                        targetMeta,
                        culturesInScope: null,
                        fallbackMap));
            }

            var sourceKeys = findings.Select(f => f.SourceKey).Distinct().ToList();
            var sourceMeta = await _sourceResolver
                .ResolveAsync(sourceKeys, cancellationToken)
                .ConfigureAwait(false);

            var projected = new List<ContentHealthItem>();
            var hasRestrictedElsewhere = false;
            var browseCache = new Dictionary<(Guid Key, WhereUsedSourceKind Kind), bool>();

            foreach (var finding in findings)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!sourceMeta.TryGetValue(finding.SourceKey, out var source)
                    || source.State == WhereUsedSourceState.Missing)
                {
                    // Sources the user cannot resolve are omitted (no existence leak).
                    hasRestrictedElsewhere = true;
                    continue;
                }

                var canBrowseSource = await CanBrowseCachedAsync(
                        browseCache,
                        user,
                        finding.SourceKey,
                        source.Kind,
                        cancellationToken)
                    .ConfigureAwait(false);
                if (!canBrowseSource)
                {
                    hasRestrictedElsewhere = true;
                    continue;
                }

                var canBrowseTarget = false;
                string? targetName = null;
                Guid? disclosedTargetKey = null;

                if (finding.TargetState == WhereUsedSourceState.Missing
                    || finding.Code == ContentGuardFindingCode.UnresolvableDependency)
                {
                    // Missing/unresolvable targets disclose no identity.
                    disclosedTargetKey = null;
                    targetName = null;
                    canBrowseTarget = false;
                }
                else if (finding.TargetSourceKind is not null)
                {
                    canBrowseTarget = await CanBrowseCachedAsync(
                            browseCache,
                            user,
                            finding.TargetKey,
                            finding.TargetSourceKind.Value,
                            cancellationToken)
                        .ConfigureAwait(false);
                    if (canBrowseTarget)
                    {
                        disclosedTargetKey = finding.TargetKey;
                        targetName = targetMeta.TryGetValue(finding.TargetKey, out var t) ? t.Name : null;
                    }
                }

                var hasRestrictedFinding = !canBrowseTarget
                    && finding.TargetState != WhereUsedSourceState.Missing
                    && finding.Code != ContentGuardFindingCode.UnresolvableDependency;

                projected.Add(new ContentHealthItem
                {
                    SourceKey = finding.SourceKey,
                    SourceKind = source.Kind,
                    SourceName = source.Name,
                    SourceContentTypeAlias = source.ContentTypeAlias,
                    SourceState = source.State,
                    PropertyAlias = finding.PropertyAlias,
                    PropertyName = source.PropertyNamesByAlias.TryGetValue(finding.PropertyAlias, out var pn)
                        ? pn
                        : finding.PropertyName,
                    DependencyPath = finding.DependencyPath,
                    DependencyPathDisplay = finding.DependencyPathDisplay,
                    Culture = finding.Culture,
                    Segment = finding.Segment,
                    FindingCode = finding.Code,
                    Severity = finding.Severity,
                    TargetKind = finding.TargetKind,
                    TargetState = finding.TargetState,
                    TargetName = targetName,
                    TargetKey = disclosedTargetKey,
                    EffectiveCulture = canBrowseTarget ? finding.EffectiveCulture : null,
                    CanNavigateSource = source.State is WhereUsedSourceState.Published
                        or WhereUsedSourceState.Draft
                        or WhereUsedSourceState.Trashed,
                    CanNavigateTarget = canBrowseTarget
                        && finding.TargetState is WhereUsedSourceState.Published
                            or WhereUsedSourceState.Draft
                            or WhereUsedSourceState.Trashed
                        && disclosedTargetKey is not null,
                    HasRestrictedFinding = hasRestrictedFinding,
                });
            }

            var filtered = ApplyFilters(projected, options).ToList();
            var ordered = Order(filtered).ToList();
            var summary = BuildSummary(ordered, hasRestrictedElsewhere || ordered.Any(i => i.HasRestrictedFinding));
            var page = ordered.Skip(options.Skip).Take(options.Take).ToList();

            var status = ordered.Count > 0
                ? ContentHealthStatus.IssuesFound
                : summary.HasRestrictedFindings
                    ? ContentHealthStatus.RestrictedOnly
                    : ContentHealthStatus.Healthy;

            return new ContentHealthResult
            {
                Status = status,
                IndexStatus = ContentHealthIndexStatus.Healthy,
                LastSuccessfulIndexUtc = diagnostics.LastSuccessfulIndexUtc,
                LastRebuildCompletedUtc = diagnostics.LastRebuildCompletedUtc,
                EdgeCount = diagnostics.EdgeCount,
                SourceCount = diagnostics.SourceCount,
                LastErrorSummary = ContentGuardIndexErrorSummaries.ToSafeSummary(diagnostics.LastError),
                CanRebuildIndex = _adminAccess.CanRebuildIndex(user),
                RebuildRequired = false,
                RebuildStartedUtc = diagnostics.RebuildStartedUtc,
                RebuildProcessedSources = diagnostics.RebuildProcessedSources,
                RebuildTotalSources = diagnostics.RebuildTotalSources,
                RebuildLastProgressUtc = diagnostics.RebuildLastProgressUtc,
                Summary = summary,
                Items = page,
                VisibleTotal = ordered.Count,
                Skip = options.Skip,
                Take = options.Take,
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Content Health query failed.");
            return Indeterminate(
                ContentHealthIndexStatus.Unavailable,
                diagnostics: null,
                options,
                canRebuild: _adminAccess.CanRebuildIndex(user));
        }
    }

    private async Task<List<IndexedDependencyEdge>> LoadAllEdgesAsync(CancellationToken cancellationToken)
    {
        var edges = new List<IndexedDependencyEdge>();
        var skip = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = await _index
                .GetAllEdgesPagedAsync(skip, ContentGuardIndexConstants.EdgePageBatchSize, cancellationToken)
                .ConfigureAwait(false);
            edges.AddRange(page.Items);
            if (page.Items.Count < ContentGuardIndexConstants.EdgePageBatchSize)
                break;
            skip += ContentGuardIndexConstants.EdgePageBatchSize;
        }

        return edges;
    }

    private async Task<bool> CanBrowseCachedAsync(
        Dictionary<(Guid Key, WhereUsedSourceKind Kind), bool> cache,
        IUser user,
        Guid key,
        WhereUsedSourceKind kind,
        CancellationToken cancellationToken)
    {
        var cacheKey = (key, kind);
        if (cache.TryGetValue(cacheKey, out var cached))
            return cached;

        var allowed = await _authorization
            .CanBrowseSourceAsync(user, key, kind, cancellationToken)
            .ConfigureAwait(false);
        cache[cacheKey] = allowed;
        return allowed;
    }

    private static IEnumerable<ContentHealthItem> ApplyFilters(
        IEnumerable<ContentHealthItem> items,
        ContentHealthQueryOptions options)
    {
        IEnumerable<ContentHealthItem> q = items;
        if (options.FindingCode is not null)
            q = q.Where(i => i.FindingCode == options.FindingCode);
        if (options.Severity is not null)
            q = q.Where(i => i.Severity == options.Severity);
        if (options.SourceKind is not null)
            q = q.Where(i => i.SourceKind == options.SourceKind);
        if (options.Culture is not null)
            q = q.Where(i => string.Equals(i.Culture, options.Culture, StringComparison.OrdinalIgnoreCase));
        if (options.SourceState is not null)
            q = q.Where(i => i.SourceState == options.SourceState);
        if (options.TargetState is not null)
            q = q.Where(i => i.TargetState == options.TargetState);
        return q;
    }

    private static IOrderedEnumerable<ContentHealthItem> Order(IEnumerable<ContentHealthItem> items) =>
        items
            .OrderByDescending(i => i.Severity)
            .ThenBy(i => i.FindingCode)
            .ThenBy(i => i.SourceName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.Culture ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.PropertyAlias, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.SourceKey);

    private static ContentHealthSummary BuildSummary(
        IReadOnlyList<ContentHealthItem> visible,
        bool hasRestrictedFindings) =>
        new()
        {
            VisibleIssueCount = visible.Count,
            MissingTargetCount = visible.Count(i => i.FindingCode == ContentGuardFindingCode.MissingTarget),
            TrashedTargetCount = visible.Count(i => i.FindingCode == ContentGuardFindingCode.TrashedTarget),
            UnpublishedTargetCount = visible.Count(i => i.FindingCode == ContentGuardFindingCode.UnpublishedTarget),
            UnavailableMediaCount = visible.Count(i => i.FindingCode == ContentGuardFindingCode.UnavailableMedia),
            UnresolvableDependencyCount = visible.Count(i => i.FindingCode == ContentGuardFindingCode.UnresolvableDependency),
            TargetCultureMissingCount = visible.Count(i => i.FindingCode == ContentGuardFindingCode.TargetCultureMissing),
            TargetCultureUnpublishedCount = visible.Count(i => i.FindingCode == ContentGuardFindingCode.TargetCultureUnpublished),
            CultureFallbackUnavailableCount = visible.Count(i => i.FindingCode == ContentGuardFindingCode.CultureFallbackUnavailable),
            HasRestrictedFindings = hasRestrictedFindings,
        };

    private static ContentHealthIndexStatus MapIndexStatus(DependencyIndexDiagnostics diagnostics)
    {
        if (diagnostics.IsRebuilding)
            return ContentHealthIndexStatus.Rebuilding;
        if (!diagnostics.IsHealthy)
            return ContentHealthIndexStatus.Unhealthy;
        return ContentHealthIndexStatus.Healthy;
    }

    private static ContentHealthResult Indeterminate(
        ContentHealthIndexStatus indexStatus,
        DependencyIndexDiagnostics? diagnostics,
        ContentHealthQueryOptions options,
        bool canRebuild) =>
        new()
        {
            Status = ContentHealthStatus.Indeterminate,
            IndexStatus = indexStatus,
            LastSuccessfulIndexUtc = diagnostics?.LastSuccessfulIndexUtc,
            LastRebuildCompletedUtc = diagnostics?.LastRebuildCompletedUtc,
            EdgeCount = diagnostics?.EdgeCount ?? 0,
            SourceCount = diagnostics?.SourceCount ?? 0,
            LastErrorSummary = ContentGuardIndexErrorSummaries.ToSafeSummary(diagnostics?.LastError),
            CanRebuildIndex = canRebuild,
            RebuildRequired = indexStatus is ContentHealthIndexStatus.Unhealthy
                or ContentHealthIndexStatus.Unavailable,
            RebuildStartedUtc = diagnostics?.RebuildStartedUtc,
            RebuildProcessedSources = diagnostics?.RebuildProcessedSources,
            RebuildTotalSources = diagnostics?.RebuildTotalSources,
            RebuildLastProgressUtc = diagnostics?.RebuildLastProgressUtc,
            Summary = new ContentHealthSummary
            {
                VisibleIssueCount = 0,
                MissingTargetCount = 0,
                TrashedTargetCount = 0,
                UnpublishedTargetCount = 0,
                UnavailableMediaCount = 0,
                UnresolvableDependencyCount = 0,
                TargetCultureMissingCount = 0,
                TargetCultureUnpublishedCount = 0,
                CultureFallbackUnavailableCount = 0,
                HasRestrictedFindings = false,
            },
            Items = [],
            VisibleTotal = 0,
            Skip = options.Skip,
            Take = options.Take,
        };
}
