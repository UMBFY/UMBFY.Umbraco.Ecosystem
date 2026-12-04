using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Semantics;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>
/// Persistent semantic mapping management. Mutates package tables only — never content.
/// Requires Settings section access (<see cref="ContentStudioAuthorizationPolicies.ManageMappings"/>).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/mappings")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[Authorize(Policy = ContentStudioAuthorizationPolicies.ManageMappings)]
public sealed class ContentStudioSemanticMappingsController : ManagementApiControllerBase
{
    private readonly ISemanticMappingService _mappings;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioSemanticMappingsController(
        ISemanticMappingService mappings,
        IBackOfficeSecurityAccessor security)
    {
        _mappings = mappings ?? throw new ArgumentNullException(nameof(mappings));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    [HttpGet("effective")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SemanticEffectiveMappingsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Effective(
        [FromQuery] Guid contentTypeKey,
        [FromQuery] Guid? siteRootKey = null,
        [FromQuery] string? culture = null,
        CancellationToken cancellationToken = default)
    {
        if (contentTypeKey == Guid.Empty)
            return BadRequest("contentTypeKey is required.");

        try
        {
            SemanticEffectiveMappingsResponse response = await _mappings.GetEffectiveAsync(
                contentTypeKey, siteRootKey ?? Guid.Empty, culture, cancellationToken).ConfigureAwait(false);
            return Ok(response);
        }
        catch (SemanticMappingValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("suggestions")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<SemanticSuggestionView>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Suggestions(
        [FromQuery] Guid contentTypeKey,
        CancellationToken cancellationToken = default)
    {
        if (contentTypeKey == Guid.Empty)
            return BadRequest("contentTypeKey is required.");

        try
        {
            return Ok(await _mappings.GetSuggestionsAsync(contentTypeKey, cancellationToken).ConfigureAwait(false));
        }
        catch (SemanticMappingValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SemanticMappingView), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(
        [FromBody] SemanticMappingWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            SemanticMappingView created = await _mappings.CreateAsync(request, user.Key, cancellationToken)
                .ConfigureAwait(false);
            return CreatedAtAction(nameof(Effective), new { contentTypeKey = created.ContentTypeKey }, created);
        }
        catch (SemanticMappingValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPut("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SemanticMappingView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] SemanticMappingWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            return Ok(await _mappings.UpdateAsync(id, request, user.Key, cancellationToken).ConfigureAwait(false));
        }
        catch (SemanticMappingConcurrencyException ex)
        {
            return Conflict(ex.Message);
        }
        catch (SemanticMappingValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpDelete("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(
        Guid id,
        [FromQuery] int expectedRevision,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            await _mappings.DeleteAsync(id, expectedRevision, user.Key, cancellationToken).ConfigureAwait(false);
            return NoContent();
        }
        catch (SemanticMappingConcurrencyException ex)
        {
            return Conflict(ex.Message);
        }
        catch (SemanticMappingValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("promote")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SemanticMappingView), StatusCodes.Status201Created)]
    public async Task<IActionResult> Promote(
        [FromBody] SemanticMappingWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            SemanticMappingView created = await _mappings
                .PromoteSuggestionAsync(request, user.Key, cancellationToken)
                .ConfigureAwait(false);
            return CreatedAtAction(nameof(Effective), new { contentTypeKey = created.ContentTypeKey }, created);
        }
        catch (SemanticMappingValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("{id:guid}/reconfirm")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SemanticMappingView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reconfirm(
        Guid id,
        [FromQuery] int expectedRevision,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            return Ok(await _mappings.ReconfirmAsync(id, expectedRevision, user.Key, cancellationToken)
                .ConfigureAwait(false));
        }
        catch (SemanticMappingConcurrencyException ex)
        {
            return Conflict(ex.Message);
        }
        catch (SemanticMappingValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("export")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SemanticMappingExportDocument), StatusCodes.Status200OK)]
    public async Task<IActionResult> Export(
        [FromQuery] Guid? siteRootKey = null,
        CancellationToken cancellationToken = default)
    {
        SemanticMappingExportDocument document = await _mappings.ExportAsync(siteRootKey, cancellationToken)
            .ConfigureAwait(false);
        return Ok(document);
    }

    [HttpPost("import/preview")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SemanticImportPreviewResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ImportPreview(
        [FromBody] SemanticMappingExportDocument document,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return Ok(await _mappings.PreviewImportAsync(document, cancellationToken).ConfigureAwait(false));
        }
        catch (SemanticMappingValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("import/apply")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SemanticImportApplyResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ImportApply(
        [FromBody] SemanticMappingExportDocument document,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            return Ok(await _mappings.ApplyImportAsync(document, user.Key, cancellationToken).ConfigureAwait(false));
        }
        catch (SemanticMappingValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    private IUser? CurrentUser() => _security.BackOfficeSecurity?.CurrentUser;
}
