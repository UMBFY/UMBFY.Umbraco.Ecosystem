using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Credentials;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Licensing;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>
/// AI provider connection management. Responses are masked: no endpoint returns, echoes or derives a credential.
/// Class-level <see cref="ContentStudioAuthorizationPolicies.ManageConnections"/>; credential and test actions add
/// <see cref="ContentStudioAuthorizationPolicies.ManageCredentials"/> / <see cref="ContentStudioAuthorizationPolicies.TestConnections"/>.
/// Site-scoped connections additionally require native Browse permission on the site root.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/ai/connections")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[ContentStudioPlanErrors]
[Authorize(Policy = ContentStudioAuthorizationPolicies.ManageConnections)]
public sealed class ContentStudioAiConnectionsController : ManagementApiControllerBase
{
    private readonly IAiConnectionService _connections;
    private readonly IAiKeyRingHealthService _keyRing;
    private readonly IContentStudioAccessService _access;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioAiConnectionsController(
        IAiConnectionService connections,
        IAiKeyRingHealthService keyRing,
        IContentStudioAccessService access,
        IBackOfficeSecurityAccessor security)
    {
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _keyRing = keyRing ?? throw new ArgumentNullException(nameof(keyRing));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<AiConnectionView>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();
        return Ok(await _connections.ListAuthorizedAsync(user, cancellationToken).ConfigureAwait(false));
    }

