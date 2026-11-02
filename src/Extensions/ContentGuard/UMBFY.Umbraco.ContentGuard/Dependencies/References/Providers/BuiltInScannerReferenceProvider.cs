using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.References.Providers;

/// <summary>
/// Adapts existing scanners into the provider registry for observability and Completeness signaling.
/// DependencyEngine continues to execute scanners directly for nested block traversal.
/// </summary>
public sealed class BuiltInScannerReferenceProvider : IContentGuardReferenceProvider
{
    private readonly IReadOnlyList<IContentDependencyScanner> _scanners;

    public BuiltInScannerReferenceProvider(IEnumerable<IContentDependencyScanner> scanners)
    {
        _scanners = scanners.ToList();
    }

    public int Priority => ContentGuardReferencePriorities.BuiltIn;
    public string Alias => "UMBFY.ContentGuard.BuiltInScanners";

    public bool CanHandle(PropertyReferenceContext context) =>
        !string.IsNullOrWhiteSpace(context.PropertyEditorAlias)
        && _scanners.Any(s => s.CanScan(context.PropertyEditorAlias!));

    public ReferenceProviderResult Extract(PropertyReferenceContext context)
    {
        if (string.IsNullOrWhiteSpace(context.PropertyEditorAlias))
            return ReferenceProviderResult.NotHandled;

        var scanner = _scanners.FirstOrDefault(s => s.CanScan(context.PropertyEditorAlias));
        if (scanner is null)
            return ReferenceProviderResult.NotHandled;

        var scanContext = new PropertyScanContext(
            context.SourceKey,
            context.PropertyAlias,
            context.PropertyEditorAlias,
            context.RawValue,
            context.Culture,
            context.Segment,
            context.Path);

        var dependencies = scanner.Scan(scanContext);
        var candidates = dependencies.Select(d => new ReferenceCandidate(
            d.Target.Key.ToString(),
            ReferenceIdentityKind.Guid,
            d.Target.Kind == DependencyTargetKind.Media ? ReferenceTargetHint.Media : ReferenceTargetHint.Content,
            d.Path.ToString(),
            ReferenceConfidence.Authoritative,
            scanner.Alias,
            KnownTargetKey: d.Target.Key,
            KnownTargetKind: d.Target.Kind == DependencyTargetKind.Media
                ? ReferenceTargetHint.Media
                : ReferenceTargetHint.Content)).ToList();

        return ReferenceProviderResult.Complete(candidates);
    }
}
