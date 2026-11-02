using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

public interface IContentGuardReferencePipeline
{
    IReadOnlyList<ContentDependency>? TryExtractExclusive(PropertyScanContext context);
    IReadOnlyList<ContentDependency> ExtractFallback(PropertyScanContext context);
}
