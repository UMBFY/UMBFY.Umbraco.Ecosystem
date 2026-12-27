using UMBFY.Umbraco.SiteTransfer.Domain.Snapshots;

namespace UMBFY.Umbraco.SiteTransfer.Contracts;

/// <summary>Collects normalized snapshot items for one artifact category. Read-only.</summary>
public interface ISnapshotCollector
{
    string Name { get; }

    bool IsRequired { get; }

    Task<IReadOnlyList<SnapshotItem>> CollectAsync(CancellationToken cancellationToken = default);
}
