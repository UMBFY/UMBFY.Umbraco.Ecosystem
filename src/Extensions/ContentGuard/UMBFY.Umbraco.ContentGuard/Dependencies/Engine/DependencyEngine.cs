using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Dependencies.References;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Engine;

public sealed class DependencyEngine : IDependencyEngine
{
    private readonly IReadOnlyList<IContentDependencyScanner> _scanners;
    private readonly IElementPropertySchema _elementPropertySchema;
    private readonly ILogger<DependencyEngine> _logger;
    private readonly TraversalLimits _limits;
    private readonly IContentGuardReferencePipeline? _referencePipeline;

    public DependencyEngine(
        IEnumerable<IContentDependencyScanner> scanners,
        IElementPropertySchema elementPropertySchema,
        ILogger<DependencyEngine> logger,
        TraversalLimits? limits = null,
        IContentGuardReferencePipeline? referencePipeline = null)
    {
        _scanners = scanners.ToList();
        _elementPropertySchema = elementPropertySchema;
        _logger = logger;
        _limits = limits ?? new TraversalLimits();
        _referencePipeline = referencePipeline;
    }

    public DependencyResult AnalyzeContent(IContent content) =>
        Analyze(ContentPropertyMapper.Map(content));

    public DependencyResult Analyze(DependencyScanRequest request)
    {
        var state = new TraversalState(_limits);
        ScanRequestProperties(request.ContentKey, request.Properties, null, DependencyPath.Empty, state, depth: 0);
        return state.BuildResult(request.ContentKey);
    }

    private void ScanRequestProperties(
        Guid contentKey,
        IReadOnlyList<DependencyScanProperty> properties,
        string? culture,
        DependencyPath basePath,
        TraversalState state,
        int depth)
    {
        if (state.Truncated || depth > _limits.MaxDepth)
            return;

        foreach (var property in properties)
        {
            if (state.Truncated)
                return;

            var propertyPath = basePath.Append(property.Alias);
            var cultures = GetCultures(property, culture);

            foreach (var c in cultures)
            {
                if (state.Truncated)
                    return;

                var value = property.Values
                    .FirstOrDefault(v => v.Culture == c)?.Value;

                if (value is null)
                    continue;

                var context = new PropertyScanContext(
                    contentKey, property.Alias, property.PropertyEditorAlias, value, c, null, propertyPath);

                ScanProperty(context, state, depth);
            }
        }
    }

    private void ScanProperty(PropertyScanContext context, TraversalState state, int depth)
    {
        // Custom Complete providers (priority >= 1000) may fully own a property editor.
        if (_referencePipeline is not null)
        {
            try
            {
                var exclusive = _referencePipeline.TryExtractExclusive(context);
                if (exclusive is not null)
                {
                    foreach (var dep in exclusive)
                    {
                        if (!state.TryAdd(dep))
                            return;
                    }

                    // Nested scanners may still apply when a custom provider completes a wrapper editor.
                    foreach (var scanner in _scanners)
                    {
                        if (scanner is INestedContentScanner nestedScanner
                            && scanner.CanScan(context.PropertyEditorAlias)
                            && depth < _limits.MaxDepth)
                        {
                            var elements = nestedScanner.ExtractElements(context);
                            TraverseNestedElements(context.ContentKey, elements, context.Culture, state, depth + 1);
                        }
                    }

                    return;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Content Guard reference pipeline exclusive extract failed on property {PropertyAlias}",
                    context.PropertyAlias);
                state.AddDiagnostic(new ScannerDiagnostic(
                    "UMBFY.ContentGuard.ReferencePipeline",
                    context.PropertyAlias,
                    $"Reference pipeline failed: {ex.Message}",
                    DiagnosticSeverity.Error));
            }
        }

        var handledByScanner = false;
        foreach (var scanner in _scanners)
        {
            if (state.Truncated)
                return;

            if (!scanner.CanScan(context.PropertyEditorAlias))
                continue;

            handledByScanner = true;

            try
            {
                var dependencies = scanner.Scan(context);
                foreach (var dep in dependencies)
                {
                    if (!state.TryAdd(dep))
                        return;
                }

                if (scanner is INestedContentScanner nestedScanner && depth < _limits.MaxDepth)
                {
                    var elements = nestedScanner.ExtractElements(context);
                    TraverseNestedElements(context.ContentKey, elements, context.Culture, state, depth + 1);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Scanner {ScannerAlias} failed on property {PropertyAlias}",
                    scanner.Alias,
                    context.PropertyAlias);

                state.AddDiagnostic(new ScannerDiagnostic(
                    scanner.Alias,
                    context.PropertyAlias,
                    $"Scanner failed: {ex.Message}",
                    DiagnosticSeverity.Error));
            }
        }

        // Unknown/custom editors: generic/string providers discover recognizable Umbraco references.
        if (!handledByScanner && _referencePipeline is not null)
        {
            try
            {
                foreach (var dep in _referencePipeline.ExtractFallback(context))
                {
                    if (!state.TryAdd(dep))
                        return;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Content Guard reference pipeline fallback failed on property {PropertyAlias}",
                    context.PropertyAlias);
                state.AddDiagnostic(new ScannerDiagnostic(
                    "UMBFY.ContentGuard.ReferencePipeline",
                    context.PropertyAlias,
                    $"Reference fallback failed: {ex.Message}",
                    DiagnosticSeverity.Error));
            }
        }
    }

