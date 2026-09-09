using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.Configuration;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Findings;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentGuard.Impact;

/// <summary>
/// Authorization-aware Dependency Intelligence over the CG-02 index.
/// Bounded traversal (max depth 2); no content-tree scans.
/// </summary>
public sealed class DependencyImpactService : IDependencyImpactService
{
    private readonly IDependencyIndex _index;
    private readonly IDependencyTargetStateResolver _targetResolver;
    private readonly IDependencyFindingEvaluator _findingEvaluator;
    private readonly IDependencyLanguageFallbackMap _languageFallbackMap;
    private readonly IWhereUsedSourceResolver _sourceResolver;
    private readonly IWhereUsedAuthorizationService _authorization;
    private readonly IDependencyImpactRiskClassifier _riskClassifier;
    private readonly IOptionsMonitor<ContentGuardOptions> _options;
    private readonly ILogger<DependencyImpactService> _logger;

    public DependencyImpactService(
        IDependencyIndex index,
        IDependencyTargetStateResolver targetResolver,
        IDependencyFindingEvaluator findingEvaluator,
        IDependencyLanguageFallbackMap languageFallbackMap,
        IWhereUsedSourceResolver sourceResolver,
        IWhereUsedAuthorizationService authorization,
        IDependencyImpactRiskClassifier riskClassifier,
        IOptionsMonitor<ContentGuardOptions> options,
        ILogger<DependencyImpactService> logger)
    {
        _index = index;
        _targetResolver = targetResolver;
        _findingEvaluator = findingEvaluator;
        _languageFallbackMap = languageFallbackMap;
        _sourceResolver = sourceResolver;
        _authorization = authorization;
        _riskClassifier = riskClassifier;
        _options = options;
        _logger = logger;
    }

