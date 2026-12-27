using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.Collaboration.Teamwork;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class DiscussionAssigneeDirectoryTests
{
    private static readonly DiscussionResource Resource = new("content", Guid.NewGuid());
    private const int MaximumChecks = 1000;
    private readonly Guid _sender = Guid.NewGuid();
    private readonly Access _access = new();

    [Fact]
    public async Task Lists_active_users_with_access_and_their_groups_without_a_search()
    {
        IUser ann = User("Ann", "Translators", "Editors"), bob = User("Bob", "Editors"), cat = User("Cat"),
            dan = User("Dan"), eve = User("Eve");
        _access.Denied.Add(bob.Key);
        Set(cat, nameof(IUser.IsApproved), false);
        Set(dan, nameof(IUser.IsLockedOut), true);

        DiscussionAssigneePage page = await Browse([ann, bob, cat, dan, eve, User("Me", _sender)]);

        Assert.Equal([ann.Key, eve.Key], page.Items.Select(item => item.Key));
        Assert.Equal(["Editors", "Translators"], page.Items[0].UserGroups);
        Assert.Empty(page.Items[1].UserGroups);
        Assert.Null(page.Next);
        Assert.False(page.Truncated);
    }

    [Fact]
    public async Task Users_who_cannot_read_the_field_language_are_left_out()
    {
        IUser ann = User("Ann"), bob = User("Bob");
        DiscussionAssigneePage page = await Browse([ann, bob], canRead: key => key != ann.Key);
        Assert.Equal(bob.Key, Assert.Single(page.Items).Key);
    }

    [Fact]
    public async Task Paging_crosses_batches_and_never_points_at_a_hidden_user()
    {
        IUser[] all = Enumerable.Range(0, 230).Select(i => User($"User {i:000}")).ToArray();
        foreach (IUser hidden in all.Where((_, i) => i % 3 == 0))
            _access.Denied.Add(hidden.Key);
        Guid[] expected = all.Where((_, i) => i % 3 != 0).Select(user => user.Key).ToArray();

        List<Guid> seen = [];
        Guid? next = null;
        do
        {
            DiscussionAssigneePage page = await Browse(all, after: next, take: 25);
            seen.AddRange(page.Items.Select(item => item.Key));
            next = page.Next;
            Assert.True(next is null || !_access.Denied.Contains(next.Value));
        } while (next is not null);

        Assert.Equal(expected, seen);
    }

    [Fact]
    public async Task No_next_page_is_announced_when_only_hidden_users_follow()
    {
        IUser ann = User("Ann"), bob = User("Bob");
        _access.Denied.Add(bob.Key);
        Assert.Null((await Browse([ann, bob], take: 1)).Next);
    }

    [Fact]
    public async Task A_match_on_a_hidden_login_name_is_not_returned()
    {
        // The Umbraco filter also matches user names and email addresses, so it may return either user.
        IUser ann = User("Ann"), bob = User("Bob");
        DiscussionAssigneePage page = await Browse([ann, bob], search: "ANN");
        Assert.Equal(ann.Key, Assert.Single(page.Items).Key);
    }

    [Fact]
    public async Task A_large_directory_stops_at_the_check_limit()
    {
        IUser[] all = Enumerable.Range(0, MaximumChecks + 50).Select(i => User($"User {i:0000}")).ToArray();
        foreach (IUser user in all)
            _access.Denied.Add(user.Key);
        DiscussionAssigneePage page = await Browse(all);
        Assert.Empty(page.Items);
        Assert.Null(page.Next);
        Assert.True(page.Truncated);
        Assert.Equal(MaximumChecks, _access.Checks);
    }

    [Fact]
    public async Task Endpoint_needs_access_to_the_item_and_the_field_and_valid_input()
    {
        TestResourceAccess resources = new();
        TestPropertyAccess fields = new();
        IUser ann = User("Ann", "Editors"), bob = User("Bob");
        DiscussionsController controller = new(new TestDiscussionStore(), resources,
            new UmbracoDiscussionMentionDirectory(Users([ann, bob]), resources), null, fields)
        { ControllerContext = PropertyDiscussionSecurityTests.Principal(_sender) };

        fields.Denied.Add(bob.Key);
        DiscussionAssigneePage all = Page(await controller.Assignees(Resource.Kind, Resource.Key));
        Assert.Equal([ann.Key, bob.Key], all.Items.Select(item => item.Key));
        DiscussionAssigneePage field = Page(await controller.Assignees(Resource.Kind, Resource.Key, propertyAlias: "title", culture: "en-GB"));
        Assert.Equal(ann.Key, Assert.Single(field.Items).Key);

        Assert.IsType<NotFoundResult>(await controller.Assignees(Resource.Kind, Resource.Key, propertyAlias: "missing", culture: "en-GB"));
        Assert.IsType<NotFoundResult>(await controller.Assignees(Resource.Kind, Resource.Key, threadKey: Guid.NewGuid()));
        Assert.IsType<BadRequestObjectResult>(await controller.Assignees(Resource.Kind, Resource.Key, culture: "en-GB"));
        Assert.IsType<BadRequestObjectResult>(await controller.Assignees(Resource.Kind, Resource.Key, new string('a', 81)));
        Assert.IsType<BadRequestObjectResult>(await controller.Assignees(Resource.Kind, Resource.Key, take: 10_000));

        DiscussionsController denied = new(new TestDiscussionStore(), new Access { Denied = { _sender } },
            new UmbracoDiscussionMentionDirectory(Users([ann]), _access), null, fields)
        { ControllerContext = PropertyDiscussionSecurityTests.Principal(_sender) };
        Assert.IsType<NotFoundResult>(await denied.Assignees(Resource.Kind, Resource.Key));
    }

    [Fact]
    public async Task Administrator_is_not_offered_the_creator_of_a_field_request_but_is_for_a_task()
    {
        TestResourceAccess resources = new();
        resources.Administrators.Add(_sender);
        TestPropertyAccess fields = new();
        TestDiscussionStore store = new();
        IUser creator = User("Creator"), other = User("Other");
        DiscussionThread request = store.CreateThread(Resource, new(creator.Key, "Creator"), "Request", [],
            new(fields.Key, "Title", "en-GB", "change-request", other.Key, "Other", "open"));
        DiscussionThread task = store.CreateTask(Resource, new(creator.Key, "Creator"), "Task", new(other.Key, "Other", "open"), []);
        DiscussionsController controller = new(store, resources,
            new UmbracoDiscussionMentionDirectory(Users([creator, other]), resources), null, fields)
        { ControllerContext = PropertyDiscussionSecurityTests.Principal(_sender) };

        Assert.Equal([other.Key], Page(await controller.Assignees(Resource.Kind, Resource.Key, threadKey: request.ThreadKey)).Items.Select(item => item.Key));
        Assert.Equal([creator.Key, other.Key], Page(await controller.Assignees(Resource.Kind, Resource.Key, threadKey: task.ThreadKey)).Items.Select(item => item.Key));
    }

    private static DiscussionAssigneePage Page(IActionResult result) =>
        Assert.IsType<DiscussionAssigneePage>(Assert.IsType<OkObjectResult>(result).Value);

    private Task<DiscussionAssigneePage> Browse(IUser[] users, string search = "", Guid? after = null, int take = 25,
        Func<Guid, bool>? canRead = null) =>
        new UmbracoDiscussionMentionDirectory(Users(users), _access).BrowseAssigneesAsync(_sender, Resource, search, after, take,
            (key, _) => Task.FromResult(canRead?.Invoke(key) ?? true), CancellationToken.None);

    private static IUserService Users(IUser[] users)
    {
        IUserService service = DispatchProxy.Create<IUserService, Stub>();
        ((Stub)(object)service).Users = users;
        return service;
    }

    private static IUser User(string name, params string[] groups) => User(name, Guid.NewGuid(), groups);

    private static IUser User(string name, Guid key, params string[] groups)
    {
        IUser user = DispatchProxy.Create<IUser, Stub>();
        Set(user, nameof(IUser.Name), name);
        Set(user, nameof(IUser.Key), key);
        Set(user, nameof(IUser.IsApproved), true);
        Set(user, nameof(IUser.IsLockedOut), false);
        Set(user, nameof(IUser.Groups), groups.Select(group =>
        {
            IReadOnlyUserGroup item = DispatchProxy.Create<IReadOnlyUserGroup, Stub>();
            Set(item, nameof(IReadOnlyUserGroup.Name), group);
            return item;
        }).ToArray());
        return user;
    }

    private static void Set(object target, string property, object value) => ((Stub)target).Values["get_" + property] = value;

    /// <summary>The Umbraco interfaces have far more members than these tests use.</summary>
    public class Stub : DispatchProxy
    {
        public Dictionary<string, object> Values { get; } = [];
        public IUser[] Users { get; set; } = [];

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (Values.TryGetValue(method!.Name, out object? value))
                return value;
            if (method.Name != nameof(IUserService.GetAll))
                throw new NotSupportedException(method.Name);
            args![2] = (long)Users.Length;
            return Users.Skip((int)((long)args[0]! * (int)args[1]!)).Take((int)args[1]!);
        }
    }

    private sealed class Access : IDiscussionResourceAccess
    {
        public HashSet<Guid> Denied { get; } = [];
        public int Checks { get; private set; }

        public Task<bool> CanAccessAsync(Guid actorKey, DiscussionResource resource, CancellationToken cancellationToken)
        {
            Checks++;
            return Task.FromResult(!Denied.Contains(actorKey));
        }
    }
}
