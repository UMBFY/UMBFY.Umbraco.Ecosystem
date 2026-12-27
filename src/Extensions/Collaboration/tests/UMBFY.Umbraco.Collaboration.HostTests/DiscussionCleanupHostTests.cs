using UMBFY.Umbraco.Collaboration.Teamwork;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Infrastructure.Scoping;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.HostTests;

/// <summary>What happens to discussions when Umbraco deletes the item, and who counts as an administrator.</summary>
[Collection(CollaborationHostCollection.Name)]
public sealed class DiscussionCleanupHostTests(CollaborationHost host)
{
    private readonly DiscussionActor _author = new(Guid.NewGuid(), "Author");
    private readonly Guid _reader = Guid.NewGuid();
    private readonly IContentService _content = host.Get<IContentService>();

    [Fact]
    public void DeletingAPage_RemovesItsDiscussions_AndThoseOfItsChildren()
    {
        IContent parent = Page(), child = Page(parent.Id), other = Page();
        Guid[] threads = [Discuss("content", parent.Key), Discuss("content", child.Key)];
        Guid kept = Discuss("content", other.Key);

        Assert.True(_content.Delete(parent).Success);

        Assert.All(threads, thread => Assert.Equal((0, 0, 0), Rows(thread)));
        Assert.Equal((1, 1, 1), Rows(kept));
    }

    [Fact]
    public async Task ThePageInTheRecycleBin_KeepsItsDiscussions_UntilTheBinIsEmptied()
    {
        IContent page = Page();
        Guid thread = Discuss("content", page.Key);
        Assert.True(_content.MoveToRecycleBin(page).Success);
        Assert.Equal((1, 1, 1), Rows(thread));
        Assert.True((await _content.EmptyRecycleBinAsync(Constants.Security.SuperUserKey)).Success);
        Assert.Equal((0, 0, 0), Rows(thread));
    }

    [Fact]
    public void DeletingMedia_RemovesItsDiscussions()
    {
        IMediaService media = host.Get<IMediaService>();
        IMedia folder = media.CreateMedia("Folder", Constants.System.Root, Constants.Conventions.MediaTypes.Folder);
        Assert.True(media.Save(folder).Success);
        Guid thread = Discuss("media", folder.Key);
        Guid sameKey = Discuss("content", folder.Key);
        Assert.True(media.Delete(folder).Success);
        Assert.Equal((0, 0, 0), Rows(thread));
        Assert.Equal((1, 1, 1), Rows(sameKey));
    }

    [Fact]
    public void MoreItemsThanOneStatementTakes_AreAllRemoved()
    {
        Guid[] keys = [.. Enumerable.Range(0, 2500).Select(_ => Guid.NewGuid())];
        Guid first = Discuss("content", keys[0]), last = Discuss("content", keys[^1]);
        Assert.Equal(2, host.Get<IDiscussionCleanupStore>().DeleteResources("content", keys));
        Assert.Equal(((0, 0, 0), (0, 0, 0)), (Rows(first), Rows(last)));
        Assert.Equal(0, host.Get<IDiscussionCleanupStore>().DeleteResources("content", []));
    }

    [Fact]
    public async Task OnlyAnActiveAdministrator_ManagesTheTasksOfOthers()
    {
        IUserService users = host.Get<IUserService>();
        IDiscussionResourceAccess access = host.Get<IDiscussionResourceAccess>();
        IUser editor = await CreateAsync(Constants.Security.EditorGroupKey), administrator = await CreateAsync(Constants.Security.AdminGroupKey);
        Assert.True(await access.CanManageTasksAsync(administrator.Key, default));
        Assert.False(await access.CanManageTasksAsync(editor.Key, default));
        Assert.False(await access.CanManageTasksAsync(Guid.NewGuid(), default));
        Assert.False(await access.CanManageTasksAsync(Guid.Empty, default));
        administrator.IsApproved = false;
        users.Save(administrator);
        Assert.False(await access.CanManageTasksAsync(administrator.Key, default));

        async Task<IUser> CreateAsync(Guid group)
        {
            string email = $"{Guid.NewGuid():N}@example.invalid";
            IUser user = users.CreateUserWithIdentity(email, email);
            user.AddGroup((await host.Get<IUserGroupService>().GetAsync(group))!.ToReadOnlyGroup());
            user.IsApproved = true;
            users.Save(user);
            return user;
        }
    }

    private IContent Page(int parent = Constants.System.Root)
    {
        IContent page = _content.Create("Page", parent, host.PageType.Alias);
        Assert.True(_content.Save(page).Success);
        return page;
    }

    /// <summary>One discussion with one reply and one notification.</summary>
    private Guid Discuss(string kind, Guid key)
    {
        IDiscussionStore store = host.Get<IDiscussionStore>();
        DiscussionThread thread = store.CreateThread(new(kind, key), _author, "Text", [new(_reader, "mention")]);
        Assert.NotNull(store.AddReply(new(kind, key), thread.ThreadKey, _author, "Reply"));
        return thread.ThreadKey;
    }

    private (int Threads, int Replies, int Notifications) Rows(Guid thread)
    {
        using IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        return (Count("umbfyCollaborationThreads"), Count("umbfyCollaborationComments"), Count("umbfyCollaborationNotifications"));

        int Count(string table) => scope.Database.ExecuteScalar<int>($"SELECT COUNT(*) FROM {table} WHERE threadKey = @0", thread);
    }
}
