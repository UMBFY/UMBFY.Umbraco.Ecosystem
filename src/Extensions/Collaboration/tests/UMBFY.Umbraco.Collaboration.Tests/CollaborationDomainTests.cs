using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Resources;
using UMBFY.Umbraco.Collaboration.Sessions;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class CollaborationResourceTests
{
    [Theory]
    [InlineData(CollaborationResourceType.Content, "a1b2c3d4-e5f6-7890-abcd-ef1234567890", "content:a1b2c3d4-e5f6-7890-abcd-ef1234567890")]
    [InlineData(CollaborationResourceType.Media, "11111111-2222-3333-4444-555555555555", "media:11111111-2222-3333-4444-555555555555")]
    [InlineData(CollaborationResourceType.Custom, "tenant-42", "custom:tenant-42")]
    public void Resource_KeyUsesGenericTypePrefix(
        CollaborationResourceType type,
        string identifier,
        string expectedKey)
    {
        CollaborationResource resource = new(type, identifier);
        Assert.Equal(expectedKey, resource.Key);
    }

    [Fact]
    public void Resource_ParseRoundTripsSupportedKeys()
    {
        CollaborationResource original = new(CollaborationResourceType.Element, "abc123");
        CollaborationResource parsed = CollaborationResource.Parse(original.Key);

        Assert.Equal(original.Type, parsed.Type);
        Assert.Equal(original.Identifier, parsed.Identifier);
    }

    [Theory]
    [InlineData("")]
    [InlineData("content-only")]
    [InlineData("unknown:123")]
    public void Resource_ParseRejectsInvalidKeys(string key)
    {
        Assert.ThrowsAny<Exception>(() => CollaborationResource.Parse(key));
    }
}

public sealed class CollaborationUserTests
{
    [Fact]
    public void User_RejectsEmptyIdentity()
    {
        Assert.Throws<ArgumentException>(() => new CollaborationUser(string.Empty, "Editor"));
        Assert.Throws<ArgumentException>(() => new CollaborationUser("user-1", " "));
    }
}

public sealed class CollaborationSessionTests
{
    [Fact]
    public void Session_RequiresStableIdentityAndStartTime()
    {
        CollaborationUser user = new("user-1", "Editor One");
        DateTimeOffset startedAt = DateTimeOffset.Parse("2026-08-25T12:00:00Z");

        CollaborationSession session = new("session-1", user, startedAt);

        Assert.Equal("session-1", session.SessionId);
        Assert.Equal(user, session.User);
        Assert.Equal(startedAt, session.StartedAt);
    }

    [Fact]
    public void Session_RejectsMissingStartTime()
    {
        CollaborationUser user = new("user-1", "Editor One");
        Assert.Throws<ArgumentException>(() => new CollaborationSession("session-1", user, default));
    }
}

public sealed class PresenceModelTests
{
    [Fact]
    public void PresenceContext_RequiresMatchingUser()
    {
        CollaborationUser sessionUser = new("user-1", "Editor One");
        CollaborationUser otherUser = new("user-2", "Editor Two");
        CollaborationSession session = new("session-1", sessionUser, DateTimeOffset.UtcNow);
        PresenceStatus status = new(
            otherUser,
            PresenceActivity.Viewing,
            new CollaborationResource(CollaborationResourceType.Content, "abc"),
            DateTimeOffset.UtcNow);

        Assert.Throws<ArgumentException>(() => new PresenceContext(session, status));
    }

    [Fact]
    public void PresenceActivity_IncludesFutureCollaborationStates()
    {
        PresenceActivity[] expected =
        [
            PresenceActivity.Online,
            PresenceActivity.Viewing,
            PresenceActivity.Editing,
            PresenceActivity.Idle,
            PresenceActivity.Saving,
            PresenceActivity.Publishing,
        ];

        Assert.Equal(expected, Enum.GetValues<PresenceActivity>());
    }
}

public sealed class CollaborationModuleTests
{
    [Fact]
    public void Module_ExposesPackageIdentity()
    {
        CollaborationModule module = new();

        Assert.Equal(CollaborationConstants.PackageId, module.PackageId);
        Assert.Equal(CollaborationConstants.AliasPrefix, module.AliasPrefix);
        Assert.StartsWith("/App_Plugins/UMBFY.Collaboration/", module.StaticAssetsPath);
    }
}