    public async Task<DependencyImpactResult> QueryAsync(
        DependencyImpactQueryOptions options,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(user);

        if (options.RootKey == Guid.Empty)
            return NotFound(options);

        try
        {
            var expectedKind = MapKind(options.RootKind);
            var (exists, _) = await _sourceResolver
                .TryResolveTargetKindAsync(options.RootKey, expectedKind, cancellationToken)
                .ConfigureAwait(false);
            if (!exists)
                return NotFound(options);

            if (!await _authorization
                    .CanBrowseSourceAsync(user, options.RootKey, expectedKind, cancellationToken)
                    .ConfigureAwait(false))
            {
                return NotFound(options);
            }

            var diagnostics = await _index.GetDiagnosticsAsync(cancellationToken).ConfigureAwait(false);
            var indexStatus = MapIndexStatus(diagnostics);
            if (indexStatus != ImpactIndexStatus.Healthy)
                return Indeterminate(options, indexStatus);

            var rootMeta = await _sourceResolver
                .ResolveAsync([options.RootKey], cancellationToken)
                .ConfigureAwait(false);
            rootMeta.TryGetValue(options.RootKey, out var root);

            var (edges, truncated) = await CollectEdgesAsync(options, cancellationToken).ConfigureAwait(false);

            IReadOnlyDictionary<string, string?>? fallbackMap = null;
            if (_options.CurrentValue.MultilingualValidation.Enabled)
            {
                fallbackMap = await _languageFallbackMap
                    .GetFallbackMapAsync(cancellationToken)
                    .ConfigureAwait(false);
            }

            var involvedKeys = edges
                .SelectMany(e => new[] { e.Edge.SourceKey, e.Edge.TargetKey })
                .Append(options.RootKey)
                .Where(k => k != Guid.Empty)
                .Distinct()
                .ToList();

            var metadata = await _targetResolver
                .ResolveTargetsAsync(involvedKeys, cancellationToken)
                .ConfigureAwait(false);

            var findingsByEdge = EvaluateFindings(edges, metadata, fallbackMap);

            var projected = new List<DependencyImpactRelationship>();
            var hasRestrictedImpact = false;
            var hasRestrictedPublishedInbound = false;
            var restrictedUnhealthy = false;
            var browseCache = new Dictionary<(Guid Key, WhereUsedSourceKind Kind), bool>();
            var multiProps = BuildMultiValuePropertySet(edges.Select(e => e.Edge).ToList());

            foreach (var collected in edges)
            {
                cancellationToken.ThrowIfCancellationRequested();
                findingsByEdge.TryGetValue(collected.Edge.EdgeKey, out var findings);
                findings ??= [];

                var projection = await ProjectAsync(
                        collected,
                        findings,
                        metadata,
                        user,
                        browseCache,
                        multiProps,
                        cancellationToken)
                    .ConfigureAwait(false);

                if (projection is null)
                {
                    hasRestrictedImpact = true;
                    if (collected.Direction == ImpactDirection.Inbound
                        && collected.Depth == 1
                        && metadata.TryGetValue(collected.Edge.SourceKey, out var srcMeta)
                        && srcMeta.State == WhereUsedSourceState.Published)
                    {
                        hasRestrictedPublishedInbound = true;
                    }

                    if (findings.Count > 0)
                        restrictedUnhealthy = true;
                    continue;
                }

                if (projection.IsRestricted)
                    hasRestrictedImpact = true;

                projected.Add(projection);
            }

            var filtered = ApplyFilters(projected, options).ToList();
            var ordered = Order(filtered).ToList();
            var page = ordered.Skip(options.Skip).Take(options.Take).ToList();

            var risk = _riskClassifier.Classify(new DependencyImpactRiskContext
                {
                    IndexStatus = ImpactIndexStatus.Healthy,
                    IsTruncated = truncated,
                    DirectInboundVisibleCount = ordered.Count(i => i.Direction == ImpactDirection.Inbound && i.Depth == 1),
                    PublishedDirectInboundVisibleCount = ordered.Count(i =>
                        i.Direction == ImpactDirection.Inbound
                        && i.Depth == 1
                        && i.SourceState == WhereUsedSourceState.Published),
                    UnhealthyVisibleCount = ordered.Count(i => i.Health != ImpactRelationshipHealth.Healthy)
                        + (restrictedUnhealthy ? 1 : 0),
                    CulturesAffectedCount = ordered
                        .Select(i => i.Culture)
                        .Where(c => !string.IsNullOrWhiteSpace(c))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Count(),
                    HasRestrictedImpact = hasRestrictedImpact,
                    HasRestrictedPublishedInbound = hasRestrictedPublishedInbound,
                });
            var summary = BuildSummary(
                ordered,
                hasRestrictedImpact,
                truncated,
                risk);

            if (truncated)
            {
                _logger.LogWarning(
                    "Content Guard Dependency Impact truncated for root {RootKey} at max relationships {MaxRelationships}",
                    options.RootKey,
                    DependencyImpactLimits.MaxRelationships);
            }

            return new DependencyImpactResult
            {
                Status = ImpactQueryStatus.Success,
                IndexStatus = ImpactIndexStatus.Healthy,
                Risk = risk.Level,
                RiskReason = risk.Reason,
                RootKey = options.RootKey,
                RootKind = options.RootKind,
                RootName = root?.Name,
                RootState = root?.State,
                Summary = summary,
                Items = page,
                VisibleTotal = ordered.Count,
                Skip = options.Skip,
                Take = options.Take,
                RequestedDepth = options.Depth,
                IsTruncated = truncated,
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Dependency Impact query failed for {RootKey}.", options.RootKey);
            return Indeterminate(options, ImpactIndexStatus.Unavailable);
        }
    }

    private async Task<(List<CollectedEdge> Edges, bool Truncated)> CollectEdgesAsync(
        DependencyImpactQueryOptions options,
        CancellationToken cancellationToken)
    {
        var collected = new List<CollectedEdge>();
        var seenEdges = new HashSet<string>(StringComparer.Ordinal);
        var truncated = false;

        async Task AddAsync(IEnumerable<IndexedDependencyEdge> edges, ImpactDirection direction, int depth)
        {
            foreach (var edge in edges)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!seenEdges.Add(edge.EdgeKey))
                    continue;

                if (collected.Count >= DependencyImpactLimits.MaxRelationships)
                {
                    truncated = true;
                    return;
                }

                collected.Add(new CollectedEdge(edge, direction, depth));
            }

            await Task.CompletedTask.ConfigureAwait(false);
        }

        if (options.Direction is ImpactDirection.Inbound or ImpactDirection.Both)
        {
            var inbound = await _index
                .GetDependentsOfAsync(options.RootKey, cancellationToken)
                .ConfigureAwait(false);
            await AddAsync(inbound, ImpactDirection.Inbound, depth: 1).ConfigureAwait(false);
        }

