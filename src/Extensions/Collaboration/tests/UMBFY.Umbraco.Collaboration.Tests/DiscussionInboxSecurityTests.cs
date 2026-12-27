using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.Collaboration.Teamwork;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class DiscussionInboxSecurityTests
{
    [Fact]
    public void Mentions_take_precedence_over_reply_and_never_notify_sender()
    {
        Guid sender = Guid.NewGuid(), mentioned = Guid.NewGuid(), replied = Guid.NewGuid();
        IReadOnlyList<DiscussionNotificationRecipient> recipients = DiscussionNotificationRules.Deduplicate(sender,
            [new(sender, "mention"), new(mentioned, "reply"), new(mentioned, "mention"),
             new(mentioned, "mention"), new(replied, "reply"), new(Guid.Empty, "reply")]);
        Assert.Equal(2, recipients.Count);
        Assert.Contains(new DiscussionNotificationRecipient(mentioned, "mention"), recipients);
        Assert.Contains(new DiscussionNotificationRecipient(replied, "reply"), recipients);
    }

    [Fact]
    public async Task Inbox_uses_authenticated_recipient_filters_revoked_resources_before_paging_and_never_exposes_ids()
    {
        Guid recipient = Guid.NewGuid();
        DiscussionInboxItem denied = Item(4), first = Item(3), second = Item(2);
        Store store = new(recipient, [denied, first, second]);
        Access access = new(denied.Resource);
        DiscussionInboxController controller = Controller(store, access, recipient);
        OkObjectResult result = Assert.IsType<OkObjectResult>(await controller.List(take: 1));
        DiscussionInboxPage page = Assert.IsType<DiscussionInboxPage>(result.Value);
        Assert.Equal(first.Key, Assert.Single(page.Items).Key);
        Assert.Equal(first.Key, page.Next);
        Assert.Equal(recipient, store.LastRecipient);
        Assert.DoesNotContain(page.Items, item => item.Key == denied.Key);
        OkObjectResult count = Assert.IsType<OkObjectResult>(await controller.UnreadCount());
        Assert.Equal(2, Assert.IsType<DiscussionUnreadCount>(count.Value).Count);

        result = Assert.IsType<OkObjectResult>(await controller.List(after: page.Next, take: 1));
        page = Assert.IsType<DiscussionInboxPage>(result.Value);
        Assert.Equal(second.Key, Assert.Single(page.Items).Key);
        Assert.Null(page.Next);

        Assert.IsType<NotFoundResult>(await controller.Change(denied.Key, new("read")));
        Assert.Equal(0, store.Changes);
        Assert.IsType<NoContentResult>(await controller.Change(first.Key, new("read")));
        Assert.Equal(1, store.Changes);
        access.Denied = first.Resource;
        Assert.IsType<NotFoundResult>(await controller.Change(first.Key, new("dismiss")));
        Assert.Equal(1, store.Changes);
    }

    [Fact]
    public async Task Another_recipient_cannot_read_cursor_or_change_notification_and_anonymous_is_rejected()
    {
        Guid recipient = Guid.NewGuid();
        DiscussionInboxItem item = Item(1);
        Store store = new(recipient, [item]);
        Access access = new(null);
        DiscussionInboxController controller = Controller(store, access, Guid.NewGuid());
        Assert.IsType<NotFoundResult>(await controller.List(after: item.Key));
        Assert.IsType<NotFoundResult>(await controller.Change(item.Key, new("dismiss")));
        Assert.Equal(0, store.Changes);
        OkObjectResult result = Assert.IsType<OkObjectResult>(await controller.List());
        Assert.Empty(Assert.IsType<DiscussionInboxPage>(result.Value).Items);
        controller = Controller(store, access, null);
        Assert.IsType<UnauthorizedResult>(await controller.List());
        Assert.IsType<UnauthorizedResult>(await controller.Change(item.Key, new("read")));
    }

    private static DiscussionInboxItem Item(long id) =>
        new(id, Guid.NewGuid(), new("content", Guid.NewGuid()), Guid.NewGuid(), "mention", DateTime.UtcNow, false);

    private static DiscussionInboxController Controller(Store store, Access access, Guid? key) =>
        new(store, access, Threads(store.Items))
        {
            ControllerContext = new()
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(key.HasValue
                        ? new ClaimsIdentity([new Claim("sub", key.Value.ToString("D"))], "Test")
                        : new ClaimsIdentity()),
                },
            },
        };

    private static TestDiscussionStore Threads(IEnumerable<DiscussionInboxItem> items)
    {
        TestDiscussionStore threads = new();
        foreach (DiscussionInboxItem item in items)
            threads.Threads.Add(new(item.Resource, new(item.ThreadKey, Guid.NewGuid(), "Author", "Discussion",
                false, false, 1, DateTime.UtcNow, DateTime.UtcNow)));
        return threads;
    }

    [Fact]
    public async Task Inbox_denies_variant_restricted_notifications_before_count_and_mutation()
    {
        Guid recipient = Guid.NewGuid();
        DiscussionInboxItem hidden = Item(2), visible = Item(1);
        Store store = new(recipient, [hidden, visible]);
        TestDiscussionStore threads = Threads(store.Items);
        TestPropertyAccess fields = new();
        fields.Denied.Add(recipient);
        threads.Threads[0] = new(hidden.Resource, threads.Threads[0].Thread with
        {
            Property = new(fields.Key, "Title", "en-GB", "change-request", recipient, "Editor", "open"),
        });
        DiscussionInboxController controller = new(store, new Access(null), threads, properties: fields)
        { ControllerContext = PropertyDiscussionSecurityTests.Principal(recipient) };
        OkObjectResult list = Assert.IsType<OkObjectResult>(await controller.List(take: 1));
        Assert.Equal(visible.Key, Assert.Single(Assert.IsType<DiscussionInboxPage>(list.Value).Items).Key);
        OkObjectResult count = Assert.IsType<OkObjectResult>(await controller.UnreadCount());
        Assert.Equal(1, Assert.IsType<DiscussionUnreadCount>(count.Value).Count);
        Assert.IsType<NotFoundResult>(await controller.Change(hidden.Key, new("read")));
        Assert.Equal(0, store.Changes);
    }

    [Fact]
    public async Task Whole_page_variant_notifications_are_filtered_before_paging_and_count_and_rechecked_on_change()
    {
        Guid recipient = Guid.NewGuid();
        DiscussionInboxItem hidden = Item(3), visible = Item(2), legacy = Item(1);
        var inbox = new Store(recipient, [hidden, visible, legacy]);
        var threads = Threads(inbox.Items);
        var fields = new TestPropertyAccess { VariantCultures = ["en-GB", "ar-SA"] };
        fields.DeniedCultures.Add((recipient, "ar-SA"));
        threads.Threads[0] = new(hidden.Resource, threads.Threads[0].Thread with { ResourceCulture = "ar-SA" });
        threads.Threads[1] = new(visible.Resource, threads.Threads[1].Thread with { ResourceCulture = "en-GB" });
        var controller = new DiscussionInboxController(inbox, new Access(null), threads, properties: fields)
        { ControllerContext = PropertyDiscussionSecurityTests.Principal(recipient) };
        var page = Assert.IsType<DiscussionInboxPage>(Assert.IsType<OkObjectResult>(await controller.List(take: 1)).Value);
        Assert.Equal(visible.Key, Assert.Single(page.Items).Key);
        Assert.Equal("en-GB", page.Items[0].ResourceCulture);
        Assert.Equal(2, Assert.IsType<DiscussionUnreadCount>(Assert.IsType<OkObjectResult>(await controller.UnreadCount()).Value).Count);
        Assert.IsType<NotFoundResult>(await controller.Change(hidden.Key, new("read")));
        fields.DeniedCultures.Add((recipient, "en-GB"));
        Assert.IsType<NotFoundResult>(await controller.Change(visible.Key, new("read")));
        Assert.Equal(1, Assert.IsType<DiscussionUnreadCount>(Assert.IsType<OkObjectResult>(await controller.UnreadCount()).Value).Count);
        Assert.Equal(0, inbox.Changes);
    }

    [Fact]
    public async Task Obsolete_task_reminders_are_hidden_from_list_count_and_mutation()
    {
        Guid recipient = Guid.NewGuid(), threadKey = Guid.NewGuid();
        DiscussionResource resource = new("content", Guid.NewGuid());
        DiscussionThread thread = new(threadKey, Guid.NewGuid(), "Creator", "Task", false, false, 1,
            DateTime.UtcNow, DateTime.UtcNow, Task: new(recipient, "Editor", "open", "Task", "normal", "2026-12-28"));
        Guid key = EditorialTaskReminderRules.EventKey(thread, recipient, EditorialTaskReminderRules.DueSoon)!.Value;
        DiscussionInboxItem item = new(1, key, resource, threadKey, EditorialTaskReminderRules.DueSoon, DateTime.UtcNow, false);
        var store = new Store(recipient, [item]);
        var threads = new TestDiscussionStore();
        threads.Threads.Add(new(resource, thread));
        DiscussionInboxController controller = new(store, new Access(null), threads)
        { ControllerContext = PropertyDiscussionSecurityTests.Principal(recipient) };
        Assert.Single(Assert.IsType<DiscussionInboxPage>(Assert.IsType<OkObjectResult>(await controller.List()).Value).Items);

        foreach (var changed in new[]
        {
            thread with { Task = thread.Task! with { DueDate = "2026-12-29" } },
            thread with { Task = thread.Task! with { AssigneeKey = Guid.NewGuid() } },
            thread with { Resolved = true },
            thread with { Deleted = true },
        })
        {
            threads.Threads[0] = new(resource, changed);
            Assert.Empty(Assert.IsType<DiscussionInboxPage>(Assert.IsType<OkObjectResult>(await controller.List()).Value).Items);
            Assert.Equal(0, Assert.IsType<DiscussionUnreadCount>(Assert.IsType<OkObjectResult>(await controller.UnreadCount()).Value).Count);
            Assert.IsType<NotFoundResult>(await controller.Change(key, new("read")));
        }
        Assert.Equal(0, store.Changes);
    }

    private sealed class Access(DiscussionResource? denied) : IDiscussionResourceAccess
    {
        public DiscussionResource? Denied { get; set; } = denied;
        public Task<bool> CanAccessAsync(Guid actorKey, DiscussionResource resource, CancellationToken cancellationToken) =>
            Task.FromResult(resource != Denied);
    }

    private sealed class Store(Guid owner, IReadOnlyList<DiscussionInboxItem> items) : IDiscussionInboxStore
    {
        public IReadOnlyList<DiscussionInboxItem> Items => items;
        public Guid LastRecipient { get; private set; }
        public int Changes { get; private set; }

        public long? FindCursor(Guid recipient, Guid key) => Find(recipient, key)?.Id;
        public IReadOnlyList<DiscussionInboxItem> List(Guid recipient, long before, bool unreadOnly, int take)
        {
            LastRecipient = recipient;
            return recipient == owner ? items.Where(item => item.Id < before && (!unreadOnly || !item.Read)).Take(take).ToArray() : [];
        }

        public DiscussionInboxItem? Find(Guid recipient, Guid key) =>
            recipient == owner ? items.SingleOrDefault(item => item.Key == key) : null;

        public bool Change(Guid recipient, Guid key, string action)
        {
            Changes++;
            return Find(recipient, key) is not null;
        }
    }
}
