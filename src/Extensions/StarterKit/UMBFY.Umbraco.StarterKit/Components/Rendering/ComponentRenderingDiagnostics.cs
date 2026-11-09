namespace UMBFY.Umbraco.StarterKit.Components.Rendering;

/// <summary>
/// Process-local rendering counters.
/// </summary>
public sealed class ComponentRenderingDiagnostics
{
    private long _renders;
    private long _failures;
    private long _lastMs;
    private long _lastHtmlBytes;

    public void RecordRender(TimeSpan duration, bool success, long htmlHintBytes)
    {
        Interlocked.Increment(ref _renders);
        if (!success)
        {
            Interlocked.Increment(ref _failures);
        }

        Interlocked.Exchange(ref _lastMs, (long)duration.TotalMilliseconds);
        Interlocked.Exchange(ref _lastHtmlBytes, htmlHintBytes);
    }

    public ComponentRenderingDiagnosticsSnapshot Snapshot() =>
        new(
            Interlocked.Read(ref _renders),
            Interlocked.Read(ref _failures),
            Interlocked.Read(ref _lastMs),
            Interlocked.Read(ref _lastHtmlBytes));
}

public sealed record ComponentRenderingDiagnosticsSnapshot(
    long Renders,
    long Failures,
    long LastRenderMilliseconds,
    long LastHtmlHintBytes);
