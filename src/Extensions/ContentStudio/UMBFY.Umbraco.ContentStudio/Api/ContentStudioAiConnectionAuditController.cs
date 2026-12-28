using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Authorization;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>Read-only connection, credential and consent audit trail. Rows contain metadata only, never secrets.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/ai/connections/audit")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[Authorize(Policy = ContentStudioAuthorizationPolicies.ViewConnectionAudit)]
public sealed class ContentStudioAiConnectionAuditController : ManagementApiControllerBase
{
    private readonly IAiConnectionAuditService _audit;

    public ContentStudioAiConnectionAuditController(IAiConnectionAuditService audit)
    {
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<AiConnectionAuditView>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? connectionId = null,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default) =>
        Ok(await _audit.ListAsync(connectionId, skip, take, cancellationToken).ConfigureAwait(false));
}
