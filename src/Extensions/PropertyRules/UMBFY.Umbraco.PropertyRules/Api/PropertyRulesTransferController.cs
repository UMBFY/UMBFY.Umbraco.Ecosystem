using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.PropertyRules.Api.Models;
using UMBFY.Umbraco.PropertyRules.Configuration;
using UMBFY.Umbraco.PropertyRules.Internal;
using UMBFY.Umbraco.PropertyRules.Services;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.PropertyRules.Api;

/// <summary>
/// Export and import of rules, for moving configuration between environments.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(PropertyRulesConstants.ApiRoutePrefix + "/transfer")]
[ApiExplorerSettings(GroupName = PropertyRulesConstants.ApiGroupName)]
[Authorize(Policy = AuthorizationPolicies.TreeAccessDocumentTypes)]
public sealed class PropertyRulesTransferController : ManagementApiControllerBase
{
    private readonly IRuleTransferService _transfer;
    private readonly IOptionsMonitor<PropertyRulesOptions> _options;
    private readonly IBackOfficeSecurityAccessor _security;

    /// <summary>Creates the controller.</summary>
    public PropertyRulesTransferController(
        IRuleTransferService transfer,
        IOptionsMonitor<PropertyRulesOptions> options,
        IBackOfficeSecurityAccessor security)
    {
        _transfer = Guard.NotNull(transfer);
        _options = Guard.NotNull(options);
        _security = Guard.NotNull(security);
    }

    /// <summary>
    /// Exports rules: all of them, one content type's, or a single rule.
    /// </summary>
    [HttpGet("export")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(RuleExportModel), StatusCodes.Status200OK)]
    public async Task<IActionResult> Export(
        Guid? contentTypeKey = null,
        Guid? ruleId = null,
        CancellationToken cancellationToken = default)
    {
        RuleExportModel export = await _transfer
            .ExportAsync(contentTypeKey, ruleId, cancellationToken)
            .ConfigureAwait(false);

        return Ok(export);
    }

    /// <summary>
    /// Imports rules. Runs as a dry run unless <c>dryRun</c> is explicitly false, so the
    /// default outcome of a mistaken call is a report rather than a change.
    /// </summary>
    [HttpPost("import")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(RuleImportResultModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    public async Task<IActionResult> Import(
        RuleImportRequestModel request,
        CancellationToken cancellationToken = default)
    {
        if (request?.Payload is null)
        {
            return BadRequest();
        }

        PropertyRulesOptions options = _options.CurrentValue;

        if (request.Payload.Rules.Count > options.MaxImportRules)
        {
            // Bound the work before doing any of it: an import is a write loop, and an
            // unbounded payload is the cheapest denial-of-service available to a caller who
            // already has Settings access.
            return StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        RuleImportResultModel result = await _transfer
            .ImportAsync(request, Actor(), cancellationToken)
            .ConfigureAwait(false);

        return Ok(result);
    }

    private string? Actor() => _security.BackOfficeSecurity?.CurrentUser?.Username;
}
