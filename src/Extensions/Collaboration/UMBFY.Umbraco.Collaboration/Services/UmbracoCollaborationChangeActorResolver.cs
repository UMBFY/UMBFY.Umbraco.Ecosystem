using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Domain;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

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
    private readonly ILogger<UmbracoCollaborationChangeActorResolver> _logger;

    public UmbracoCollaborationChangeActorResolver(
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        ILogger<UmbracoCollaborationChangeActorResolver> logger)
    {
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor
            ?? throw new ArgumentNullException(nameof(backOfficeSecurityAccessor));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public CollaborationChangeActor ResolveCurrentActor()
    {
        try
        {
            IUser? user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
            if (user is null)
            {
                return CollaborationChangeActor.System;
            }

            string key = user.Key.ToString("D");
            string displayName = string.IsNullOrWhiteSpace(user.Name)
                ? (string.IsNullOrWhiteSpace(user.Username) ? "Backoffice user" : user.Username.Trim())
                : user.Name.Trim();

            if (displayName.Length > 200)
            {
                displayName = displayName[..200];
            }

            return CollaborationChangeActor.FromUser(new CollaborationUser(key, displayName));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unable to resolve backoffice actor for Collaboration change notification.");
            return CollaborationChangeActor.System;
        }
    }
}
