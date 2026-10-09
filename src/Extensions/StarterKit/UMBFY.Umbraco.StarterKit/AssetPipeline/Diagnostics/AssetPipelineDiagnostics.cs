using System.Diagnostics.Metrics;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline;

/// <summary>
/// Process-local counters for asset pipeline observability (no external platform).
/// </summary>
public sealed class AssetPipelineDiagnostics
{
    private long _compilations;
    private long _compilationFailures;
    private long _publishes;
    private long _publishFailures;
    private long _rollbacks;
    private long _recoveries;
    private long _cacheHits;
    private long _cacheMisses;
    private long _crossNodeInvalidations;
    private long _lastCssBytes;
    private long _lastCompileMs;
    private long _lastWriteMs;

    private static readonly Meter Meter = new("UMBFY.Umbraco.StarterKit.AssetPipeline", "1.0.0");
    private readonly Counter<long> _compileCounter = Meter.CreateCounter<long>("umbfy_asset_compilations");
    private readonly Counter<long> _publishCounter = Meter.CreateCounter<long>("umbfy_asset_publishes");

    public void RecordCompilation(TimeSpan duration, long cssBytes, bool success)
    {
        Interlocked.Increment(ref _compilations);
        Interlocked.Exchange(ref _lastCompileMs, (long)duration.TotalMilliseconds);
        Interlocked.Exchange(ref _lastCssBytes, cssBytes);
        if (!success)
        {
            Interlocked.Increment(ref _compilationFailures);
        }

        _compileCounter.Add(1, new KeyValuePair<string, object?>("success", success));
    }

    public void RecordAssetWrite(TimeSpan duration)
    {
        Interlocked.Exchange(ref _lastWriteMs, (long)duration.TotalMilliseconds);
    }

    public void RecordPublish(bool success)
    {
        Interlocked.Increment(ref _publishes);
        if (!success)
        {
            Interlocked.Increment(ref _publishFailures);
        }

        _publishCounter.Add(1, new KeyValuePair<string, object?>("success", success));
    }

    public void RecordRollback() => Interlocked.Increment(ref _rollbacks);

    public void RecordRecovery() => Interlocked.Increment(ref _recoveries);

    public void RecordCacheHit() => Interlocked.Increment(ref _cacheHits);

    public void RecordCacheMiss() => Interlocked.Increment(ref _cacheMisses);

    public void RecordCrossNodeInvalidation() => Interlocked.Increment(ref _crossNodeInvalidations);

    public AssetPipelineDiagnosticsSnapshot Snapshot() =>
        new(
            Compilations: Interlocked.Read(ref _compilations),
            CompilationFailures: Interlocked.Read(ref _compilationFailures),
            Publishes: Interlocked.Read(ref _publishes),
            PublishFailures: Interlocked.Read(ref _publishFailures),
            Rollbacks: Interlocked.Read(ref _rollbacks),
            Recoveries: Interlocked.Read(ref _recoveries),
            CacheHits: Interlocked.Read(ref _cacheHits),
            CacheMisses: Interlocked.Read(ref _cacheMisses),
            CrossNodeInvalidations: Interlocked.Read(ref _crossNodeInvalidations),
            LastCssBytes: Interlocked.Read(ref _lastCssBytes),
            LastCompileMilliseconds: Interlocked.Read(ref _lastCompileMs),
            LastWriteMilliseconds: Interlocked.Read(ref _lastWriteMs));
}

public sealed record AssetPipelineDiagnosticsSnapshot(
    long Compilations,
    long CompilationFailures,
    long Publishes,
    long PublishFailures,
    long Rollbacks,
    long Recoveries,
    long CacheHits,
    long CacheMisses,
    long CrossNodeInvalidations,
    long LastCssBytes,
    long LastCompileMilliseconds,
    long LastWriteMilliseconds);
