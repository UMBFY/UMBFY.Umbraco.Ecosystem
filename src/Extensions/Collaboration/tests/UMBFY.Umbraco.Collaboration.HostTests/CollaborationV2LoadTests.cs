using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using NPoco;
using UMBFY.Umbraco.Collaboration.Teamwork;
using UMBFY.Umbraco.Collaboration.Teamwork.Persistence;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Infrastructure.Scoping;
using Xunit;
using Xunit.Abstractions;
using File = System.IO.File;

namespace UMBFY.Umbraco.Collaboration.HostTests;

/// <summary>Real SQL/SQLite storage workload, independent of the presence/SignalR soak.</summary>
[Collection(CollaborationHostCollection.Name)]
public sealed class CollaborationV2LoadTests(CollaborationHost host, ITestOutputHelper output)
{
    private const int PageSize = 50;
    private const string Notifications = "umbfyCollaborationNotifications";

    [Fact]
    public async Task Durable_workload_preserves_paging_retention_and_native_editing()
    {
        // Always run a bounded smoke workload in the normal host suite. The release job selects the larger profile.
        bool extended = Environment.GetEnvironmentVariable("COLLABORATION_V2_LOAD_EXTENDED") == "1";
        int rows = extended ? 600 : 120;
        int readers = extended ? 8 : 4;
        int rounds = extended ? 12 : 4;
        string provider = host.UsesSqlServer ? "sqlserver" : "sqlite";
        string? expectedProvider = Environment.GetEnvironmentVariable("COLLABORATION_V2_LOAD_EXPECT_PROVIDER");
        if (!string.IsNullOrEmpty(expectedProvider))
            Assert.Equal(expectedProvider, provider);
        using (IScope db = host.Get<IScopeProvider>().CreateScope(autoComplete: true))
            Assert.Equal(host.UsesSqlServer, db.Database.DatabaseType != DatabaseType.SQLite);

        var timings = new ConcurrentDictionary<string, ConcurrentBag<double>>(StringComparer.Ordinal);
        var actor = new DiscussionActor(Guid.NewGuid(), "Load author");
        var assignee = new DiscussionActor(Guid.NewGuid(), "Load assignee");
        Guid unrelated = Guid.NewGuid();
        IDiscussionStore discussions = host.Get<IDiscussionStore>();
        IEditorialTaskStore tasks = host.Get<IEditorialTaskStore>();
        IDiscussionInboxStore inbox = host.Get<IDiscussionInboxStore>();
        IDiscussionNotificationRetentionStore retention = host.Get<IDiscussionNotificationRetentionStore>();
        ActivityHistoryStore activity = host.Get<ActivityHistoryStore>();
        IContentService content = host.Get<IContentService>();
        IContent page = content.Create("Disposable load page", Constants.System.Root, host.PageType.Alias);
        Assert.True(content.Save(page).Success);
        DiscussionResource resource = new("content", page.Key);
        var threadKeys = new HashSet<Guid>();
        var taskKeys = new HashSet<Guid>();
        DateTime now = DateTime.UtcNow;
        // Artificial cutoff inside the normal 90-day retention window so the background worker cannot race the test.
        DateTime historyCutoff = now.AddDays(-10);
        DateTime notificationCutoff = now.AddDays(-90);
        bool passed = false;

        T Measure<T>(string operation, Func<T> action)
        {
            long start = Stopwatch.GetTimestamp();
            try { return action(); }
            finally { timings.GetOrAdd(operation, _ => new()).Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds); }
        }

        void MeasureAction(string operation, Action action) => Measure(operation, () => { action(); return true; });

        List<DiscussionInboxItem> ReadInbox()
        {
            List<DiscussionInboxItem> items = [];
            long before = long.MaxValue;
            for (int offset = 0; offset <= rows; offset += PageSize)
            {
                IReadOnlyList<DiscussionInboxItem> batch = Measure("inbox-page",
                    () => inbox.List(assignee.Key, before, false, PageSize));
                Assert.InRange(batch.Count, 0, PageSize);
                if (batch.Count == 0) break;
                Assert.All(batch, item => Assert.True(item.Id < before));
                before = batch[^1].Id;
                items.AddRange(batch);
            }
            Assert.Equal(items.Count, items.Select(x => x.Key).Distinct().Count());
            return items;
        }

