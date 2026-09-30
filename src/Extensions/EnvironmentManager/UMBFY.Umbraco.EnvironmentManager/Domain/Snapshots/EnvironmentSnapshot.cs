using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

/// <summary>
/// Point-in-time normalized representation of an environment. ENV-00 defines the model only;
/// collection engines belong to later phases.
/// </summary>
public sealed class EnvironmentSnapshot
{
    public EnvironmentSnapshot(
        Guid snapshotId,
        Guid environmentId,
        DateTimeOffset capturedUtc,
        string schemaVersion,
        IEnumerable<SnapshotItem> items)
    {
        if (snapshotId == Guid.Empty)
        {
            throw new ArgumentException("Snapshot identity must be a non-empty GUID.", nameof(snapshotId));
        }

        if (environmentId == Guid.Empty)
        {
            throw new ArgumentException("Environment identity must be a non-empty GUID.", nameof(environmentId));
        }

        SnapshotId = snapshotId;
        EnvironmentId = environmentId;
        CapturedUtc = capturedUtc;
        SchemaVersion = Ensure.NotEmpty(schemaVersion, nameof(schemaVersion));
        Items = (items ?? throw new ArgumentNullException(nameof(items))).ToArray();

        var duplicates = Items
            .GroupBy(i => (i.Kind, i.StableKey), EqualityComparer<(SnapshotItemKind, string)>.Default)
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key.Item1}:{g.Key.Item2}")
            .ToArray();

        if (duplicates.Length > 0)
        {
            throw new ArgumentException(
                "Snapshot items must be unique by kind + stable key. Duplicates: " + string.Join(", ", duplicates),
                nameof(items));
        }
    }

    public Guid SnapshotId { get; }

    public Guid EnvironmentId { get; }

    public DateTimeOffset CapturedUtc { get; }

    public string SchemaVersion { get; }

    public IReadOnlyList<SnapshotItem> Items { get; }
}