        if (!truncated && options.Direction is ImpactDirection.Outbound or ImpactDirection.Both)
        {
            var outbound = await _index
                .GetDependenciesFromAsync(options.RootKey, cancellationToken)
                .ConfigureAwait(false);
            await AddAsync(outbound, ImpactDirection.Outbound, depth: 1).ConfigureAwait(false);
        }

        if (!truncated && options.Depth >= 2)
        {
            if (options.Direction is ImpactDirection.Inbound or ImpactDirection.Both)
            {
                var frontier = collected
                    .Where(c => c.Direction == ImpactDirection.Inbound && c.Depth == 1)
                    .Select(c => c.Edge.SourceKey)
                    .Where(k => k != Guid.Empty && k != options.RootKey)
                    .Distinct()
                    .ToList();
                if (frontier.Count > 0)
                {
                    var inbound2 = await _index
                        .GetDependentsOfManyAsync(frontier, cancellationToken)
                        .ConfigureAwait(false);
                    await AddAsync(inbound2, ImpactDirection.Inbound, depth: 2).ConfigureAwait(false);
                }
            }

            if (!truncated && options.Direction is ImpactDirection.Outbound or ImpactDirection.Both)
            {
                var frontier = collected
                    .Where(c => c.Direction == ImpactDirection.Outbound && c.Depth == 1)
                    .Select(c => c.Edge.TargetKey)
                    .Where(k => k != Guid.Empty && k != options.RootKey)
                    .Distinct()
                    .ToList();
                if (frontier.Count > 0)
                {
                    var outbound2 = await _index
                        .GetDependenciesFromManyAsync(frontier, cancellationToken)
                        .ConfigureAwait(false);
                    await AddAsync(outbound2, ImpactDirection.Outbound, depth: 2).ConfigureAwait(false);
                }
            }
        }

