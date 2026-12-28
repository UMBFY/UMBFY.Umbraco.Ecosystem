using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.Collaboration.Teamwork;

[ApiController]
[Authorize(Policy = "BackOfficeAccess")]
[Route("umbraco/management/api/v1/umbfy/collaboration/discussions/{kind}/{resourceKey:guid}/reservation")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(4096)]
public sealed class EditReservationsController(IEditReservationStore store, IDiscussionResourceAccess access,
    IDiscussionPropertyAccess properties, EditReservationSettings settings, IOptionsMonitor<CollaborationOptions> collaboration) : ControllerBase
{
    [HttpGet]
    public Task<IActionResult> Get(string kind, Guid resourceKey, [FromQuery] string? resourceCulture, CancellationToken cancellationToken) =>
        ExecuteAsync(kind, resourceKey, resourceCulture, null, null, cancellationToken);

    [HttpPost]
    public Task<IActionResult> Change(string kind, Guid resourceKey, [FromQuery] string? resourceCulture,
        [FromBody] EditReservationRequest request, CancellationToken cancellationToken)
    {
        EditReservationAction? action = request.Action switch
        {
            "acquire" => EditReservationAction.Acquire, "renew" => EditReservationAction.Renew,
            "release" => EditReservationAction.Release, _ => null,
        };
        if (action is null || (action == EditReservationAction.Acquire ? request.ReservationId is not null :
                request.ReservationId is null || request.ReservationId == Guid.Empty))
            return Task.FromResult<IActionResult>(BadRequest());
        return ExecuteAsync(kind, resourceKey, resourceCulture, action, request.ReservationId, cancellationToken);
    }

    private async Task<IActionResult> ExecuteAsync(string kind, Guid resourceKey, string? culture,
        EditReservationAction? action, Guid? reservationId, CancellationToken cancellationToken)
    {
        if (User.Identity is not { IsAuthenticated: true } identity ||
            identity.GetUserKey() is not Guid actorKey || actorKey == Guid.Empty) return Unauthorized();
        if (!DiscussionRules.ValidCulture(culture)) return BadRequest();
        DiscussionResource? resource = DiscussionResource.Create(kind, resourceKey);
        if (resource is null || !await access.CanAccessAsync(actorKey, resource, cancellationToken).ConfigureAwait(false)) return NotFound();
        EditReservationOptions policy = settings.Get();
        if (!collaboration.CurrentValue.Enabled || !policy.Enabled)
            return action is null ? Ok(new EditReservationResponse(false, policy.DurationMinutes, false, null)) : NotFound();

        DiscussionResourceLanguages? languages = await properties.ResourceLanguagesAsync(actorKey, resource, cancellationToken).ConfigureAwait(false);
        if (languages is null || !languages.TryResolve(culture, out string? canonical)) return NotFound();
        bool admin = await access.CanManageTasksAsync(actorKey, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var scope = new EditReservationScope(resource, canonical);
        if (action is { } change)
        {
            var actor = new DiscussionActor(actorKey, CollaborationDisplayName.Sanitize(
                User.FindFirstValue(ClaimTypes.GivenName) ?? User.FindFirstValue(ClaimTypes.Name)), admin);
            if (!store.Change(scope, actor, change, reservationId, policy.DurationMinutes)) return Conflict();
        }
        EditReservation? lease = store.Get(scope);
        EditReservationView? view = lease is null ? null : new(lease.ReservationId, lease.OwnerName, lease.ExpiresUtc,
            lease.OwnerKey == actorKey, lease.OwnerKey == actorKey || admin);
        return Ok(new EditReservationResponse(true, policy.DurationMinutes, policy.AutoRenew, view));
    }
}

public sealed record EditReservationRequest(string? Action, Guid? ReservationId);
public sealed record EditReservationView(Guid ReservationId, string OwnerName, DateTime ExpiresUtc, bool IsOwner, bool CanRelease);
public sealed record EditReservationResponse(bool Enabled, int DurationMinutes, bool AutoRenew, EditReservationView? Reservation);
