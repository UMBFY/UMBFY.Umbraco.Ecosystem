using System.Collections.Concurrent;

namespace UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

/// <summary>
/// Process-local catalogue cache keyed by schema fingerprint. Invalidated when schema discovery invalidates.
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
