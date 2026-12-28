using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.Collaboration.Teamwork;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class DiscussionSecurityTests
{
    [Theory]
    [InlineData("content", true)]
    [InlineData("media", true)]
    [InlineData("element", false)]
    [InlineData("0", false)]
    [InlineData("Content", false)]
    public void Anchors_only_support_canonical_document_and_media_keys(string kind, bool expected)
    {
        Assert.Equal(expected, DiscussionResource.Create(kind, Guid.NewGuid()) is not null);
        Assert.Null(DiscussionResource.Create(kind, Guid.Empty));
    }

    [Fact]
    public void Bodies_and_paging_are_bounded()
    {
        Assert.Null(DiscussionRules.NormalizeBody("  "));
        Assert.Null(DiscussionRules.NormalizeBody(new string('a', 4001)));
        Assert.Equal("hello", DiscussionRules.NormalizeBody(" hello "));
        Assert.NotNull(DiscussionRules.NormalizeBody(new string('a', 4000)));
        Assert.False(DiscussionRules.ValidPage(-1, 25));
        Assert.False(DiscussionRules.ValidPage(0, 101));
        Assert.False(DiscussionRules.ValidPage(100001, 25));
        Assert.True(DiscussionRules.ValidPage(25, 100));
    }

    [Fact]
    public async Task Anonymous_and_forbidden_resources_never_reach_the_store()
    {
        Guid key = Guid.NewGuid();
        Guid thread = Guid.NewGuid();
        Guid reply = Guid.NewGuid();
        TestStore store = new();
        TestAccess access = new(false);
        DiscussionsController controller = Controller(store, access, null);
        Assert.IsType<UnauthorizedResult>(await controller.List("content", key));
        Assert.Equal(0, access.Calls);

        controller = Controller(store, access, Guid.NewGuid());
        Assert.IsType<NotFoundResult>(await controller.List("content", key));
        Assert.IsType<NotFoundResult>(await controller.Create("content", key, new("hello")));
        Assert.IsType<NotFoundResult>(await controller.Replies("content", key, thread));
        Assert.IsType<NotFoundResult>(await controller.Reply("content", key, thread, new("reply")));
        Assert.IsType<NotFoundResult>(await controller.EditThread("content", key, thread, new("edit", 1)));
        Assert.IsType<NotFoundResult>(await controller.ResolveThread("content", key, thread, new(true, 1)));
        Assert.IsType<NotFoundResult>(await controller.DeleteThread("content", key, thread, 1));
        Assert.IsType<NotFoundResult>(await controller.EditReply("content", key, thread, reply, new("edit", 1)));
        Assert.IsType<NotFoundResult>(await controller.DeleteReply("content", key, thread, reply, 1));
        Assert.Equal(9, access.Calls);
        Assert.Equal(0, store.Calls);
    }

    [Fact]
    public async Task Author_is_server_resolved_and_response_does_not_expose_user_key()
    {
        Guid user = Guid.NewGuid();
        Guid resourceKey = Guid.NewGuid();
        TestStore store = new();
        TestAccess access = new(true);
        DiscussionsController controller = Controller(store, access, user);
        OkObjectResult result = Assert.IsType<OkObjectResult>(
            await controller.Create("media", resourceKey, new("  hello  ")));
        DiscussionThreadResponse response = Assert.IsType<DiscussionThreadResponse>(result.Value);
        Assert.Equal(user, store.Actor?.Key);
        Assert.Equal(user, access.ActorKey);
        Assert.Equal(resourceKey, store.Resource?.Key);
        Assert.Equal("hello", response.Body);
        Assert.True(response.IsAuthor);
        Assert.Equal(CollaborationDisplayName.NeutralFallback, response.AuthorName);
        Assert.DoesNotContain(user.ToString("D"), JsonSerializer.Serialize(response), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Mentions_are_bounded_and_sender_is_excluded()
    {
        Guid sender = Guid.NewGuid(), other = Guid.NewGuid();
        TestStore store = new();
        DiscussionsController controller = Controller(store, new TestAccess(true), sender);
        Assert.IsType<BadRequestObjectResult>(await controller.Create("content", Guid.NewGuid(),
            new("hello", Enumerable.Range(0, 11).Select(_ => Guid.NewGuid()).ToArray())));
        Assert.Equal(0, store.Calls);
        Assert.IsType<OkObjectResult>(await controller.Create("content", Guid.NewGuid(), new("hello", [sender, other, other])));
        Assert.Equal(new DiscussionNotificationRecipient(other, "mention"), Assert.Single(store.Recipients));
    }

    [Fact]
    public async Task Stale_or_unauthorized_updates_are_conflicts_and_invalid_input_never_writes()
    {
        TestStore store = new();
        Guid resource = Guid.NewGuid();
        Guid thread = Guid.NewGuid();
        Guid author = Guid.NewGuid();
        DiscussionsController controller = Controller(store, new TestAccess(true), author);
        Assert.IsType<BadRequestObjectResult>(await controller.EditThread("content", resource, thread, new("text", 0)));
        Assert.Equal(0, store.Calls);
        Assert.IsType<NotFoundResult>(await controller.EditThread("content", resource, thread, new("text", 1)));
        Assert.Equal(1, store.Calls);
        store.ExistingThread = new(thread, author, "Editor", "Original", false, false, 2, DateTime.UtcNow, DateTime.UtcNow);
        Assert.IsType<ConflictObjectResult>(await controller.EditThread("content", resource, thread, new("text", 1)));
        Assert.Equal(3, store.Calls);
        Assert.Contains(typeof(DiscussionsController).GetCustomAttributes(typeof(AuthorizeAttribute), false),
            attribute => ((AuthorizeAttribute)attribute).Policy == "BackOfficeAccess");
    }

    private static DiscussionsController Controller(TestStore store, TestAccess access, Guid? user)
    {
        ClaimsIdentity identity = user.HasValue
            ? new ClaimsIdentity([new Claim("sub", user.Value.ToString("D")), new Claim(ClaimTypes.GivenName, "user@example.test")], "Test")
            : new ClaimsIdentity();
        return new DiscussionsController(store, access, properties: new TestPropertyAccess())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) },
            },
        };
    }

    private sealed class TestAccess(bool allowed) : IDiscussionResourceAccess
    {
        public int Calls { get; private set; }
        public Guid ActorKey { get; private set; }

        public Task<bool> CanAccessAsync(Guid actorKey, DiscussionResource resource, CancellationToken cancellationToken)
        {
            Calls++;
            ActorKey = actorKey;
            return Task.FromResult(allowed);
        }
    }

    private sealed class TestStore : IDiscussionStore
    {
        public int Calls { get; private set; }
        public DiscussionActor? Actor { get; private set; }
        public DiscussionThread? ExistingThread { get; set; }
        public DiscussionResource? Resource { get; private set; }
        public IReadOnlyList<DiscussionNotificationRecipient> Recipients { get; private set; } = [];

        public DiscussionPage<DiscussionThread> ListThreads(DiscussionResource resource, bool? resolved, int skip, int take, Guid? propertyKey = null, string? culture = null)
        {
            Calls++;
            return new([], 0);
        }

        public DiscussionPage<DiscussionReply>? ListReplies(DiscussionResource resource, Guid threadKey, int skip, int take)
        {
            Calls++;
            return null;
        }

        public IReadOnlyList<Guid> ListThreadParticipants(DiscussionResource resource, Guid threadKey) => [];

        public DiscussionThread? FindThread(DiscussionResource resource, Guid threadKey)
        {
            Calls++;
            return ExistingThread?.ThreadKey == threadKey ? ExistingThread : null;
        }

        public DiscussionThread CreateThread(DiscussionResource resource, DiscussionActor actor, string body, IReadOnlyList<DiscussionNotificationRecipient>? recipients = null, PropertyDiscussion? property = null, string? resourceCulture = null)
        {
            Calls++;
            Actor = actor;
            Resource = resource;
            Recipients = recipients ?? [];
            return new(Guid.NewGuid(), actor.Key, actor.DisplayName, body, false, false, 1, DateTime.UtcNow, DateTime.UtcNow, property, ResourceCulture: resourceCulture);
        }

        public DiscussionReply? AddReply(DiscussionResource resource, Guid threadKey, DiscussionActor actor, string body, IReadOnlyList<DiscussionNotificationRecipient>? recipients = null)
        {
            Calls++;
            return null;
        }

        public bool ChangeThread(DiscussionResource resource, Guid threadKey, DiscussionActor actor, int version,
            DiscussionThreadChange change, string body)
        {
            Calls++;
            return false;
        }

        public bool ChangeRequestStatus(DiscussionResource resource, Guid threadKey, DiscussionActor actor,
            int version, string expectedStatus, string status, IReadOnlyList<DiscussionNotificationRecipient> recipients)
        {
            Calls++;
            return false;
        }

        public bool ChangeReply(DiscussionResource resource, Guid threadKey, Guid replyKey, DiscussionActor actor,
            int version, string body, bool delete)
        {
            Calls++;
            return false;
        }
    }
}
