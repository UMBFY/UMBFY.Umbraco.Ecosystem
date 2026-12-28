using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.StarterKit.PropertyRules;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.StarterKit.Api;

/// <summary>
/// The intro and outro rules for UMBFY Property Rules, built from this site's own element types.
///
/// Umbraco has no conditional property visibility of its own: "Show intro" and "Show outro" govern the page,
/// and the fields they govern stay on screen either way. UMBFY Property Rules adds that, and this hands an
/// administrator the rules to import rather than fifty to write. Nothing here installs or writes anything:
/// the import, under Settings, is the administrator's own act.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/starter-kit/property-rules")]
[ApiExplorerSettings(GroupName = "UMBFY Starter Kit")]
// #268: configuration an administrator imports into Settings; admin access, like the package's other
// configuration endpoints.
[Authorize(Policy = AuthorizationPolicies.RequireAdminAccess)]
public sealed class StarterKitPropertyRulesController : ManagementApiControllerBase
{
    private readonly IStarterKitPropertyRulesService _rules;

    /// <summary>Creates the controller.</summary>
    public StarterKitPropertyRulesController(IStarterKitPropertyRulesService rules) => _rules = rules;

    /// <summary>The import payload, as UMBFY Property Rules' import reads it.</summary>
    [HttpGet("")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(RulesExport), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult Export() => Ok(_rules.Build());
}
