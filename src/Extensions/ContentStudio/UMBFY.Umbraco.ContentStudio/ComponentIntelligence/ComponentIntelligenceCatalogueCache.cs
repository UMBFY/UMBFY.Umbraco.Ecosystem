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

    private volatile Decided? _decided;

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

    /// <summary>The catalogue with the block settings applied. Kept until the schema or a setting changes.</summary>
    internal ComponentIntelligenceCatalogue WithSettings(
        ComponentIntelligenceCatalogue catalogue, string stamp, Func<ComponentIntelligenceCatalogue> apply)
    {
        if (_decided is { } known && ReferenceEquals(known.Source, catalogue) && known.Stamp == stamp)
            return known.Result;
        ComponentIntelligenceCatalogue result = apply();
        _decided = new Decided(catalogue, stamp, result);
        return result;
    }

    public void Invalidate()
    {
        _byFingerprint.Clear();
        _decided = null;
    }

    private sealed record Decided(ComponentIntelligenceCatalogue Source, string Stamp, ComponentIntelligenceCatalogue Result);
}