    [HttpGet("key-ring")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(AiKeyRingHealth), StatusCodes.Status200OK)]
    public async Task<IActionResult> KeyRing(CancellationToken cancellationToken = default) =>
        Ok(await _keyRing.CheckAsync(cancellationToken).ConfigureAwait(false));

    [HttpGet("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(AiConnectionView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Get(Guid id, CancellationToken cancellationToken = default) =>
        WithConnectionAsync(id, (_, view) => Task.FromResult<IActionResult>(Ok(view)), cancellationToken);

    [HttpPost]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(AiConnectionView), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(
        [FromBody] AiConnectionWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();
        if (!await CanAccessSiteAsync(user, request.SiteScopeKey, cancellationToken).ConfigureAwait(false))
            return Forbid();

        return await Execute(async () =>
        {
            AiConnectionView created = await _connections.CreateAsync(request, user.Key, cancellationToken).ConfigureAwait(false);
            return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
        }).ConfigureAwait(false);
    }

    [HttpPut("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(AiConnectionView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Update(
        Guid id,
        [FromBody] AiConnectionWriteRequest request,
        CancellationToken cancellationToken = default) =>
        WithConnectionAsync(id, async (user, _) =>
        {
            if (!await CanAccessSiteAsync(user, request.SiteScopeKey, cancellationToken).ConfigureAwait(false))
                return Forbid();
            return await Execute(async () =>
                Ok(await _connections.UpdateAsync(id, request, user.Key, cancellationToken).ConfigureAwait(false))).ConfigureAwait(false);
        }, cancellationToken);

    [HttpPost("{id:guid}/enable")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(AiConnectionView), StatusCodes.Status200OK)]
    public Task<IActionResult> Enable(Guid id, [FromQuery] int expectedRevision, CancellationToken cancellationToken = default) =>
        WithConnectionAsync(id, (user, _) => Execute(async () =>
            Ok(await _connections.SetEnabledAsync(id, true, expectedRevision, user.Key, cancellationToken).ConfigureAwait(false))),
            cancellationToken);

    [HttpPost("{id:guid}/disable")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(AiConnectionView), StatusCodes.Status200OK)]
    public Task<IActionResult> Disable(Guid id, [FromQuery] int expectedRevision, CancellationToken cancellationToken = default) =>
        WithConnectionAsync(id, (user, _) => Execute(async () =>
            Ok(await _connections.SetEnabledAsync(id, false, expectedRevision, user.Key, cancellationToken).ConfigureAwait(false))),
            cancellationToken);

    [HttpDelete("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Delete(Guid id, [FromQuery] int expectedRevision, CancellationToken cancellationToken = default) =>
        WithConnectionAsync(id, (user, _) => Execute(async () =>
        {
            await _connections.DeleteAsync(id, expectedRevision, user.Key, cancellationToken).ConfigureAwait(false);
            return NoContent();
        }), cancellationToken);

    [HttpPut("{id:guid}/credential")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ManageCredentials)]
    [ProducesResponseType(typeof(AiConnectionView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> ReplaceCredential(
        Guid id,
        [FromBody] AiCredentialWriteRequest request,
        CancellationToken cancellationToken = default) =>
        WithConnectionAsync(id, (user, _) => Execute(async () =>
            Ok(await _connections.ReplaceCredentialAsync(id, request, user.Key, cancellationToken).ConfigureAwait(false))),
            cancellationToken);

    [HttpDelete("{id:guid}/credential")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ManageCredentials)]
    [ProducesResponseType(typeof(AiConnectionView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> DeleteCredential(
        Guid id,
        [FromQuery] int expectedRevision,
        CancellationToken cancellationToken = default) =>
        WithConnectionAsync(id, (user, _) => Execute(async () =>
            Ok(await _connections.DeleteCredentialAsync(id, expectedRevision, user.Key, cancellationToken).ConfigureAwait(false))),
            cancellationToken);

    [HttpPost("{id:guid}/test")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.TestConnections)]
    [ProducesResponseType(typeof(AiConnectionTestResult), StatusCodes.Status200OK)]
    public Task<IActionResult> Test(Guid id, CancellationToken cancellationToken = default) =>
        WithConnectionAsync(id, (user, _) => Execute(async () =>
            Ok(await _connections.TestAsync(id, user.Key, cancellationToken).ConfigureAwait(false))),
            cancellationToken);

    [HttpPost("{id:guid}/models")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.TestConnections)]
    [ProducesResponseType(typeof(AiModelDiscoveryResult), StatusCodes.Status200OK)]
    public Task<IActionResult> DiscoverModels(Guid id, CancellationToken cancellationToken = default) =>
        WithConnectionAsync(id, (user, _) => Execute(async () =>
            Ok(await _connections.DiscoverModelsAsync(id, user.Key, cancellationToken).ConfigureAwait(false))),
            cancellationToken);

    private async Task<IActionResult> WithConnectionAsync(
        Guid id,
        Func<IUser, AiConnectionView, Task<IActionResult>> action,
        CancellationToken cancellationToken)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        AiConnectionView? view = await _connections.GetAsync(id, user.Key, cancellationToken).ConfigureAwait(false);
        if (view is null || !await CanAccessSiteAsync(user, view.SiteScopeKey, cancellationToken).ConfigureAwait(false))
            return NotFound();

        return await action(user, view).ConfigureAwait(false);
    }

    private async Task<IActionResult> Execute(Func<Task<IActionResult>> action)
    {
        try
        {
            return await action().ConfigureAwait(false);
        }
        catch (AiConnectionNotFoundException)
        {
            return NotFound();
        }
        catch (AiConnectionValidationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (AiConnectionConcurrencyException ex)
        {
            return Conflict(ex.Message);
        }
        catch (AiConnectionPolicyException ex)
        {
            return ContentStudioAiProblems.Blocked(ex);
        }
    }

    private async Task<bool> CanAccessSiteAsync(IUser user, Guid siteRootKey, CancellationToken cancellationToken) =>
        siteRootKey == Guid.Empty || await _access.CanBrowseAsync(user, siteRootKey, cancellationToken).ConfigureAwait(false);

    private IUser? CurrentUser() => _security.BackOfficeSecurity?.CurrentUser;
}

internal static class ContentStudioAiProblems
{
    /// <summary>Fail-closed policy refusal (key ring, consent, egress, missing provider): 422 with a safe reason code.</summary>
    public static ObjectResult Blocked(AiConnectionPolicyException ex) =>
        new(new ProblemDetails
        {
            Status = StatusCodes.Status422UnprocessableEntity,
            Title = "BlockedByPolicy",
            Detail = ex.Message,
            Extensions = { ["reason"] = ex.Reason },
        })
        {
            StatusCode = StatusCodes.Status422UnprocessableEntity,
        };
}
