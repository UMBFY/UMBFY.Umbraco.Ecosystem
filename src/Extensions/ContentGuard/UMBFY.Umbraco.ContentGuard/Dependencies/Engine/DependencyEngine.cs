using System.Collections.Immutable;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Engine;

public sealed class DependencyEngine : IDependencyEngine
{
    private readonly IReadOnlyList<IContentDependencyScanner> _scanners;
    private readonly IContentTypeService _contentTypeService;
    private readonly ILogger<DependencyEngine> _logger;
    private readonly TraversalLimits _limits;

    public DependencyEngine(
        IEnumerable<IContentDependencyScanner> scanners,
        IContentTypeService contentTypeService,
        ILogger<DependencyEngine> logger,
        TraversalLimits? limits = null)
    {
        _scanners = scanners.ToList();
        _contentTypeService = contentTypeService;
        _logger = logger;
        _limits = limits ?? new TraversalLimits();
    }

    public DependencyResult AnalyzeContent(IContent content)
    {
        var state = new TraversalState(_limits);
        ScanProperties(content.Key, content.Properties, null, DependencyPath.Empty, state, depth: 0);
        return state.BuildResult(content.Key);
    }

    private void ScanProperties(
        Guid contentKey,
        IEnumerable<IProperty> properties,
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

            var editorAlias = property.PropertyType.PropertyEditorAlias;
            var propertyPath = basePath.Append(property.Alias);

            var cultures = GetCultures(property, culture);

            foreach (var c in cultures)
            {
                if (state.Truncated)
                    return;

                var value = property.GetValue(c, segment: null);
                if (value is null)
                    continue;

                var context = new PropertyScanContext(
                    contentKey, property.Alias, editorAlias, value, c, null, propertyPath);

                ScanProperty(context, state, depth);
            }
        }
    }

    private void ScanProperty(PropertyScanContext context, TraversalState state, int depth)
    {
        foreach (var scanner in _scanners)
        {
            if (state.Truncated)
                return;

            if (!scanner.CanScan(context.PropertyEditorAlias))
                continue;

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

            var contentType = _contentTypeService.Get(element.ContentTypeAlias);
            if (contentType is null)
                continue;

            foreach (var (alias, value) in element.PropertyValues)
            {
                if (state.Truncated)
                    return;

                if (value is null)
                    continue;

                var propertyType = contentType.CompositionPropertyTypes.FirstOrDefault(p => p.Alias == alias);
                if (propertyType is null)
                    continue;

                var path = element.Path.Append(alias);
                var ctx = new PropertyScanContext(
                    contentKey, alias, propertyType.PropertyEditorAlias, value, culture, null, path);

                ScanProperty(ctx, state, depth);
            }
        }
    }

    private static IReadOnlyList<string?> GetCultures(IProperty property, string? parentCulture)
    {
        if (!property.PropertyType.VariesByCulture())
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
