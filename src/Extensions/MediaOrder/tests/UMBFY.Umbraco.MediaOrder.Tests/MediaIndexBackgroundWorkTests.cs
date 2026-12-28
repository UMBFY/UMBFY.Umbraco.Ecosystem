using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.Persistence;
using UMBFY.Umbraco.MediaOrder.Services;
using Umbraco.Cms.Core.DistributedLocking.Exceptions;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Xunit;
using static UMBFY.Umbraco.MediaOrder.Tests.MediaImportServiceTests;

namespace UMBFY.Umbraco.MediaOrder.Tests;

/// <summary>
/// The index job is background work and must keep off the database while content or media is being changed. On
/// SQLite, one of its commits landing inside Umbraco's after-save relations write made that write fail with
/// SQLITE_BUSY_SNAPSHOT on every retry, and creating a website appeared to hang for many minutes.
/// </summary>
public sealed class MediaIndexBackgroundWorkTests
{
    [Fact]
    public void UmbracoLockTimeouts_AreContention()
    {
        Assert.True(MediaOrderDatabaseContention.IsContention(new DistributedWriteLockTimeoutException(-334)));
        Assert.True(MediaOrderDatabaseContention.IsContention(new DistributedReadLockTimeoutException(-334)));
        Assert.True(MediaOrderDatabaseContention.IsContention(
            new InvalidOperationException("wrapped", new DistributedWriteLockTimeoutException(-334))));
        Assert.True(MediaOrderDatabaseContention.IsContention(
            new AggregateException(new InvalidOperationException(), new DistributedWriteLockTimeoutException(-334))));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(6, true)]
    [InlineData(19, false)] // SQLITE_CONSTRAINT: a real error, not a busy database.
    public void SqliteErrors_AreContentionOnlyWhenBusyOrLocked(int code, bool expected) =>
        Assert.Equal(expected, MediaOrderDatabaseContention.IsContention(new Microsoft.Data.Sqlite.SqliteException(code)));

    [Fact]
    public void OrdinaryFailures_AreNotContention()
    {
        Assert.False(MediaOrderDatabaseContention.IsContention(new InvalidOperationException("broken item")));
        Assert.False(MediaOrderDatabaseContention.IsContention(new IOException("file missing")));
        Assert.False(MediaOrderDatabaseContention.IsContention(null));
    }

    [Fact]
    public async Task ARunStartingSoonAfterAnEdit_DoesNotTouchTheDatabase()
    {
        var run = new Run(_ => null);
        run.Activity.Mark();
        run.Clock.Advance(TimeSpan.FromSeconds(59));

        await run.Service.RunOnceAsync();

        Assert.Equal(0, run.IndexAttempts);
        Assert.Equal(0, run.MetaReads);
        Assert.Empty(run.MetaWrites);
    }

    [Fact]
    public async Task ARunResumes_OnceTheSiteHasBeenQuietForTheQuietPeriod()
    {
        var run = new Run(_ => null);
        run.Activity.Mark();
        run.Clock.Advance(MediaOrderForegroundActivity.QuietPeriod);

        await run.Service.RunOnceAsync();

        Assert.Equal(Run.MediaCount, run.IndexAttempts);
    }

    [Fact]
    public async Task AnEditDuringARebuild_StopsItBeforeTheNextWrite_WithoutSkippingThePage()
    {
        Run? run = null;
        run = new Run(attempt =>
        {
            if (attempt == 1)
                run!.Activity.Mark(); // an editor starts saving while the first item is being indexed
            return null;
        });

        await run.Service.RunOnceAsync();

        Assert.Equal(1, run.IndexAttempts);
        Assert.Empty(run.MetaWrites); // the page is not advanced, and no "last success" is written
    }

    [Fact]
    public async Task AnIdleRun_WritesNothing()
    {
        var run = new Run(_ => null, rebuildState: MediaIndexRebuildState.Complete);

        await run.Service.RunOnceAsync();

        Assert.Empty(run.MetaWrites);
    }

