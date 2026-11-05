using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Services;
using Umbraco.Cms.Core.Security;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class ChangeActorResolverTests
{
    [Fact]
    public void Resolves_System_When_No_CurrentUser_And_No_Principal()
    {
        UmbracoCollaborationChangeActorResolver resolver = new(
            new NullBackOfficeSecurityAccessor(),
            new HttpContextAccessor(),
            NullLogger<UmbracoCollaborationChangeActorResolver>.Instance);

        Assert.Equal(CollaborationActorKind.System, resolver.ResolveCurrentActor().Kind);
    }

    [Fact]
    public void Falls_Back_To_Authenticated_Http_Principal_When_CurrentUser_Missing()
    {
        Guid userKey = Guid.Parse("11111111-2222-3333-4444-555555555555");
        DefaultHttpContext http = new()
        {
            User = new ClaimsPrincipal(
                new ClaimsIdentity(
                    [
                        new Claim("sub", userKey.ToString("D")),
                        new Claim(ClaimTypes.GivenName, "Sarah"),
                    ],
                    authenticationType: "UmbracoBackOffice")),
        };

        HttpContextAccessor accessor = new() { HttpContext = http };
        UmbracoCollaborationChangeActorResolver resolver = new(
            new NullBackOfficeSecurityAccessor(),
            accessor,
            NullLogger<UmbracoCollaborationChangeActorResolver>.Instance);

        CollaborationChangeActor actor = resolver.ResolveCurrentActor();
        Assert.Equal(CollaborationActorKind.User, actor.Kind);
        Assert.Equal(userKey.ToString("D"), actor.ActorKey);
        Assert.Equal("Sarah", actor.DisplayName);
    }

    private sealed class NullBackOfficeSecurityAccessor : IBackOfficeSecurityAccessor
    {
        public IBackOfficeSecurity? BackOfficeSecurity => null;
    }
}
