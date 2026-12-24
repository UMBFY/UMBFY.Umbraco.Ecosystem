using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.Persistence;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.MediaOrder.Services;

/// <summary>Index state for the Insights "Index health" panel.</summary>
public sealed class MediaIndexHealth
{
    public required bool Enabled { get; init; }

    /// <summary><c>Pending</c> (queued), <c>Running</c> or <c>Complete</c>.</summary>
    public required string RebuildState { get; init; }

    public long Processed { get; init; }

    public long Total { get; init; }

    public DateTime? StartedUtc { get; init; }

    public DateTime? CompletedUtc { get; init; }

    public long Files { get; init; }

    public long Folders { get; init; }

    public long HashPending { get; init; }

    public long Failed { get; init; }

    /// <summary>Rows indexed by an earlier preview without a path (visible to root users only until rebuilt).</summary>
    public long WithoutPath { get; init; }

    public DateTime? LastIndexedUtc { get; init; }

    /// <summary>True when the last rebuild finished and no hashing is outstanding.</summary>
    public bool IsComplete => RebuildState == MediaIndexRebuildState.Complete && HashPending == 0 && WithoutPath == 0;
}

public static class MediaIndexRebuildState
{
    public const string Pending = "Pending";
    public const string Running = "Running";
    public const string Complete = "Complete";
}

public interface IMediaIndexMaintenanceService
{
    Task<MediaIndexHealth> GetStatusAsync(CancellationToken cancellationToken = default);

    /// <summary>Queues a full rebuild; the background job starts it on its next run.</summary>
    Task RequestRebuildAsync(Guid requestedBy, CancellationToken cancellationToken = default);

    /// <summary>One time-boxed run: rebuild step(s), stale-row reconciliation, then the hashing queue.</summary>
    Task RunOnceAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Keeps the metadata index complete. A site that installs or upgrades the package gets a full rebuild automatically
/// (no rebuild state yet), so existing media appear in Collections and Insights without being saved again.
/// Runs only from <see cref="Indexing.MediaOrderIndexJob"/> on the scheduling server; state lives in the shared
/// database, so another node takes over after a restart or failover.
/// </summary>
public sealed class MediaIndexMaintenanceService : IMediaIndexMaintenanceService
{
    private static readonly TimeSpan RunBudget = TimeSpan.FromSeconds(20);

    // An import abandoned in a closed tab stays "Running"; after this long it no longer pauses the job.
    private static readonly TimeSpan ImportPauseWindow = TimeSpan.FromMinutes(30);

    private readonly IMediaMetadataStore _store;
    private readonly IMediaImportStore _imports;
    private readonly IMediaMetadataIndexService _index;
    private readonly IMediaService _mediaService;
    private readonly MediaOrderOptions _options;
    private readonly ILogger<MediaIndexMaintenanceService> _logger;
    private readonly MediaOrderForegroundActivity _activity;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public MediaIndexMaintenanceService(
        IMediaMetadataStore store,
        IMediaImportStore imports,
        IMediaMetadataIndexService index,
        IMediaService mediaService,
        IOptions<MediaOrderOptions> options,
        ILogger<MediaIndexMaintenanceService> logger,
        MediaOrderForegroundActivity activity)
    {
        _activity = activity;
        _store = store;
        _imports = imports;
        _index = index;
        _mediaService = mediaService;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<MediaIndexHealth> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        MediaIndexHealthCounts counts = await _store.GetHealthCountsAsync(cancellationToken).ConfigureAwait(false);
        string state = await _store.GetMetaAsync(MediaOrderPersistenceConstants.MetaRebuildState, cancellationToken).ConfigureAwait(false)
                       ?? MediaIndexRebuildState.Pending;

        return new MediaIndexHealth
        {
            Enabled = _options.MetadataIndexingEnabled,
            RebuildState = state,
            Processed = await GetLongAsync(MediaOrderPersistenceConstants.MetaRebuildProcessed, cancellationToken).ConfigureAwait(false),
            Total = await GetLongAsync(MediaOrderPersistenceConstants.MetaRebuildTotal, cancellationToken).ConfigureAwait(false),
            StartedUtc = await GetDateAsync(MediaOrderPersistenceConstants.MetaRebuildStartedUtc, cancellationToken).ConfigureAwait(false),
            CompletedUtc = await GetDateAsync(MediaOrderPersistenceConstants.MetaRebuildCompletedUtc, cancellationToken).ConfigureAwait(false),
            Files = counts.Files,
            Folders = counts.Folders,
            HashPending = counts.HashPending,
            Failed = counts.Failed,
            WithoutPath = counts.WithoutPath,
            LastIndexedUtc = counts.LastIndexedUtc,
        };
    }

