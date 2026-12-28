using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Api.Models;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Health;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Inventory;
using UMBFY.Umbraco.ContentStudio.Inventory.Models;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>Dashboard overview counts derived from live schema, scoped inventory and provisional health summary.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/overview")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[Authorize(Policy = ContentStudioAuthorizationPolicies.Read)]
public sealed class ContentStudioOverviewController : ManagementApiControllerBase
{
    private readonly IContentStudioModule _module;
    private readonly ISchemaDiscoveryService _schema;
    private readonly IContentInventoryService _inventory;
    private readonly IContentHealthAssessmentService _health;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioOverviewController(
        IContentStudioModule module,
        ISchemaDiscoveryService schema,
        IContentInventoryService inventory,
        IContentHealthAssessmentService health,
        IBackOfficeSecurityAccessor security)
    {
        _module = module ?? throw new ArgumentNullException(nameof(module));
        _schema = schema ?? throw new ArgumentNullException(nameof(schema));
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _health = health ?? throw new ArgumentNullException(nameof(health));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ContentStudioOverviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Get(
        [FromQuery] Guid? siteRootKey = null,
        [FromQuery] string assessmentScope = ContentAssessmentScope.Draft,
        CancellationToken cancellationToken = default)
    {
        IUser? user = _security.BackOfficeSecurity?.CurrentUser;
        if (user is null)
        {
            return Unauthorized();
        }

        var snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        ContentInventoryPage inventory = await _inventory.GetPageAsync(
            user,
            new ContentInventoryQuery
            {
                Skip = 0,
                Take = 1,
                SiteRootKey = siteRootKey,
            },
            cancellationToken).ConfigureAwait(false);

        ContentHealthSummary health = await _health.SummarizeAsync(
            user,
            new ContentHealthQuery
            {
                SiteRootKey = siteRootKey,
                AssessmentScope = assessmentScope,
                Take = ContentHealthQuery.MaxTake,
            },
            cancellationToken).ConfigureAwait(false);

        return Ok(new ContentStudioOverviewResponse
        {
            PackageId = _module.PackageId,
            Name = ContentStudioConstants.PackageName,
            Version = _module.Version,
            SchemaFingerprint = snapshot.Fingerprint,
            DocumentTypeCount = snapshot.DocumentTypes.Count,
            ElementTypeCount = snapshot.ElementTypes.Count,
            BlockEditorCount = snapshot.BlockEditors.Count,
            InventoryTotal = inventory.Total,
            InventoryTruncated = inventory.Truncated,
            Coverage = snapshot.Coverage,
            Cultures = snapshot.Cultures,
            Health = health,
        });
    }
}