    [Fact]
    public async Task RebuildStopsAtTheFirstBusyDatabase_AndWritesNothingMore()
    {
        var run = new Run(_ => throw new DistributedWriteLockTimeoutException(-334));

        await run.Service.RunOnceAsync();

        Assert.Equal(1, run.IndexAttempts);
        Assert.Empty(run.MetaWrites);
    }

    [Fact]
    public async Task ABrokenItem_StillDoesNotStopTheRebuild()
    {
        var run = new Run(attempt => attempt == 1 ? throw new InvalidOperationException("broken item") : null);

        await run.Service.RunOnceAsync();

        Assert.Equal(Run.MediaCount, run.IndexAttempts);
        Assert.Contains(MediaOrderPersistenceConstants.MetaRebuildState, run.MetaWrites);
    }

    private sealed class Run
    {
        public const int MediaCount = 3;

        public Run(Func<int, Exception?> onIndex, string rebuildState = MediaIndexRebuildState.Running)
        {
            Activity = new MediaOrderForegroundActivity(Clock);

            IMedia[] media = [.. Enumerable.Range(0, MediaCount).Select(_ =>
            {
                Guid key = Guid.NewGuid();
                return Fake<IMedia>.Create((m, _) => m.Name == "get_Key" ? key : null);
            })];

            IMediaMetadataStore store = Fake<IMediaMetadataStore>.Create((m, a) =>
            {
                switch (m.Name)
                {
                    case nameof(IMediaMetadataStore.GetMetaAsync):
                        MetaReads++;
                        string key = (string)a![0]!;
                        return Task.FromResult(key == MediaOrderPersistenceConstants.MetaRebuildState ? rebuildState : null);
                    case nameof(IMediaMetadataStore.SetMetaAsync):
                        MetaWrites.Add((string)a![0]!);
                        return Task.CompletedTask;
                    case nameof(IMediaMetadataStore.GetKeysNotIndexedSinceAsync):
                        return Task.FromResult<IReadOnlyList<Guid>>([]);
                    case nameof(IMediaMetadataStore.GetHashPendingAsync):
                        return Task.FromResult<IReadOnlyList<Persistence.Dtos.MediaMetadataIndexDto>>([]);
                    default:
                        return null;
                }
            });

            IMediaImportStore imports = Fake<IMediaImportStore>.Create((m, _) =>
                m.Name == nameof(IMediaImportStore.HasRunningImportAsync) ? Task.FromResult(false) : null);

            IMediaMetadataIndexService index = Fake<IMediaMetadataIndexService>.Create((m, _) =>
            {
                if (m.Name == nameof(IMediaMetadataIndexService.ProcessHashQueueAsync))
                    return Task.FromResult(0);
                if (m.Name != nameof(IMediaMetadataIndexService.IndexMediaAsync))
                    return null;
                IndexAttempts++;
                return onIndex(IndexAttempts) is { } failure ? Task.FromException(failure) : Task.CompletedTask;
            });

            IMediaService mediaService = Fake<IMediaService>.Create((m, a) =>
            {
                if (m.Name != nameof(IMediaService.GetPagedDescendants))
                    return null;
                a![3] = (long)MediaCount;
                return media;
            });

            Service = new MediaIndexMaintenanceService(
                store,
                imports,
                index,
                mediaService,
                Options.Create(new MediaOrderOptions()),
                NullLogger<MediaIndexMaintenanceService>.Instance,
                Activity);
        }

        public ManualClock Clock { get; } = new();

        public MediaOrderForegroundActivity Activity { get; }

        public int MetaReads { get; private set; }

        public MediaIndexMaintenanceService Service { get; }

        public int IndexAttempts { get; private set; }

        public List<string> MetaWrites { get; } = [];
    }
}

internal sealed class ManualClock : TimeProvider
{
    private DateTimeOffset _now = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
