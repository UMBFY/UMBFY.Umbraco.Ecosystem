using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.Collaboration.Resources;
using UMBFY.Umbraco.Collaboration.Services;
using UMBFY.Umbraco.Collaboration.Teamwork;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class DiscussionCatalogSecurityTests
{
    [Fact]
    public async Task Catalog_filters_permissions_before_page_and_never_resolves_denied_names()
    {
        DiscussionResource denied = new("content", Guid.NewGuid());
        DiscussionResource allowed = new("media", Guid.NewGuid());
        Store store = new([Candidate(denied, "secret"), Candidate(allowed, "first"), Candidate(allowed, "second")]);
        Names names = new();
        Guid actor = Guid.NewGuid();
        DiscussionCatalogController controller = new(store, new Access(actor, allowed), names)
        {
            ControllerContext = new()
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", actor.ToString("D"))], "Test")),
                },
            },
        };

        OkObjectResult result = Assert.IsType<OkObjectResult>(await controller.List(take: 1));
        DiscussionCatalogPage page = Assert.IsType<DiscussionCatalogPage>(result.Value);
        Assert.Equal("first", Assert.Single(page.Items).Preview);
        Assert.True(page.HasMore);
        Assert.Equal(1, names.Calls);

        result = Assert.IsType<OkObjectResult>(await controller.List(skip: 1, take: 1));
        page = Assert.IsType<DiscussionCatalogPage>(result.Value);
        Assert.Equal("second", Assert.Single(page.Items).Preview);
        Assert.False(page.HasMore);
        Assert.Equal(2, names.Calls);
    }

    private static DiscussionCatalogCandidate Candidate(DiscussionResource resource, string body) =>
        new(resource, new(Guid.NewGuid(), Guid.NewGuid(), "Editor", body, false, false, 1, DateTime.UtcNow, DateTime.UtcNow));

    private sealed class Store(IReadOnlyList<DiscussionCatalogCandidate> candidates) : IDiscussionCatalogStore
    {
        public IReadOnlyList<DiscussionCatalogCandidate> ListCandidates(string? kind, string? status, int skip, int take) =>
            candidates.Skip(skip).Take(take).ToArray();
    }

    private sealed class Access(Guid actor, DiscussionResource allowed) : IDiscussionResourceAccess
    {
        public Task<bool> CanAccessAsync(Guid actorKey, DiscussionResource resource, CancellationToken cancellationToken) =>
            Task.FromResult(actorKey == actor && resource == allowed);
    }

    private sealed class Names : ICollaborationResourceDisplayNameLookup
    {
        public int Calls { get; private set; }
        public string? TryGetDisplayName(CollaborationResource resource)
        {
            Calls++;
            return "Allowed item";
        }
    }
}
