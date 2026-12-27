using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>One answer for "not logged in" and "logged in, but not allowed", so every endpoint words it the same.</summary>
internal static class PermissionResults
{
    internal static IActionResult ContentOutOfReach() => new ObjectResult(new
    {
        errorCode = "ContentAccessDenied",
        message = "Your start nodes do not give you access to all of these items.",
    })
    {
        StatusCode = StatusCodes.Status403Forbidden,
    };

    /// <summary>Null when the user holds at least one of <paramref name="verbs"/>; otherwise the response to return.</summary>
    internal static IActionResult? DenyUnless(IUser? user, params string[] verbs)
    {
        if (user is null)
        {
            return new UnauthorizedResult();
        }

        return verbs.Any(verb => EnvironmentManagerPermissions.Has(user, verb))
            ? null
            : new ObjectResult(new
            {
                errorCode = "PermissionRequired",
                message = "Your user group does not have permission to do this. Ask an administrator to add it under "
                    + "Users > User groups > Environment Manager.",
                permission = verbs[0],
            })
            {
                StatusCode = StatusCodes.Status403Forbidden,
            };
    }
}
