using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentGuard.WhereUsed;

public sealed class WhereUsedService : IWhereUsedService
{
    private readonly IDependencyIndex _index;
    private readonly IWhereUsedSourceResolver _sourceResolver;
    private readonly IWhereUsedAuthorizationService _authorization;

    public WhereUsedService(
        IDependencyIndex index,
        IWhereUsedSourceResolver sourceResolver,
        IWhereUsedAuthorizationService authorization)
    {
        _index = index;
        _sourceResolver = sourceResolver;
        _authorization = authorization;
    }

    public async Task<WhereUsedResult> GetWhereUsedAsync(
        Guid targetKey,
        DependencyTargetKind targetKind,
        WhereUsedQueryOptions options,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(user);
        cancellationToken.ThrowIfCancellationRequested();

        if (targetKey == Guid.Empty)
        {
            return Invalid(targetKey, targetKind, options);
        }

        var expectedKind = MapKind(targetKind);
        var (exists, _) = await _sourceResolver
            .TryResolveTargetKindAsync(targetKey, expectedKind, cancellationToken)
            .ConfigureAwait(false);
        if (!exists)
        {
            return new WhereUsedResult
            {
                Status = WhereUsedStatus.TargetNotFound,
                TargetKey = targetKey,
                TargetKind = targetKind,
                Skip = options.Skip,
                Take = options.Take,
            };
        }

        if (!await _authorization.CanBrowseTargetAsync(user, targetKey, expectedKind, cancellationToken)
                .ConfigureAwait(false))
        {
            // Same status as not found — avoid confirming existence to unauthorized callers.
            return new WhereUsedResult
            {
                Status = WhereUsedStatus.TargetNotFound,
                TargetKey = targetKey,
                TargetKind = targetKind,
                Skip = options.Skip,
                Take = options.Take,
            };
        }

        var diagnostics = await _index.GetDiagnosticsAsync(cancellationToken).ConfigureAwait(false);

        // Reverse lookup via CG-02: distinct source keys first (no full edge payload load),
        // authorize, then fetch only authorized inbound edges from the store.
        var sourceKeys = await _index
            .GetDistinctDependentSourceKeysAsync(targetKey, cancellationToken)
            .ConfigureAwait(false);

        var metadata = await _sourceResolver.ResolveAsync(sourceKeys, cancellationToken).ConfigureAwait(false);
        var authorizedKeys = new List<Guid>();
        foreach (var key in sourceKeys)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!metadata.TryGetValue(key, out var meta))
                continue;

            if (meta.State == WhereUsedSourceState.Missing)
            {
                // Missing sources are not permission-bound; include as unavailable without leaking CMS names.
                authorizedKeys.Add(key);
                continue;
            }

            if (await _authorization.CanBrowseSourceAsync(user, key, meta.Kind, cancellationToken)
                    .ConfigureAwait(false))
            {
                authorizedKeys.Add(key);
            }
        }

        if (authorizedKeys.Count == 0)
        {
            return new WhereUsedResult
            {
                Status = WhereUsedStatus.Success,
                TargetKey = targetKey,
                TargetKind = targetKind,
                Items = [],
                Total = 0,
                Skip = options.Skip,
                Take = options.Take,
                IndexHealthy = diagnostics.IsHealthy,
                IndexMayBeStale = !diagnostics.IsHealthy || diagnostics.LastSuccessfulIndexUtc is null,
            };
        }

        // Name-ordered paging requires the authorized edge set (CMS names are not in the index).
        // Probe for Total, then load only that authorized set — never unauthorized inbound edges.
        var probe = await _index
            .GetDependentsOfPagedAsync(targetKey, skip: 0, take: 1, authorizedKeys, cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<IndexedDependencyEdge> authorizedEdges;
        if (probe.Total == 0)
        {
            authorizedEdges = [];
        }
        else if (probe.Total == 1)
        {
            authorizedEdges = probe.Items;
        }
        else
        {
            var page = await _index
                .GetDependentsOfPagedAsync(targetKey, skip: 0, take: probe.Total, authorizedKeys, cancellationToken)
                .ConfigureAwait(false);
            authorizedEdges = page.Items;
        }

        var multiProps = BuildMultiValuePropertySet(authorizedEdges);
        var items = authorizedEdges
            .Select(edge => ToItem(edge, metadata, multiProps))
            .OrderBy(i => i.SourceName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.Culture ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(i => i.PropertyAlias, StringComparer.Ordinal)
            .ThenBy(i => i.DependencyPath, StringComparer.Ordinal)
            .ThenBy(i => i.SourceKey)
            .ToList();

        var pageItems = items.Skip(options.Skip).Take(options.Take).ToList();

        return new WhereUsedResult
        {
            Status = WhereUsedStatus.Success,
            TargetKey = targetKey,
            TargetKind = targetKind,
            Items = pageItems,
            Total = items.Count,
            Skip = options.Skip,
            Take = options.Take,
            IndexHealthy = diagnostics.IsHealthy,
            IndexMayBeStale = !diagnostics.IsHealthy || diagnostics.LastSuccessfulIndexUtc is null,
        };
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

    private static WhereUsedSourceKind MapKind(DependencyTargetKind kind) =>
        kind switch
        {
            DependencyTargetKind.Media => WhereUsedSourceKind.Media,
            _ => WhereUsedSourceKind.Content,
        };

    private static WhereUsedResult Invalid(
        Guid targetKey,
        DependencyTargetKind targetKind,
        WhereUsedQueryOptions options) =>
        new()
        {
            Status = WhereUsedStatus.InvalidRequest,
            TargetKey = targetKey,
            TargetKind = targetKind,
            Skip = options.Skip,
            Take = options.Take,
        };
}