        return (collected, truncated);
    }

    private Dictionary<string, List<ContentGuardFinding>> EvaluateFindings(
        List<CollectedEdge> edges,
        IReadOnlyDictionary<Guid, WhereUsedSourceMetadata> metadata,
        IReadOnlyDictionary<string, string?>? fallbackMap)
    {
        var map = new Dictionary<string, List<ContentGuardFinding>>(StringComparer.Ordinal);
        foreach (var group in edges.GroupBy(e => e.Edge.SourceKey))
        {
            var findings = _findingEvaluator.EvaluateOutboundEdges(
                group.Key,
                group.Select(g => g.Edge).ToList(),
                metadata,
                culturesInScope: null,
                fallbackMap);
            foreach (var finding in findings)
            {
                if (!map.TryGetValue(finding.EdgeKey, out var list))
                {
                    list = [];
                    map[finding.EdgeKey] = list;
                }

                list.Add(finding);
            }
        }

        return map;
    }

    private async Task<DependencyImpactRelationship?> ProjectAsync(
        CollectedEdge collected,
        IReadOnlyList<ContentGuardFinding> findings,
        IReadOnlyDictionary<Guid, WhereUsedSourceMetadata> metadata,
        IUser user,
        Dictionary<(Guid Key, WhereUsedSourceKind Kind), bool> browseCache,
        IReadOnlySet<(Guid SourceKey, string PropertyAlias)> multiProps,
        CancellationToken cancellationToken)
    {
        var edge = collected.Edge;
        metadata.TryGetValue(edge.SourceKey, out var sourceMeta);
        metadata.TryGetValue(edge.TargetKey, out var targetMeta);

        var sourceKind = sourceMeta?.Kind ?? WhereUsedSourceKind.Content;
        var targetKind = edge.TargetKind == DependencyTargetKind.Media
            ? WhereUsedSourceKind.Media
            : targetMeta?.Kind ?? WhereUsedSourceKind.Content;

        var canBrowseSource = sourceMeta is null || sourceMeta.State == WhereUsedSourceState.Missing
            || await CanBrowseCachedAsync(browseCache, user, edge.SourceKey, sourceKind, cancellationToken)
                .ConfigureAwait(false);

        var canBrowseTarget = edge.TargetKey == Guid.Empty
            || targetMeta is null
            || targetMeta.State == WhereUsedSourceState.Missing
            || await CanBrowseCachedAsync(browseCache, user, edge.TargetKey, targetKind, cancellationToken)
                .ConfigureAwait(false);

        // Inbound: hide unauthorized sources entirely.
        if (collected.Direction == ImpactDirection.Inbound && !canBrowseSource)
            return null;

        // Outbound: keep row but hide restricted target identity.
        var isRestricted = collected.Direction == ImpactDirection.Outbound && !canBrowseTarget;

        var finding = findings.FirstOrDefault();
        var discloseTarget = canBrowseTarget
            && targetMeta is not null
            && targetMeta.State != WhereUsedSourceState.Missing;
        var discloseSource = canBrowseSource
            && sourceMeta is not null
            && sourceMeta.State != WhereUsedSourceState.Missing;

        var isMulti = multiProps.Contains((edge.SourceKey, edge.SourcePropertyAlias));

        return new DependencyImpactRelationship
        {
            Direction = collected.Direction,
            SourceKey = discloseSource ? edge.SourceKey : null,
            TargetKey = discloseTarget ? edge.TargetKey : null,
            SourceKind = sourceKind,
            TargetKind = targetKind,
            SourceName = discloseSource ? sourceMeta!.Name : null,
            TargetName = discloseTarget ? targetMeta!.Name : null,
            SourceState = discloseSource ? sourceMeta!.State : sourceMeta?.State,
            TargetState = discloseTarget ? targetMeta!.State : (canBrowseTarget ? targetMeta?.State : null),
            DependencyType = edge.DependencyType,
            PropertyAlias = isRestricted ? string.Empty : edge.SourcePropertyAlias,
            PropertyName = isRestricted
                ? null
                : (sourceMeta?.PropertyNamesByAlias.TryGetValue(edge.SourcePropertyAlias, out var pn) == true
                    ? pn
                    : null),
            DependencyPath = isRestricted ? string.Empty : edge.Path,
            DependencyPathDisplay = isRestricted
                ? string.Empty
                : DependencyPathDisplayFormatter.Format(
                    edge.Path,
                    edge.SourcePropertyAlias,
                    includeCollectionOrdinals: isMulti),
            Culture = edge.Culture,
            Segment = edge.Segment,
            EffectiveCulture = discloseTarget ? finding?.EffectiveCulture : null,
            FindingCodes = findings.Select(f => f.Code).Distinct().ToList(),
            Health = ImpactRelationshipHealthMapper.FromFindings(findings),
            CanNavigateSource = discloseSource
                && sourceMeta!.State is WhereUsedSourceState.Published
                    or WhereUsedSourceState.Draft
                    or WhereUsedSourceState.Trashed,
            CanNavigateTarget = discloseTarget
                && targetMeta!.State is WhereUsedSourceState.Published
                    or WhereUsedSourceState.Draft
                    or WhereUsedSourceState.Trashed,
            Depth = collected.Depth,
            IsRestricted = isRestricted,
            EdgeKey = edge.EdgeKey,
        };
    }

    private static HashSet<(Guid SourceKey, string PropertyAlias)> BuildMultiValuePropertySet(
        IReadOnlyList<IndexedDependencyEdge> edges)
    {
        var result = new HashSet<(Guid, string)>();
        foreach (var group in edges.GroupBy(e => (e.SourceKey, e.SourcePropertyAlias)))
        {
            if (DependencyPathDisplayFormatter.IsMultiValueCollection(group.Select(e => e.Path)))
                result.Add(group.Key);
        }

        return result;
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

    private static IEnumerable<DependencyImpactRelationship> ApplyFilters(
        IEnumerable<DependencyImpactRelationship> items,
        DependencyImpactQueryOptions options)
    {
        IEnumerable<DependencyImpactRelationship> q = items;
        if (options.Direction is ImpactDirection.Inbound or ImpactDirection.Outbound)
            q = q.Where(i => i.Direction == options.Direction);
        if (options.Culture is not null)
            q = q.Where(i => string.Equals(i.Culture, options.Culture, StringComparison.OrdinalIgnoreCase));
        if (options.DependencyType is not null)
            q = q.Where(i => i.DependencyType == options.DependencyType);
        if (options.Health is not null)
            q = q.Where(i => i.Health == options.Health);
        if (options.FindingCode is not null)
            q = q.Where(i => i.FindingCodes.Contains(options.FindingCode.Value));
        return q;
    }

    private static IOrderedEnumerable<DependencyImpactRelationship> Order(
        IEnumerable<DependencyImpactRelationship> items) =>
        items
            .OrderBy(i => i.Depth)
            .ThenByDescending(i => i.Health)
            .ThenBy(i => i.Direction)
            .ThenBy(i => i.SourceName ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.TargetName ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.Culture ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.PropertyAlias, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.EdgeKey, StringComparer.Ordinal);

    private static DependencyImpactSummary BuildSummary(
        IReadOnlyList<DependencyImpactRelationship> visible,
        bool hasRestrictedImpact,
        bool truncated,
        DependencyImpactRiskClassification risk) =>
        new()
        {
            DirectInboundCount = visible.Count(i => i.Direction == ImpactDirection.Inbound && i.Depth == 1),
            DirectOutboundCount = visible.Count(i => i.Direction == ImpactDirection.Outbound && i.Depth == 1),
            UnhealthyRelationshipCount = visible.Count(i => i.Health != ImpactRelationshipHealth.Healthy),
            ContentRelationshipCount = visible.Count(i =>
                i.SourceKind == WhereUsedSourceKind.Content || i.TargetKind == WhereUsedSourceKind.Content),
            MediaRelationshipCount = visible.Count(i =>
                i.SourceKind == WhereUsedSourceKind.Media || i.TargetKind == WhereUsedSourceKind.Media),
            CulturesAffected = visible
                .Select(i => i.Culture)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
                .Cast<string>()
                .ToList(),
            HighestVisibleRisk = risk.Level,
            RiskReason = risk.Reason,
            HasRestrictedImpact = hasRestrictedImpact,
            IsTruncated = truncated,
        };

    private static WhereUsedSourceKind MapKind(DependencyTargetKind kind) =>
        kind == DependencyTargetKind.Media ? WhereUsedSourceKind.Media : WhereUsedSourceKind.Content;

    private static ImpactIndexStatus MapIndexStatus(DependencyIndexDiagnostics diagnostics)
    {
        if (diagnostics.IsRebuilding)
            return ImpactIndexStatus.Rebuilding;
        if (!diagnostics.IsHealthy)
            return ImpactIndexStatus.Unhealthy;
        return ImpactIndexStatus.Healthy;
    }

    private static DependencyImpactResult NotFound(DependencyImpactQueryOptions options) =>
        new()
        {
            Status = ImpactQueryStatus.RootNotFound,
            IndexStatus = ImpactIndexStatus.Healthy,
            Risk = ImpactRiskLevel.Indeterminate,
            RiskReason = ImpactRiskReason.IndeterminateIndex,
            Summary = EmptySummary(false, ImpactRiskLevel.Indeterminate, ImpactRiskReason.IndeterminateIndex),
            Items = [],
            VisibleTotal = 0,
            Skip = options.Skip,
            Take = options.Take,
            RequestedDepth = options.Depth,
            IsTruncated = false,
        };

    private static DependencyImpactResult Indeterminate(
        DependencyImpactQueryOptions options,
        ImpactIndexStatus indexStatus) =>
        new()
        {
            Status = ImpactQueryStatus.Indeterminate,
            IndexStatus = indexStatus,
            Risk = ImpactRiskLevel.Indeterminate,
            RiskReason = ImpactRiskReason.IndeterminateIndex,
            RootKey = options.RootKey,
            RootKind = options.RootKind,
            Summary = EmptySummary(false, ImpactRiskLevel.Indeterminate, ImpactRiskReason.IndeterminateIndex),
            Items = [],
            VisibleTotal = 0,
            Skip = options.Skip,
            Take = options.Take,
            RequestedDepth = options.Depth,
            IsTruncated = false,
        };

    private static DependencyImpactSummary EmptySummary(
        bool isTruncated,
        ImpactRiskLevel risk,
        ImpactRiskReason reason) =>
        new()
        {
            DirectInboundCount = 0,
            DirectOutboundCount = 0,
            UnhealthyRelationshipCount = 0,
            ContentRelationshipCount = 0,
            MediaRelationshipCount = 0,
            CulturesAffected = [],
            HighestVisibleRisk = risk,
            RiskReason = reason,
            HasRestrictedImpact = false,
            IsTruncated = isTruncated,
        };

    private sealed record CollectedEdge(IndexedDependencyEdge Edge, ImpactDirection Direction, int Depth);
}