    private void TraverseNestedElements(
        Guid contentKey,
        IReadOnlyList<NestedElement> elements,
        string? culture,
        TraversalState state,
        int depth)
    {
        foreach (var element in elements)
        {
            if (state.Truncated || !state.IncrementVisited())
                return;

            foreach (var (alias, value) in element.PropertyValues)
            {
                if (state.Truncated)
                    return;

                if (value is null)
                    continue;

                var editorAlias =
                    (element.PropertyEditorAliases.TryGetValue(alias, out var embeddedEditor)
                     && !string.IsNullOrWhiteSpace(embeddedEditor)
                        ? embeddedEditor
                        : null)
                    ?? _elementPropertySchema.GetPropertyEditorAlias(element.ContentTypeAlias, alias);
                if (editorAlias is null)
                    continue;

                var path = element.Path.Append(alias);
                // Keep the root content property alias on the edge so Where Used / Impact
                // resolve the editor-facing property name (e.g. Main Content), while the
                // nested field remains visible in the dependency path.
                var rootPropertyAlias = element.Path.Segments.Length > 0
                    ? element.Path.Segments[0].Alias
                    : alias;
                var ctx = new PropertyScanContext(
                    contentKey, rootPropertyAlias, editorAlias, value, culture, null, path);

                ScanProperty(ctx, state, depth);
            }
        }
    }

    private static IReadOnlyList<string?> GetCultures(DependencyScanProperty property, string? parentCulture)
    {
        if (!property.VariesByCulture)
            return [parentCulture];

        var cultures = property.Values
            .Where(v => v.Culture is not null)
            .Select(v => v.Culture)
            .Distinct()
            .ToList();

        return cultures.Count > 0 ? cultures! : [parentCulture];
    }

    private sealed class TraversalState
    {
        private readonly TraversalLimits _limits;
        private readonly HashSet<(DependencyPath Path, Guid TargetKey, DependencyType Type)> _seen = new();
        private readonly List<ContentDependency> _dependencies = new();
        private readonly List<ScannerDiagnostic> _diagnostics = new();
        private int _elementsVisited;

        public TraversalState(TraversalLimits limits) => _limits = limits;

        public bool Truncated { get; private set; }

        public bool TryAdd(ContentDependency dependency)
        {
            if (Truncated)
                return false;

            var key = (dependency.Path, dependency.Target.Key, dependency.Type);
            if (!_seen.Add(key))
                return true;

            _dependencies.Add(dependency);
            if (_dependencies.Count >= _limits.MaxDependencies)
                Truncated = true;

            return !Truncated;
        }

        public bool IncrementVisited()
        {
            if (++_elementsVisited > _limits.MaxElementsVisited)
            {
                Truncated = true;
                return false;
            }
            return true;
        }

        public void AddDiagnostic(ScannerDiagnostic diagnostic) => _diagnostics.Add(diagnostic);

        public DependencyResult BuildResult(Guid contentKey) =>
            new(contentKey, [.. _dependencies], [.. _diagnostics], Truncated);
    }
}
