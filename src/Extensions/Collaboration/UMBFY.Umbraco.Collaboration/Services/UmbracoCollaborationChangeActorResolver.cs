using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Domain;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.Collaboration.Services;

/// <summary>
/// Resolves change actors from the authenticated backoffice principal only.
/// Never fabricates identity from Collaboration sessions or client claims.
/// </summary>
public interface ICollaborationChangeActorResolver
{
    CollaborationChangeActor ResolveCurrentActor();
}

public sealed class UmbracoCollaborationChangeActorResolver : ICollaborationChangeActorResolver
{
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<UmbracoCollaborationChangeActorResolver> _logger;

    public UmbracoCollaborationChangeActorResolver(
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IHttpContextAccessor httpContextAccessor,
        ILogger<UmbracoCollaborationChangeActorResolver> logger)
    {
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor
            ?? throw new ArgumentNullException(nameof(backOfficeSecurityAccessor));
        _httpContextAccessor = httpContextAccessor
            ?? throw new ArgumentNullException(nameof(httpContextAccessor));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public CollaborationChangeActor ResolveCurrentActor()
    {
        try
        {
            IUser? user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
            if (user is not null)
            {
                string key = user.Key.ToString("D");
                // Never fall back to username/email — those are not safe collaborator labels.
                string displayName = CollaborationDisplayName.Sanitize(
                    string.IsNullOrWhiteSpace(user.Name) ? null : user.Name);

                return CollaborationChangeActor.FromUser(new CollaborationUser(key, displayName));
            }

            // Some save/publish notification paths lose CurrentUser while the authenticated
            // HTTP principal is still present. Prefer server-verified claims over System so
            // the originating editor is excluded from own-write conflict prompts.
            CollaborationChangeActor? fromPrincipal = TryResolveFromHttpPrincipal();
            if (fromPrincipal is not null)
            {
                return fromPrincipal;
            }

            return CollaborationChangeActor.System;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unable to resolve backoffice actor for Collaboration change notification.");
            return CollaborationChangeActor.System;
        }
    }

    private CollaborationChangeActor? TryResolveFromHttpPrincipal()
    {
        ClaimsPrincipal? principal = _httpContextAccessor.HttpContext?.User;
        if (principal?.Identity is not { IsAuthenticated: true } identity)
        {
            return null;
        }

        Guid? userKey = identity.GetUserKey();
        if (!userKey.HasValue)
        {
            return null;
        }

        string displayName = CollaborationDisplayName.Sanitize(
            principal.FindFirstValue(ClaimTypes.GivenName)
            ?? principal.FindFirstValue(ClaimTypes.Name));

        return CollaborationChangeActor.FromUser(
            new CollaborationUser(userKey.Value.ToString("D"), displayName));
    }
}
