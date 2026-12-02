using System.Collections.Concurrent;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.Discovery;

/// <summary>
/// Process-local schema cache. Schema is not permission-scoped (document type definitions are shared);
/// inventory responses are never stored here.
/// </summary>
public sealed class SchemaSnapshotCache
{
    private readonly ConcurrentDictionary<string, SchemaSnapshot> _byFingerprint = new(StringComparer.Ordinal);

    public SchemaSnapshot? TryGet(string fingerprint) =>
        _byFingerprint.TryGetValue(fingerprint, out SchemaSnapshot? snapshot) ? snapshot : null;

    public SchemaSnapshot Set(SchemaSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _byFingerprint.Clear();
        _byFingerprint[snapshot.Fingerprint] = snapshot;
        return snapshot;
    }

    public void Invalidate() => _byFingerprint.Clear();
}
