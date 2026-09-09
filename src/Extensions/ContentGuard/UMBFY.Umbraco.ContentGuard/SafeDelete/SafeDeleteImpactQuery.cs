using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Policy;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentGuard.SafeDelete;

public interface ISafeDeleteImpactQuery
{
    Task<SafeDeleteImpact> GetImpactAsync(
        Guid targetKey,
        DependencyTargetKind targetKind,
        IUser? user,
        int visibleTake,
        CancellationToken cancellationToken = default);
}

public sealed class SafeDeleteImpact
{
    public required Guid TargetKey { get; init; }
    public required DependencyTargetKind TargetKind { get; init; }
    public required ContentGuardIndexTrust IndexTrust { get; init; }
    public required string Fingerprint { get; init; }

    /// <summary>Editor-facing root name when resolvable; never a raw GUID fallback.</summary>
    public string? TargetDisplayName { get; init; }

    /// <summary>Total inbound edges including unauthorized sources. Never expose to clients.</summary>
    public required int TotalDependencyCount { get; init; }

    public required int VisibleDependencyTotal { get; init; }
    public required bool HasRestrictedDependencies { get; init; }
    public IReadOnlyList<WhereUsedItem> VisibleItems { get; init; } = [];
    public string? FailureDetail { get; init; }
}

public sealed class SafeDeleteImpactQuery : ISafeDeleteImpactQuery
{
    private readonly IDependencyIndex _index;
    private readonly IWhereUsedSourceResolver _sourceResolver;
    private readonly IWhereUsedAuthorizationService _authorization;
    private readonly ILogger<SafeDeleteImpactQuery> _logger;

    public SafeDeleteImpactQuery(
        IDependencyIndex index,
        IWhereUsedSourceResolver sourceResolver,
        IWhereUsedAuthorizationService authorization,
        ILogger<SafeDeleteImpactQuery> logger)
    {
        _index = index;
        _sourceResolver = sourceResolver;
        _authorization = authorization;
        _logger = logger;
    }

    public async Task<SafeDeleteImpact> GetImpactAsync(
        Guid targetKey,
        DependencyTargetKind targetKind,
        IUser? user,
        int visibleTake,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        visibleTake = Math.Clamp(visibleTake, 1, WhereUsedQueryOptions.MaxTake);

        try
        {
            var diagnostics = await _index.GetDiagnosticsAsync(cancellationToken).ConfigureAwait(false);
            var trust = diagnostics.IsHealthy
                ? ContentGuardIndexTrust.Trusted
                : ContentGuardIndexTrust.Unhealthy;

            var targetDisplayName = await ResolveTargetDisplayNameAsync(targetKey, cancellationToken)
                .ConfigureAwait(false);

            var edges = await _index.GetDependentsOfAsync(targetKey, cancellationToken).ConfigureAwait(false);
            var fingerprint = ComputeFingerprint(edges);
            var total = edges.Count;

            if (total == 0)
            {
                return new SafeDeleteImpact
                {
                    TargetKey = targetKey,
                    TargetKind = targetKind,
                    IndexTrust = trust,
                    Fingerprint = fingerprint,
                    TargetDisplayName = targetDisplayName,
                    TotalDependencyCount = 0,
                    VisibleDependencyTotal = 0,
                    HasRestrictedDependencies = false,
                    VisibleItems = [],
                };
            }

            var sourceKeys = edges.Select(e => e.SourceKey).Distinct().ToList();
            var metadata = await _sourceResolver.ResolveAsync(sourceKeys, cancellationToken).ConfigureAwait(false);

            var authorizedKeys = new HashSet<Guid>();
            foreach (var key in sourceKeys)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!metadata.TryGetValue(key, out var meta))
                    continue;

                if (meta.State == WhereUsedSourceState.Missing)
                {
                    authorizedKeys.Add(key);
                    continue;
                }

                if (user is null)
                    continue;

                if (await _authorization.CanBrowseSourceAsync(user, key, meta.Kind, cancellationToken)
                        .ConfigureAwait(false))
                {
                    authorizedKeys.Add(key);
                }
            }

