using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.Configuration;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.WhereUsed;

namespace UMBFY.Umbraco.ContentGuard.Findings;

public interface IDependencyTargetStateResolver
{
    Task<IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>> ResolveTargetsAsync(
        IReadOnlyCollection<Guid> targetKeys,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Reuses CG-03 source resolver for target existence/state projection.
/// </summary>
public sealed class DependencyTargetStateResolver : IDependencyTargetStateResolver
{
    private readonly IWhereUsedSourceResolver _sourceResolver;

    public DependencyTargetStateResolver(IWhereUsedSourceResolver sourceResolver)
    {
        _sourceResolver = sourceResolver;
    }

    public Task<IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>> ResolveTargetsAsync(
        IReadOnlyCollection<Guid> targetKeys,
        CancellationToken cancellationToken = default) =>
        _sourceResolver.ResolveAsync(targetKeys, cancellationToken);
}

public interface IDependencyFindingEvaluator
{
    IReadOnlyList<ContentGuardFinding> EvaluateOutboundEdges(
        Guid sourceKey,
        IReadOnlyList<IndexedDependencyEdge> edges,
        IReadOnlyDictionary<Guid, WhereUsedSourceMetadata> targetMetadata,
        IReadOnlySet<string>? culturesInScope,
        IReadOnlyDictionary<string, string?>? languageFallbackByIsoCode = null);
}

public sealed class DependencyFindingEvaluator : IDependencyFindingEvaluator
{
    private readonly IDependencyCultureValidator _cultureValidator;
    private readonly IOptionsMonitor<ContentGuardOptions>? _options;

    public DependencyFindingEvaluator()
        : this(new DependencyCultureValidator(), options: null)
    {
    }

    public DependencyFindingEvaluator(
        IDependencyCultureValidator cultureValidator,
        IOptionsMonitor<ContentGuardOptions>? options)
    {
        _cultureValidator = cultureValidator;
        _options = options;
    }

    public IReadOnlyList<ContentGuardFinding> EvaluateOutboundEdges(
        Guid sourceKey,
        IReadOnlyList<IndexedDependencyEdge> edges,
        IReadOnlyDictionary<Guid, WhereUsedSourceMetadata> targetMetadata,
        IReadOnlySet<string>? culturesInScope,
        IReadOnlyDictionary<string, string?>? languageFallbackByIsoCode = null)
    {
        var multilingual = _options?.CurrentValue.MultilingualValidation;
        var cultureEnabled = multilingual?.Enabled ?? true;
        var respectFallback = multilingual?.RespectLanguageFallback ?? true;
        var fallbackMap = languageFallbackByIsoCode
            ?? new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        var findings = new List<ContentGuardFinding>();
        foreach (var edge in edges)
        {
            if (culturesInScope is not null
                && edge.Culture is not null
                && !culturesInScope.Contains(edge.Culture)
                && !culturesInScope.Any(c => string.Equals(c, edge.Culture, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            targetMetadata.TryGetValue(edge.TargetKey, out var meta);
            var state = meta?.State ?? WhereUsedSourceState.Missing;
            var finding = Classify(sourceKey, edge, meta, state);
            if (finding is not null)
            {
                findings.Add(finding);
                continue;
            }

            if (!cultureEnabled)
                continue;

            var cultureResult = _cultureValidator.Validate(edge, meta, fallbackMap, respectFallback);
            if (cultureResult.FindingCode is null)
                continue;

            findings.Add(Create(
                cultureResult.FindingCode.Value,
                ContentGuardFindingSeverity.Error,
                sourceKey,
                edge,
                meta,
                state,
                cultureResult.EffectiveCulture));
        }

        return findings;
    }

    private static ContentGuardFinding? Classify(
        Guid sourceKey,
        IndexedDependencyEdge edge,
        WhereUsedSourceMetadata? meta,
        WhereUsedSourceState state)
    {
        if (edge.TargetKey == Guid.Empty)
        {
            return Create(
                ContentGuardFindingCode.UnresolvableDependency,
                ContentGuardFindingSeverity.Error,
                sourceKey,
                edge,
                meta,
                state);
        }

        var isMediaTarget = edge.TargetKind == DependencyTargetKind.Media
            || meta?.Kind == WhereUsedSourceKind.Media;

        if (state == WhereUsedSourceState.Missing)
        {
            return Create(
                isMediaTarget ? ContentGuardFindingCode.UnavailableMedia : ContentGuardFindingCode.MissingTarget,
                ContentGuardFindingSeverity.Error,
                sourceKey,
                edge,
                meta,
                state);
        }

        if (state == WhereUsedSourceState.Trashed)
        {
            return Create(
                isMediaTarget ? ContentGuardFindingCode.UnavailableMedia : ContentGuardFindingCode.TrashedTarget,
                ContentGuardFindingSeverity.Error,
                sourceKey,
                edge,
                meta,
                state);
        }

        // Explicit rule: ContentReference / RichTextLink require a live published content target.
        // Media references only require the media to exist and not be trashed (handled above).
        if (!isMediaTarget
            && state is WhereUsedSourceState.Draft
            && RequiresPublishedContentTarget(edge.DependencyType))
        {
            return Create(
                ContentGuardFindingCode.UnpublishedTarget,
                ContentGuardFindingSeverity.Error,
                sourceKey,
                edge,
                meta,
                state);
        }

        return null;
    }

    /// <summary>
    /// Smallest explicit rule: content/media-shaped references that intend a live CMS target.
    /// RichTextLink treated as content navigation; RichTextMedia/MediaReference as media.
    /// </summary>
    internal static bool RequiresPublishedContentTarget(DependencyType type) =>
        type is DependencyType.ContentReference or DependencyType.RichTextLink;

    private static ContentGuardFinding Create(
        ContentGuardFindingCode code,
        ContentGuardFindingSeverity severity,
        Guid sourceKey,
        IndexedDependencyEdge edge,
        WhereUsedSourceMetadata? meta,
        WhereUsedSourceState state,
        string? effectiveCulture = null) =>
        new(
            code,
            severity,
            sourceKey,
            edge.TargetKey,
            edge.TargetKind,
            meta?.Kind,
            edge.SourcePropertyAlias,
            PropertyName: null,
            edge.Path,
            DependencyPathDisplayFormatter.Format(
                edge.Path,
                edge.SourcePropertyAlias,
                includeCollectionOrdinals: null),
            edge.DependencyType,
            edge.Culture,
            edge.Segment,
            state,
            edge.EdgeKey,
            CanBrowseTarget: false, // filled by publish service after auth
            TargetName: null,
            EffectiveCulture: effectiveCulture);
}