    public async Task RequestRebuildAsync(Guid requestedBy, CancellationToken cancellationToken = default)
    {
        await _store.SetMetaAsync(MediaOrderPersistenceConstants.MetaRebuildState, MediaIndexRebuildState.Pending, cancellationToken).ConfigureAwait(false);
        await _store.SetMetaAsync(MediaOrderPersistenceConstants.MetaRebuildRequestedBy, requestedBy.ToString("D"), cancellationToken).ConfigureAwait(false);
        _logger.LogInformation("Media Order index rebuild requested by user {UserKey}", requestedBy);
    }

    public async Task RunOnceAsync(CancellationToken cancellationToken = default)
    {
        if (!_options.MetadataIndexingEnabled)
            return;

        // Content or media is being changed: stay off the database until it has been quiet for a while, or a commit
        // here can make Umbraco's own after-save writes fail and retry for minutes (see MediaOrderForegroundActivity).
        if (!_activity.IsQuiet())
            return;

        // A previous run still working (slow storage): skip rather than overlap.
        if (!await _gate.WaitAsync(0, cancellationToken).ConfigureAwait(false))
            return;

        try
        {
            // Let a folder import have the database; new items are hashed on the first run after it finishes.
            if (await _imports.HasRunningImportAsync(DateTime.UtcNow - ImportPauseWindow, cancellationToken).ConfigureAwait(false))
                return;

            var clock = Stopwatch.StartNew();
            string? state = await _store.GetMetaAsync(MediaOrderPersistenceConstants.MetaRebuildState, cancellationToken).ConfigureAwait(false);

            bool worked = false;
            while ((state is null or MediaIndexRebuildState.Pending or MediaIndexRebuildState.Running)
                   && clock.Elapsed < RunBudget
                   && _activity.IsQuiet())
            {
                state = await RebuildStepAsync(state, cancellationToken).ConfigureAwait(false);
                worked = true;
            }

            int hashBudget = Math.Max(1, _options.IndexBatchSize);
            while (clock.Elapsed < RunBudget && _activity.IsQuiet())
            {
                int hashed = await _index.ProcessHashQueueAsync(hashBudget, cancellationToken).ConfigureAwait(false);
                if (hashed == 0)
                    break;
                worked = true;
            }

            // Only after a run that did something: an idle run every 30 seconds writes nothing, so a quiet site sees
            // no background commits at all.
            if (worked && _activity.IsQuiet())
            {
                await _store.SetMetaAsync(
                        MediaOrderPersistenceConstants.MetaLastIndexSuccessUtc,
                        DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                        cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (MediaOrderDatabaseContention.IsContention(ex))
        {
            // Another writer has the database (a website being created, media being saved). Give it back at once and
            // write nothing, not even the error below: on SQLite, every further attempt holds a read lock that keeps
            // that writer from finishing. The next run carries on from the saved page.
            _logger.LogInformation(
                "Media Order index maintenance paused because the database is busy with other writes; it resumes on its next run");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order index job failed; it will retry on its next run");
            try
            {
                await _store.SetMetaAsync(MediaOrderPersistenceConstants.MetaLastIndexError, ex.GetType().Name, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception recordError) when (recordError is not OperationCanceledException)
            {
                _logger.LogDebug(recordError, "Media Order could not record the index job failure");
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<string> RebuildStepAsync(string? state, CancellationToken cancellationToken)
    {
        if (state is null or MediaIndexRebuildState.Pending)
        {
            await _store.SetMetaAsync(MediaOrderPersistenceConstants.MetaRebuildState, MediaIndexRebuildState.Running, cancellationToken).ConfigureAwait(false);
            await _store.SetMetaAsync(MediaOrderPersistenceConstants.MetaRebuildPage, "0", cancellationToken).ConfigureAwait(false);
            await _store.SetMetaAsync(MediaOrderPersistenceConstants.MetaRebuildProcessed, "0", cancellationToken).ConfigureAwait(false);
            await _store.SetMetaAsync(MediaOrderPersistenceConstants.MetaRebuildCompletedUtc, null, cancellationToken).ConfigureAwait(false);
            await _store.SetMetaAsync(
                    MediaOrderPersistenceConstants.MetaRebuildStartedUtc,
                    DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                    cancellationToken)
                .ConfigureAwait(false);
            _logger.LogInformation("Media Order index rebuild started");
        }

        long page = await GetLongAsync(MediaOrderPersistenceConstants.MetaRebuildPage, cancellationToken).ConfigureAwait(false);
        long processed = await GetLongAsync(MediaOrderPersistenceConstants.MetaRebuildProcessed, cancellationToken).ConfigureAwait(false);
        int pageSize = Math.Clamp(_options.IndexBatchSize, 10, 500);

        IMedia[] items = _mediaService
            .GetPagedDescendants(Constants.System.Root, page, pageSize, out long total)
            .ToArray();

        foreach (IMedia media in items)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Someone started changing content or media: stop before the next write. The page is not advanced, so the
            // next run starts this page again (indexing an item twice is harmless).
            if (!_activity.IsQuiet())
                return MediaIndexRebuildState.Running;

            try
            {
                await _index.IndexMediaAsync(media, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException && !MediaOrderDatabaseContention.IsContention(ex))
            {
                // One bad item must not stop the rebuild; it is counted under "failed" via its error code next time.
                // A busy database is not a bad item: that ends the run (see RunOnceAsync) instead of trying the next.
                _logger.LogWarning(ex, "Media Order could not index media {MediaKey} during rebuild", media.Key);
            }
        }

        processed += items.Length;
        page++;
        await _store.SetMetaAsync(MediaOrderPersistenceConstants.MetaRebuildPage, page.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);
        await _store.SetMetaAsync(MediaOrderPersistenceConstants.MetaRebuildProcessed, processed.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);
        await _store.SetMetaAsync(MediaOrderPersistenceConstants.MetaRebuildTotal, total.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);

        if (items.Length > 0 && page * pageSize < total)
            return MediaIndexRebuildState.Running;

        await ReconcileStaleRowsAsync(cancellationToken).ConfigureAwait(false);
        await _store.SetMetaAsync(MediaOrderPersistenceConstants.MetaRebuildState, MediaIndexRebuildState.Complete, cancellationToken).ConfigureAwait(false);
        await _store.SetMetaAsync(
                MediaOrderPersistenceConstants.MetaRebuildCompletedUtc,
                DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                cancellationToken)
            .ConfigureAwait(false);
        _logger.LogInformation("Media Order index rebuild completed: {Processed} media items visited", processed);
        return MediaIndexRebuildState.Complete;
    }

    /// <summary>
    /// Rows not visited by this rebuild either belong to media deleted while the package was off (removed) or were
    /// skipped because the tree changed while it was paged (re-indexed). Never deletes a row whose media still exists.
    /// </summary>
    private async Task ReconcileStaleRowsAsync(CancellationToken cancellationToken)
    {
        DateTime? started = await GetDateAsync(MediaOrderPersistenceConstants.MetaRebuildStartedUtc, cancellationToken).ConfigureAwait(false);
        if (started is null)
            return;

        int removed = 0;
        for (int round = 0; round < 1000; round++)
        {
            IReadOnlyList<Guid> keys = await _store.GetKeysNotIndexedSinceAsync(started.Value, 200, cancellationToken).ConfigureAwait(false);
            if (keys.Count == 0)
                break;

            Dictionary<Guid, IMedia> existing = _mediaService.GetByIds(keys).ToDictionary(m => m.Key);
            foreach (Guid key in keys)
            {
                if (existing.TryGetValue(key, out IMedia? media))
                {
                    await _index.IndexMediaAsync(media, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    await _store.DeleteByMediaKeyAsync(key, cancellationToken).ConfigureAwait(false);
                    removed++;
                }
            }
        }

        if (removed > 0)
            _logger.LogInformation("Media Order removed {Count} index rows for media that no longer exist", removed);
    }

    private async Task<long> GetLongAsync(string key, CancellationToken cancellationToken) =>
        long.TryParse(await _store.GetMetaAsync(key, cancellationToken).ConfigureAwait(false), NumberStyles.Integer, CultureInfo.InvariantCulture, out long value)
            ? value
            : 0;

    private async Task<DateTime?> GetDateAsync(string key, CancellationToken cancellationToken) =>
        DateTime.TryParse(
            await _store.GetMetaAsync(key, cancellationToken).ConfigureAwait(false),
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out DateTime value)
            ? value
            : null;
}
