using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Licensing;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>
/// Business / brand intelligence API (M3.9.1). Mutates package tables only — never content.
/// Class-level <see cref="ContentStudioAuthorizationPolicies.ViewBusinessProfiles"/> for reads;
/// mutations add ManageBusinessProfiles / ManageBrandGuidelines / ManageKnowledgeSources (Settings section).
/// Site-scoped operations also require native Browse on the website root. Knowledge listing requires Settings.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/business-profiles")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[ContentStudioPlanErrors]
[Authorize(Policy = ContentStudioAuthorizationPolicies.ViewBusinessProfiles)]
public sealed class ContentStudioBusinessProfilesController : ManagementApiControllerBase
{
    private readonly IBusinessProfileService _profiles;
    private readonly IBackOfficeSecurityAccessor _security;
    private readonly IAuthorizationService _authorization;

    public ContentStudioBusinessProfilesController(
        IBusinessProfileService profiles,
        IBackOfficeSecurityAccessor security,
        IAuthorizationService authorization)
    {
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _security = security ?? throw new ArgumentNullException(nameof(security));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
    }

    [HttpGet("capabilities")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(BusinessProfileCapabilitiesView), StatusCodes.Status200OK)]
    public async Task<IActionResult> Capabilities(CancellationToken cancellationToken = default)
    {
        // Fail closed when the caller identity cannot be established.
        if (_security.BackOfficeSecurity?.CurrentUser is null)
            return Unauthorized();

        AuthorizationResult manage = await _authorization
            .AuthorizeAsync(User, resource: null, ContentStudioAuthorizationPolicies.ManageBusinessProfiles)
            .ConfigureAwait(false);
        AuthorizationResult brand = await _authorization
            .AuthorizeAsync(User, resource: null, ContentStudioAuthorizationPolicies.ManageBrandGuidelines)
            .ConfigureAwait(false);
        AuthorizationResult knowledge = await _authorization
            .AuthorizeAsync(User, resource: null, ContentStudioAuthorizationPolicies.ManageKnowledgeSources)
            .ConfigureAwait(false);
        AuthorizationResult discovery = await _authorization
            .AuthorizeAsync(User, resource: null, ContentStudioAuthorizationPolicies.RunBusinessDiscovery)
            .ConfigureAwait(false);
        AuthorizationResult reviewSuggestions = await _authorization
            .AuthorizeAsync(User, resource: null, ContentStudioAuthorizationPolicies.ReviewBusinessSuggestions)
            .ConfigureAwait(false);

        return Ok(new BusinessProfileCapabilitiesView
        {
            CanManageBusinessProfiles = manage.Succeeded,
            CanManageBrandGuidelines = brand.Succeeded,
            CanManageKnowledgeSources = knowledge.Succeeded,
            CanRunBusinessDiscovery = discovery.Succeeded,
            CanReviewBusinessSuggestions = reviewSuggestions.Succeeded,
        });
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<BusinessProfileView>), StatusCodes.Status200OK)]
    public Task<IActionResult> List(CancellationToken cancellationToken = default) =>
        Execute(async user => Ok(await _profiles.ListAsync(user, cancellationToken).ConfigureAwait(false)));

    [HttpGet("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(BusinessProfileView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Get(Guid id, CancellationToken cancellationToken = default) =>
        Execute(async user =>
        {
            BusinessProfileView? view = await _profiles.GetAsync(id, user, cancellationToken).ConfigureAwait(false);
            return view is null ? NotFound() : Ok(view);
        });

    [HttpGet("by-site/{siteRootKey:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(BusinessProfileView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> GetBySite(Guid siteRootKey, CancellationToken cancellationToken = default) =>
        Execute(async user =>
        {
            BusinessProfileView? view = await _profiles.GetBySiteAsync(siteRootKey, user, cancellationToken)
                .ConfigureAwait(false);
            return view is null ? NotFound() : Ok(view);
        });

    [HttpPost]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ManageBusinessProfiles)]
    [RequiresContentStudioFeature(ContentStudioFeatures.BrandVoice)]
    [ProducesResponseType(typeof(BusinessProfileView), StatusCodes.Status201Created)]
    public Task<IActionResult> Create(
        [FromBody] BusinessProfileCreateRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
        {
            BusinessProfileView created = await _profiles.CreateAsync(request, user, cancellationToken)
                .ConfigureAwait(false);
            return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
        });

    [HttpPut("{id:guid}")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ManageBusinessProfiles)]
    [ProducesResponseType(typeof(BusinessProfileView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Update(
        Guid id,
        [FromBody] BusinessProfileUpdateRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _profiles.UpdateAsync(id, request, user, cancellationToken).ConfigureAwait(false)));

    [HttpPut("{id:guid}/brand")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ManageBrandGuidelines)]
    [ProducesResponseType(typeof(BusinessProfileView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> UpdateBrand(
        Guid id,
        [FromBody] BrandDocumentUpdateRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _profiles.UpdateBrandAsync(id, request, user, cancellationToken).ConfigureAwait(false)));

    [HttpPost("{id:guid}/archive")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ManageBusinessProfiles)]
    [ProducesResponseType(typeof(BusinessProfileView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Archive(
        Guid id,
        [FromQuery] int expectedRevision,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _profiles.ArchiveAsync(id, expectedRevision, user, cancellationToken).ConfigureAwait(false)));

    [HttpPost("{id:guid}/assignments")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ManageBusinessProfiles)]
    [ProducesResponseType(typeof(BusinessSiteAssignmentView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> AssignSite(
        Guid id,
        [FromBody] BusinessSiteAssignmentRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _profiles.AssignSiteAsync(id, request, user, cancellationToken).ConfigureAwait(false)));

    [HttpDelete("assignments/{assignmentId:guid}")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ManageBusinessProfiles)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> UnassignSite(
        Guid assignmentId,
        [FromQuery] int expectedRevision,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
        {
            await _profiles.UnassignSiteAsync(assignmentId, expectedRevision, user, cancellationToken)
                .ConfigureAwait(false);
            return NoContent();
        });

    [HttpGet("{id:guid}/cultures")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<BusinessCultureOverrideView>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListCultures(Guid id, CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _profiles.ListCultureOverridesAsync(id, user, cancellationToken).ConfigureAwait(false)));

    [HttpPut("{id:guid}/cultures")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ManageBusinessProfiles)]
    [ProducesResponseType(typeof(BusinessCultureOverrideView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> UpsertCulture(
        Guid id,
        [FromBody] BusinessCultureOverrideWriteRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _profiles.UpsertCultureOverrideAsync(id, request, user, cancellationToken).ConfigureAwait(false)));

    [HttpDelete("cultures/{overrideId:guid}")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ManageBusinessProfiles)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> DeleteCulture(
        Guid overrideId,
        [FromQuery] int expectedRevision,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
        {
            await _profiles.DeleteCultureOverrideAsync(overrideId, expectedRevision, user, cancellationToken)
                .ConfigureAwait(false);
            return NoContent();
        });

    [HttpGet("{id:guid}/effective/business")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(BusinessDocument), StatusCodes.Status200OK)]
    public Task<IActionResult> EffectiveBusiness(
        Guid id,
        [FromQuery] string? culture = null,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _profiles.GetEffectiveBusinessAsync(id, culture, user, cancellationToken).ConfigureAwait(false)));

    [HttpGet("{id:guid}/effective/brand")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(BrandDocument), StatusCodes.Status200OK)]
    public Task<IActionResult> EffectiveBrand(
        Guid id,
        [FromQuery] string? culture = null,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _profiles.GetEffectiveBrandAsync(id, culture, user, cancellationToken).ConfigureAwait(false)));

    [HttpGet("{id:guid}/knowledge-sources")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ManageKnowledgeSources)]
    [ProducesResponseType(typeof(IReadOnlyList<KnowledgeSourceView>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListKnowledgeSources(Guid id, CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _profiles.ListKnowledgeSourcesAsync(id, user, cancellationToken).ConfigureAwait(false)));

    [HttpPost("{id:guid}/knowledge-sources")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ManageKnowledgeSources)]
    [ProducesResponseType(typeof(KnowledgeSourceView), StatusCodes.Status201Created)]
    public Task<IActionResult> RegisterKnowledgeSource(
        Guid id,
        [FromBody] KnowledgeSourceWriteRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
        {
            KnowledgeSourceView created = await _profiles.RegisterKnowledgeSourceAsync(id, request, user, cancellationToken)
                .ConfigureAwait(false);
            return CreatedAtAction(nameof(ListKnowledgeSources), new { id }, created);
        });

    [HttpPut("knowledge-sources/{sourceId:guid}")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ManageKnowledgeSources)]
    [ProducesResponseType(typeof(KnowledgeSourceView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> UpdateKnowledgeSource(
        Guid sourceId,
        [FromBody] KnowledgeSourceWriteRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _profiles.UpdateKnowledgeSourceAsync(sourceId, request, user, cancellationToken)
                .ConfigureAwait(false)));

    [HttpDelete("knowledge-sources/{sourceId:guid}")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ManageKnowledgeSources)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> DeleteKnowledgeSource(
        Guid sourceId,
        [FromQuery] int expectedRevision,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
        {
            await _profiles.DeleteKnowledgeSourceAsync(sourceId, expectedRevision, user, cancellationToken)
                .ConfigureAwait(false);
            return NoContent();
        });

    private async Task<IActionResult> Execute(Func<IUser, Task<IActionResult>> action)
    {
        IUser? user = _security.BackOfficeSecurity?.CurrentUser;
        if (user is null)
            return Unauthorized();

        try
        {
            return await action(user).ConfigureAwait(false);
        }
        catch (BusinessProfileNotFoundException)
        {
            return NotFound();
        }
        catch (BusinessProfileValidationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (BusinessProfileConcurrencyException ex)
        {
            return Conflict(ex.Message);
        }
        catch (BusinessProfileForbiddenException)
        {
            return Forbid();
        }
    }
}
