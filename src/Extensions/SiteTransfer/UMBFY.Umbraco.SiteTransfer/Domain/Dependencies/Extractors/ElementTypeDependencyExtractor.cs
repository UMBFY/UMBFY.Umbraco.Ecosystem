using UMBFY.Umbraco.SiteTransfer.Domain.Snapshots;

namespace UMBFY.Umbraco.SiteTransfer.Domain.Dependencies.Extractors;

public sealed class ElementTypeDependencyExtractor : ContentTypeDependencyExtractorBase
{
    public override IReadOnlySet<SnapshotItemKind> SupportedKinds { get; } =
        new HashSet<SnapshotItemKind> { SnapshotItemKind.ElementType };
}
