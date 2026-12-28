using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Licensing;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>What the plan of this website includes, and how many pages are left.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/plan")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[Authorize(Policy = ContentStudioAuthorizationPolicies.GenerateContent)]
public sealed class ContentStudioPlanController : ManagementApiControllerBase
{
    private readonly IContentStudioPlan _plan;

    public ContentStudioPlanController(IContentStudioPlan plan) => _plan = plan ?? throw new ArgumentNullException(nameof(plan));

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ContentStudioPlanView), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken = default) =>
        Ok(await _plan.GetAsync(cancellationToken).ConfigureAwait(false));
}
