using System.Collections.Concurrent;

namespace UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

/// <summary>
/// Process-local catalogue cache keyed by schema fingerprint. Stale entries are skipped when
/// <see cref="IComponentIntelligenceService"/> reads a different live fingerprint; call
/// <see cref="Invalidate"/> to clear explicitly (same process-local pattern as schema snapshot cache).
/// </summary>
public sealed class ComponentIntelligenceCatalogueCache
{
    private readonly ConcurrentDictionary<string, ComponentIntelligenceCatalogue> _byFingerprint =
        new(StringComparer.Ordinal);

    public ComponentIntelligenceCatalogue? TryGet(string fingerprint) =>
        _byFingerprint.TryGetValue(fingerprint, out ComponentIntelligenceCatalogue? catalogue)
            ? catalogue
            : null;

    public ComponentIntelligenceCatalogue Set(ComponentIntelligenceCatalogue catalogue)
    {
        ArgumentNullException.ThrowIfNull(catalogue);
        _byFingerprint.Clear();
        _byFingerprint[catalogue.SchemaFingerprint] = catalogue;
        return catalogue;
    }

    public void Invalidate() => _byFingerprint.Clear();
}
