namespace UMBFY.Umbraco.MediaOrder.Services;

/// <summary>
/// Remembers when an editor or an installer last started changing content or media on this server, so background
/// index work can keep off the database while they do.
/// </summary>
/// <remarks>
/// <para>
/// Umbraco writes relations and similar rows after a save has committed, in a new transaction that reads before it
/// writes and takes no lock. On SQLite (WAL, deferred transactions) a commit by any other connection between that read
/// and that write makes the write fail with SQLITE_BUSY_SNAPSHOT on every retry, and Umbraco retries it as a transient
/// error for minutes: the save that started it appears to hang. The index job commits small writes often, so without
/// this it hit that window reliably, for example when a website was created soon after start-up.
/// </para>
/// <para>
/// The "-ing" notifications that mark activity are published at the start of each operation, before anything is
/// committed, so a job that checks <see cref="IsQuiet"/> before each write is already standing aside when that window
/// opens. SQLite sites run on a single server, which is the server whose saves are seen here.
/// </para>
/// </remarks>
public sealed class MediaOrderForegroundActivity
{
    /// <summary>How long after the last content or media change background index work waits before writing.</summary>
    public static readonly TimeSpan QuietPeriod = TimeSpan.FromSeconds(60);

    private readonly TimeProvider _time;
    private long _lastActivityTicks = long.MinValue;

    public MediaOrderForegroundActivity()
        : this(TimeProvider.System)
    {
    }

    internal MediaOrderForegroundActivity(TimeProvider time) => _time = time;

    /// <summary>Records that content or media is being changed now.</summary>
    public void Mark() => Interlocked.Exchange(ref _lastActivityTicks, _time.GetUtcNow().UtcTicks);

    /// <summary>True when nothing has been changed for at least <see cref="QuietPeriod"/>.</summary>
    public bool IsQuiet()
    {
        long last = Interlocked.Read(ref _lastActivityTicks);
        return last == long.MinValue || _time.GetUtcNow().UtcTicks - last >= QuietPeriod.Ticks;
    }
}