        int HistoryCount()
        {
            long before = long.MaxValue;
            var ids = new HashSet<long>();
            for (int offset = 0; offset <= rows; offset += 100)
            {
                IReadOnlyList<ActivityHistoryRow> batch = Measure("history-page",
                    () => activity.List(before, new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc), null,
                        "content", "discussion-created", actor.Key));
                Assert.InRange(batch.Count, 0, 100);
                if (batch.Count == 0) break;
                foreach (ActivityHistoryRow item in batch)
                {
                    Assert.True(item.Id < before);
                    Assert.True(ids.Add(item.Id));
                    Assert.Equal(resource.Key, item.ResourceKey);
                }
                before = batch[^1].Id;
            }
            return ids.Count;
        }

        try
        {
            for (int i = 0; i < rows; i++)
            {
                DiscussionThread thread;
                if (i % 2 == 0)
                {
                    thread = Measure("task-create", () => tasks.CreateTask(resource, actor, "Synthetic load task",
                        new(assignee.Key, assignee.DisplayName, "open", $"Load task {i}", "normal", null),
                        [new(assignee.Key, "assignment")]));
                    Assert.True(taskKeys.Add(thread.ThreadKey));
                }
                else
                {
                    thread = Measure("discussion-create", () => discussions.CreateThread(resource, actor,
                        "Synthetic load discussion", [new(assignee.Key, "mention")]));
                }
                Assert.True(threadKeys.Add(thread.ThreadKey));
                Assert.NotNull(Measure("reply-create", () => discussions.AddReply(resource, thread.ThreadKey, actor, "Load reply")));
                MeasureAction("history-append", () => activity.Append(new ActivityHistoryRow
                {
                    ActorKey = actor.Key, ResourceKey = resource.Key, ResourceType = "content",
                    ThreadKey = thread.ThreadKey, EventType = "discussion-created",
                    CreatedUtc = i % 2 == 0 ? now.AddDays(-11) : now,
                }));
            }

            // Stable paging must return every expected identity exactly once, even at tied timestamps.
            var actualThreads = new HashSet<Guid>();
            for (int skip = 0; skip < rows; skip += PageSize)
            {
                DiscussionPage<DiscussionThread> batch = Measure("discussion-page",
                    () => discussions.ListThreads(resource, null, skip, PageSize));
                Assert.Equal(rows, batch.Total);
                Assert.InRange(batch.Items.Count, 1, PageSize);
                foreach (DiscussionThread item in batch.Items) Assert.True(actualThreads.Add(item.ThreadKey));
            }
            Assert.True(threadKeys.SetEquals(actualThreads));
            var actualTasks = new HashSet<Guid>();
            for (int skip = 0; skip < rows / 2; skip += PageSize)
            {
                IReadOnlyList<DiscussionCatalogCandidate> batch = Measure("task-page",
                    () => tasks.ListTasks(assignee.Key, "assigned", "active", null, null, skip, PageSize));
                Assert.InRange(batch.Count, 1, PageSize);
                foreach (DiscussionCatalogCandidate item in batch)
                {
                    Assert.Equal(resource, item.Resource);
                    Assert.True(actualTasks.Add(item.Thread.ThreadKey));
                }
            }
            Assert.True(taskKeys.SetEquals(actualTasks));
            Assert.Empty(tasks.ListTasks(unrelated, "all", null, null, null, 0, PageSize));
            Assert.Empty(inbox.List(unrelated, long.MaxValue, false, PageSize));
            List<DiscussionInboxItem> all = ReadInbox();
            Assert.Equal(rows, all.Count);
            Assert.True(threadKeys.SetEquals(all.Select(x => x.ThreadKey)));
            Assert.Equal(rows, HistoryCount());

            // Concurrent editors' independent read scopes; no writes during this phase to keep pagination deterministic.
            await Task.WhenAll(Enumerable.Range(0, readers).Select(reader => Task.Run(() =>
            {
                for (int round = 0; round < rounds; round++)
                {
                    int offset = ((reader + round) % ((rows + PageSize - 1) / PageSize)) * PageSize;
                    DiscussionPage<DiscussionThread> pageResult = Measure("concurrent-discussion-page",
                        () => discussions.ListThreads(resource, null, offset, PageSize));
                    Assert.Equal(rows, pageResult.Total);
                    Assert.All(pageResult.Items, item => Assert.Contains(item.ThreadKey, threadKeys));
                    Assert.NotEmpty(Measure("concurrent-task-page",
                        () => tasks.ListTasks(assignee.Key, "assigned", "active", null, null, 0, PageSize)));
                    Assert.NotEmpty(Measure("concurrent-inbox-page",
                        () => inbox.List(assignee.Key, long.MaxValue, false, PageSize)));
                    Guid threadKey = pageResult.Items[0].ThreadKey;
                    Assert.Single(Measure("reply-page", () => discussions.ListReplies(resource, threadKey, 0, PageSize))!.Items);
                }
            })));

            // Native save & publish with a populated Collaboration database; retain original success assertions.
            for (int i = 0; i < (extended ? 8 : 3); i++)
            {
                IContent native = content.Create($"Native load {i}", Constants.System.Root, host.PageType.Alias);
                Assert.True(Measure("native-save", () => content.Save(native)).Success);
                Assert.True(Measure("native-publish", () => content.Publish(native, ["*"])).Success);
                Assert.True(content.GetById(native.Key)!.Published);
            }

            // Backdate only the disposable recipient's notifications. Keep old unread and recent read items.
            using (IScope db = host.Get<IScopeProvider>().CreateScope())
            {
                db.Database.Execute($"UPDATE {Notifications} SET createdUtc = @0 WHERE recipientKey = @1",
                    notificationCutoff.AddDays(-1), assignee.Key);
                for (int i = 3; i < all.Count; i += 4)
                    db.Database.Execute($"UPDATE {Notifications} SET createdUtc = @0 WHERE recipientKey = @1 AND notificationKey = @2",
                        now, assignee.Key, all[i].Key);
                db.Complete();
            }
            var keep = new HashSet<Guid>();
            for (int i = 0; i < all.Count; i++)
            {
                Guid key = all[i].Key;
                if (i % 4 == 0) Assert.True(inbox.Change(assignee.Key, key, "read"));
                if (i % 4 == 1) Assert.True(inbox.Change(assignee.Key, key, "dismiss"));
                if (i % 4 == 2) keep.Add(key);
                if (i % 4 == 3)
                {
                    Assert.True(inbox.Change(assignee.Key, key, "read"));
                    keep.Add(key);
                }
            }
            bool exhausted = false;
            for (int batch = 0; batch < rows / 100 + 12; batch++)
            {
                int removed = Measure("notification-retention-batch", () => retention.DeleteExpired(notificationCutoff, 100));
                Assert.InRange(removed, 0, 100);
                if (removed == 0) { exhausted = true; break; }
            }
            Assert.True(exhausted, "Bounded retention did not converge.");
            Assert.True(keep.SetEquals(ReadInbox().Select(item => item.Key)));
            using (IScope db = host.Get<IScopeProvider>().CreateScope(autoComplete: true))
                Assert.Equal(keep.Count, db.Database.ExecuteScalar<int>(
                    $"SELECT COUNT(*) FROM {Notifications} WHERE recipientKey = @0", assignee.Key));
            Assert.Equal(rows, discussions.ListThreads(resource, null, 0, PageSize).Total);

            MeasureAction("history-retention-batch", () => activity.DeleteExpired(historyCutoff));
            Assert.Equal(rows - Math.Min(100, rows / 2), HistoryCount());
            for (int i = 0; i < rows / 100 + 2; i++)
                MeasureAction("history-retention-batch", () => activity.DeleteExpired(historyCutoff));
            Assert.Equal(rows / 2, HistoryCount());

            // Explicit resource cleanup keeps the shared test host isolated after the workload.
            Assert.True(Measure("native-delete-cleanup", () => content.Delete(page)).Success);
            Assert.Equal(0, discussions.ListThreads(resource, null, 0, PageSize).Total);
            Assert.Empty(ReadInbox());

            // Conservative hang/regression ceiling, not a production SLA or cross-run benchmark claim.
            foreach (var operation in timings)
                Assert.True(operation.Value.Max() < (operation.Key.StartsWith("native-", StringComparison.Ordinal) ? 30_000 : 15_000),
                    $"{operation.Key} exceeded the generous smoke ceiling.");
            passed = true;
        }
        finally
        {
            var result = new
            {
                provider, extended, rows, readers, rounds, passed,
                operations = timings.OrderBy(x => x.Key).Select(x =>
                {
                    double[] sorted = x.Value.Order().ToArray();
                    double Percentile(double p) => Math.Round(sorted[Math.Max(0, (int)Math.Ceiling(p * sorted.Length) - 1)], 2);
                    return new { operation = x.Key, count = sorted.Length, p50Ms = Percentile(.50), p95Ms = Percentile(.95),
                        maxMs = Percentile(1) };
                }).ToArray()
            };
            string json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
            output.WriteLine(json);
            string? evidence = Environment.GetEnvironmentVariable("COLLABORATION_V2_LOAD_EVIDENCE");
            if (!string.IsNullOrWhiteSpace(evidence))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(evidence))!);
                File.WriteAllText(evidence, json);
            }
        }
    }
}
