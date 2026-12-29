using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Forms;
using UMBFY.Umbraco.Inqivo.Security;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.Inqivo.Api.Management;

/// <summary>Inqivo editor operations; the root in a route is a selector, never authority.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/inqivo/forms")]
[ApiExplorerSettings(GroupName = "UMBFY Inqivo")]
[Authorize(Policy = AuthorizationPolicies.BackOfficeAccess)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InqivoFormsController(
    IBackOfficeSecurityAccessor securityAccessor,
    IContentService contentService,
    IServiceProvider services) : ManagementApiControllerBase
{
    // Keep internal application types out of the public MVC constructor and extension contract.
    private readonly FormService _forms = services.GetRequiredService<FormService>();
    private readonly IFormSiteAccessResolver _access = services.GetRequiredService<IFormSiteAccessResolver>();

    [HttpGet("sites")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PageResponse<SiteRootResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Sites([FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
    {
        if (!FormSiteAccessResolver.HasSectionAccess(securityAccessor.BackOfficeSecurity))
            return Forbid();
        if (!ValidPage(page, pageSize))
            return Error(StatusCodes.Status400BadRequest, "invalidPage");

        var allowed = new List<SiteRootResponse>();
#pragma warning disable CS0618
        var roots = contentService.GetRootContent();
#pragma warning restore CS0618
        foreach (var root in roots)
        {
            ct.ThrowIfCancellationRequested();
            if (await _access.ResolveAsync(root.Key, ct) is { } access && access.SiteRootKey == root.Key)
                allowed.Add(new(root.Key, root.Name ?? string.Empty));
        }

        // Page and count only after scope checks; denied names, keys and counts are not returned.
        return Ok(new PageResponse<SiteRootResponse>(allowed.Count, allowed
            .OrderBy(site => site.Name, StringComparer.OrdinalIgnoreCase).ThenBy(site => site.Key)
            .Skip((page - 1) * pageSize).Take(pageSize).ToArray()));
    }

    [HttpGet("{siteRootKey:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PageResponse<FormSummaryResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(Guid siteRootKey, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
    {
        if (!ValidPage(page, pageSize))
            return Error(StatusCodes.Status400BadRequest, "invalidPage");
        return Reply(await _forms.ListAsync(siteRootKey, page, pageSize, ct),
            value => new PageResponse<FormSummaryResponse>(value.Total, value.Items.Select(FormManagementMapper.Summary).ToArray()));
    }

    [HttpPost("{siteRootKey:guid}")]
    [MapToApiVersion("1.0")]
    [RequestSizeLimit(8 * 1024)]
    [ProducesResponseType(typeof(FormDraftResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(Guid siteRootKey, [FromBody] CreateFormRequest request, CancellationToken ct) =>
        Reply(await _forms.CreateAsync(siteRootKey, request.DisplayName, request.TemplateKey, ct),
            FormManagementMapper.Draft, StatusCodes.Status201Created);

    [HttpGet("{siteRootKey:guid}/{formId:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(FormDraftResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid siteRootKey, Guid formId, CancellationToken ct) =>
        Reply(await _forms.GetDraftAsync(siteRootKey, formId, ct), FormManagementMapper.Draft);

    [HttpPut("{siteRootKey:guid}/{formId:guid}")]
    [MapToApiVersion("1.0")]
    [RequestSizeLimit(512 * 1024)]
    [ProducesResponseType(typeof(FormDraftResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Save(Guid siteRootKey, Guid formId, [FromBody] SaveFormRequest request, CancellationToken ct)
    {
        if (!ValidRevision(request.ExpectedRevision) || request.Definition is null)
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        return Reply(await _forms.SaveDraftAsync(siteRootKey, formId, request.ExpectedRevision, request.DisplayName,
            FormManagementMapper.ToDomain(request.Definition), ct), FormManagementMapper.Draft);
    }

    [HttpPost("{siteRootKey:guid}/{formId:guid}/publish")]
    [MapToApiVersion("1.0")]
    [RequestSizeLimit(1024)]
    [ProducesResponseType(typeof(FormDraftResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Publish(Guid siteRootKey, Guid formId, [FromBody] FormRevisionRequest request, CancellationToken ct)
    {
        if (!ValidRevision(request.ExpectedRevision))
            return Error(StatusCodes.Status400BadRequest, "invalidRevision");
        return Reply(await _forms.PublishAsync(siteRootKey, formId, request.ExpectedRevision, ct), FormManagementMapper.Draft);
    }

    [HttpPost("{siteRootKey:guid}/{formId:guid}/archive")]
    [MapToApiVersion("1.0")]
    [RequestSizeLimit(1024)]
    [ProducesResponseType(typeof(FormDraftResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Archive(Guid siteRootKey, Guid formId, [FromBody] FormRevisionRequest request, CancellationToken ct)
    {
        if (!ValidRevision(request.ExpectedRevision))
            return Error(StatusCodes.Status400BadRequest, "invalidRevision");
        return Reply(await _forms.ArchiveAsync(siteRootKey, formId, request.ExpectedRevision, ct), FormManagementMapper.Draft);
    }

    [HttpGet("{siteRootKey:guid}/{formId:guid}/versions")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PageResponse<FormVersionSummaryResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Versions(Guid siteRootKey, Guid formId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
    {
        if (!ValidPage(page, pageSize))
            return Error(StatusCodes.Status400BadRequest, "invalidPage");
        return Reply(await _forms.ListVersionsAsync(siteRootKey, formId, page, pageSize, ct),
            value => new PageResponse<FormVersionSummaryResponse>(value.Total, value.Items.Select(FormManagementMapper.Summary).ToArray()));
    }

    [HttpGet("{siteRootKey:guid}/{formId:guid}/versions/{number:int}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(FormVersionResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Version(Guid siteRootKey, Guid formId, int number, CancellationToken ct)
    {
        if (number < 1)
            return Error(StatusCodes.Status400BadRequest, "invalidVersion");
        return Reply(await _forms.GetVersionAsync(siteRootKey, formId, number, ct), FormManagementMapper.Version);
    }

    private static bool ValidPage(int page, int pageSize) => page is >= 1 and <= 100_000 && pageSize is >= 1 and <= 100;
    private static bool ValidRevision(int revision) => revision is >= 1 and < int.MaxValue;

    private IActionResult Reply<T, TResponse>(FormResult<T> result, Func<T, TResponse> map, int success = StatusCodes.Status200OK)
        where T : class => result.Status switch
        {
            FormOperationStatus.Success when result.Value is not null => StatusCode(success, map(result.Value)),
            FormOperationStatus.Forbidden => Forbid(),
            FormOperationStatus.NotFound => Error(StatusCodes.Status404NotFound, "notFound"),
            FormOperationStatus.Invalid => Error(StatusCodes.Status400BadRequest, "invalid", result.Issues),
            FormOperationStatus.Conflict => Error(StatusCodes.Status409Conflict, "revisionConflict"),
            FormOperationStatus.Archived => Error(StatusCodes.Status409Conflict, "archived"),
            FormOperationStatus.InvalidStoredDefinition => Error(StatusCodes.Status409Conflict, "storedDefinitionUnavailable"),
            _ => Error(StatusCodes.Status500InternalServerError, "unavailable"),
        };

    private ObjectResult Error(int status, string code, IReadOnlyList<FormValidationIssue>? issues = null) =>
        StatusCode(status, new FormErrorResponse(code, issues?.Select(issue => new FormIssueResponse(issue.Path, issue.Code)).ToArray() ?? []));
}