            var authorizedEdges = edges.Where(e => authorizedKeys.Contains(e.SourceKey)).ToList();
            var multiProps = BuildMultiValuePropertySet(authorizedEdges);
            var visibleItems = authorizedEdges
                .Select(edge => ToItem(edge, metadata, multiProps))
                .OrderBy(i => i.SourceName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(i => i.Culture ?? string.Empty, StringComparer.Ordinal)
                .ThenBy(i => i.PropertyAlias, StringComparer.Ordinal)
                .ThenBy(i => i.DependencyPath, StringComparer.Ordinal)
                .ThenBy(i => i.SourceKey)
                .ToList();

            var hasRestricted = total > authorizedEdges.Count;

            return new SafeDeleteImpact
            {
                TargetKey = targetKey,
                TargetKind = targetKind,
                IndexTrust = trust,
                Fingerprint = fingerprint,
                TargetDisplayName = targetDisplayName,
                TotalDependencyCount = total,
                VisibleDependencyTotal = visibleItems.Count,
                HasRestrictedDependencies = hasRestricted,
                VisibleItems = visibleItems.Take(visibleTake).ToList(),
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Content Guard Safe Delete impact lookup failed for target {TargetKey}.",
                targetKey);

            return new SafeDeleteImpact
            {
                TargetKey = targetKey,
                TargetKind = targetKind,
                IndexTrust = ContentGuardIndexTrust.Failed,
                Fingerprint = "failed",
                TargetDisplayName = null,
                TotalDependencyCount = 0,
                VisibleDependencyTotal = 0,
                HasRestrictedDependencies = false,
                VisibleItems = [],
                FailureDetail = "Dependency index lookup failed.",
            };
        }
    }

    private async Task<string?> ResolveTargetDisplayNameAsync(
        Guid targetKey,
        CancellationToken cancellationToken)
    {
        var metadata = await _sourceResolver.ResolveAsync([targetKey], cancellationToken).ConfigureAwait(false);
        if (!metadata.TryGetValue(targetKey, out var meta))
            return null;

        if (meta.State == WhereUsedSourceState.Missing)
            return null;

        return string.IsNullOrWhiteSpace(meta.Name) ? null : meta.Name.Trim();
    }

    internal static string ComputeFingerprint(IReadOnlyList<IndexedDependencyEdge> edges)
    {
        if (edges.Count == 0)
            return "empty";

        var payload = string.Join(
            '|',
            edges.Select(e => e.EdgeKey).OrderBy(k => k, StringComparer.Ordinal));
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static WhereUsedItem ToItem(
        IndexedDependencyEdge edge,
        IReadOnlyDictionary<Guid, WhereUsedSourceMetadata> metadata,
        IReadOnlySet<(Guid SourceKey, string PropertyAlias)> multiProps)
    {
        metadata.TryGetValue(edge.SourceKey, out var meta);
        var state = meta?.State ?? WhereUsedSourceState.Missing;
        var kind = meta?.Kind ?? WhereUsedSourceKind.Content;
        var name = state == WhereUsedSourceState.Missing
            ? string.Empty
            : meta?.Name ?? string.Empty;
        string? propertyName = null;
        if (meta?.PropertyNamesByAlias is not null
            && meta.PropertyNamesByAlias.TryGetValue(edge.SourcePropertyAlias, out var label))
        {
            propertyName = label;
        }

        var isMulti = multiProps.Contains((edge.SourceKey, edge.SourcePropertyAlias));
        return new WhereUsedItem(
            edge.SourceKey,
            name,
            kind,
            meta?.ContentTypeAlias,
            edge.SourcePropertyAlias,
            propertyName,
            edge.Path,
            DependencyPathDisplayFormatter.Format(
                edge.Path,
                edge.SourcePropertyAlias,
                includeCollectionOrdinals: isMulti),
            edge.DependencyType,
            edge.Culture,
            edge.Segment,
            state,
            CanNavigate: (state is WhereUsedSourceState.Published
                    or WhereUsedSourceState.Draft
                    or WhereUsedSourceState.Trashed)
                && !string.IsNullOrEmpty(name));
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
}
