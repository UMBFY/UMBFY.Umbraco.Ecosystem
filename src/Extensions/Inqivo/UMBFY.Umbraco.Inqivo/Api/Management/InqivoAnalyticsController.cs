using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.Inqivo.Application.Analytics;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Security;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.Inqivo.Api.Management;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/inqivo/analytics")]
[ApiExplorerSettings(GroupName = "UMBFY Inqivo")]
[Authorize(Policy = AuthorizationPolicies.BackOfficeAccess)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InqivoAnalyticsController(IBackOfficeSecurityAccessor securityAccessor,
    IContentService contentService, IServiceProvider services) : ManagementApiControllerBase
{
    private readonly InqivoAnalytics _analytics = services.GetRequiredService<InqivoAnalytics>();

    [HttpGet("sites")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PageResponse<SiteRootResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Sites([FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
    {
        if (!FormSiteAccessResolver.HasSectionAccess(securityAccessor.BackOfficeSecurity))
            return Forbid();
        if (page is < 1 or > 100_000 || pageSize is < 1 or > 100)
            return BadRequest(new { code = "invalidPage" });

        Guid? actor = securityAccessor.BackOfficeSecurity?.CurrentUser?.Key;
        var allowed = new List<SiteRootResponse>();
#pragma warning disable CS0618
        var roots = contentService.GetRootContent();
#pragma warning restore CS0618
        foreach (var root in roots)
        {
            ct.ThrowIfCancellationRequested();
            AnalyticsAccess access = await _analytics.ResolveAsync(root.Key, ct);
            if (access.Any)
                allowed.Add(new(root.Key, root.Name ?? string.Empty));
        }
        if (!FormSiteAccessResolver.HasSectionAccess(securityAccessor.BackOfficeSecurity)
            || securityAccessor.BackOfficeSecurity?.CurrentUser?.Key != actor)
            return Forbid();

        // Count only after scope and operation-grant checks, and recheck the returned page before disclosure.
        SiteRootResponse[] selected = allowed.OrderBy(site => site.Name, StringComparer.OrdinalIgnoreCase).ThenBy(site => site.Key)
            .Skip((page - 1) * pageSize).Take(pageSize).ToArray();
        foreach (SiteRootResponse site in selected)
            if (!(await _analytics.ResolveAsync(site.Key, ct)).Any)
                return Forbid();
        if (!FormSiteAccessResolver.HasSectionAccess(securityAccessor.BackOfficeSecurity)
            || securityAccessor.BackOfficeSecurity?.CurrentUser?.Key != actor)
            return Forbid();
        return Ok(new PageResponse<SiteRootResponse>(allowed.Count, selected));
    }

    [HttpGet("{root:guid}")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> Summary(Guid root, [FromQuery] DateOnly? from, [FromQuery] DateOnly? before, CancellationToken ct)
    {
        // Even missing dates use the same authorized service path, so an unauthorized root never exposes analytics.
        var range = new AnalyticsRange(from ?? default, before ?? default);
        FormResult<AnalyticsSnapshot> result = await _analytics.ReadAsync(root, range, ct);
        return result.Status switch
        {
            FormOperationStatus.Success => Ok(result.Value),
            FormOperationStatus.Forbidden => Forbid(),
            FormOperationStatus.Invalid => BadRequest(new { code = "invalidDateRange" }),
            _ => StatusCode(StatusCodes.Status500InternalServerError),
        };
    }
}
