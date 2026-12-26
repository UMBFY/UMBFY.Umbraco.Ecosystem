using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.Collaboration.Teamwork;

/// <summary>
/// Resource-scoped durable discussions. Unlike presence, this is a request/response API:
/// Redis is not required and responses are never broadcast to other users.
/// </summary>
[ApiController]
[Authorize(Policy = "BackOfficeAccess")]
[Route("umbraco/management/api/v1/umbfy/collaboration/discussions/{kind}/{resourceKey:guid}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(32768)]
public sealed class DiscussionsController(IDiscussionStore store, IDiscussionResourceAccess access, IDiscussionMentionDirectory? directory = null,
    IDiscussionInboxInvalidation? invalidation = null) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(string kind, Guid resourceKey, [FromQuery] bool? resolved = null,
        [FromQuery] int skip = 0, [FromQuery] int take = 25, CancellationToken cancellationToken = default)
    {
        if (!DiscussionRules.ValidPage(skip, take))
            return BadRequest("Invalid paging.");

        return await WithResource(kind, resourceKey, cancellationToken, (resource, actor) =>
        {
            DiscussionPage<DiscussionThread> page = store.ListThreads(resource, resolved, skip, take);
            return Ok(new DiscussionPage<DiscussionThreadResponse>(
                page.Items.Select(item => Map(item, actor.Key)).ToArray(), page.Total));
        }).ConfigureAwait(false);
    }

    [HttpPost]
    public async Task<IActionResult> Create(string kind, Guid resourceKey, [FromBody] DiscussionBodyRequest request,
        CancellationToken cancellationToken = default)
    {
        string? body = DiscussionRules.NormalizeBody(request.Body);
        if (body is null || !ValidMentions(request.MentionedUserKeys))
            return BadRequest("Enter a comment of at most 4000 characters and at most 10 mentions.");

        return await WithResourceAsync(kind, resourceKey, cancellationToken, async (resource, actor) =>
        {
            IReadOnlyList<DiscussionNotificationRecipient>? recipients = await ResolveRecipients(
                resource, actor.Key, request.MentionedUserKeys, [], cancellationToken).ConfigureAwait(false);
            if (recipients is null)
                return BadRequest("A selected mention is no longer available.");
            DiscussionThread thread = store.CreateThread(resource, actor, body, recipients);
            if (invalidation is not null)
                await invalidation.NotifyAsync(recipients.Select(recipient => recipient.Key)).ConfigureAwait(false);
            return Ok(Map(thread, actor.Key));
        }).ConfigureAwait(false);
    }

    [HttpGet("{threadKey:guid}")]
    public Task<IActionResult> Find(string kind, Guid resourceKey, Guid threadKey, CancellationToken cancellationToken = default) =>
        WithResource(kind, resourceKey, cancellationToken, (resource, actor) =>
        {
            DiscussionThread? thread = store.FindThread(resource, threadKey);
            return thread is null ? NotFound() : Ok(Map(thread, actor.Key));
        });

    [HttpGet("mentions")]
    public Task<IActionResult> Mentions(string kind, Guid resourceKey, [FromQuery] string? search,
        CancellationToken cancellationToken = default)
    {
        string query = search?.Trim() ?? string.Empty;
        if (query.Length is < 2 or > 80)
            return Task.FromResult<IActionResult>(BadRequest("Enter 2–80 characters."));
        return WithResourceAsync(kind, resourceKey, cancellationToken, async (resource, actor) =>
            Ok(directory is null ? Array.Empty<DiscussionMention>() : await directory.SearchAsync(actor.Key, resource, query, cancellationToken).ConfigureAwait(false)));
    }

    [HttpGet("{threadKey:guid}/replies")]
    public async Task<IActionResult> Replies(string kind, Guid resourceKey, Guid threadKey,
        [FromQuery] int skip = 0, [FromQuery] int take = 25, CancellationToken cancellationToken = default)
    {
        if (!DiscussionRules.ValidPage(skip, take))
            return BadRequest("Invalid paging.");

        return await WithResource(kind, resourceKey, cancellationToken, (resource, actor) =>
        {
            DiscussionPage<DiscussionReply>? page = store.ListReplies(resource, threadKey, skip, take);
            return page is null
                ? NotFound()
                : Ok(new DiscussionPage<DiscussionReplyResponse>(
                    page.Items.Select(item => Map(item, actor.Key)).ToArray(), page.Total));
        }).ConfigureAwait(false);
    }

    [HttpPost("{threadKey:guid}/replies")]
    public async Task<IActionResult> Reply(string kind, Guid resourceKey, Guid threadKey,
        [FromBody] DiscussionBodyRequest request, CancellationToken cancellationToken = default)
    {
        string? body = DiscussionRules.NormalizeBody(request.Body);
        if (body is null || !ValidMentions(request.MentionedUserKeys))
            return BadRequest("Enter a reply of at most 4000 characters and at most 10 mentions.");

        return await WithResourceAsync(kind, resourceKey, cancellationToken, async (resource, actor) =>
        {
            DiscussionThread? thread = store.FindThread(resource, threadKey);
            if (thread is null || thread.Deleted || thread.Resolved)
                return Conflict("Discussion is unavailable or resolved. Refresh and try again.");
            IReadOnlyList<DiscussionNotificationRecipient>? recipients = await ResolveRecipients(
                resource, actor.Key, request.MentionedUserKeys,
                store.ListThreadParticipants(resource, threadKey).Prepend(thread.AuthorKey).Distinct().ToArray(), cancellationToken).ConfigureAwait(false);
            if (recipients is null)
                return BadRequest("A selected mention is no longer available.");
            DiscussionReply? reply = store.AddReply(resource, threadKey, actor, body, recipients);
            if (reply is null)
                return Conflict("Discussion is unavailable or resolved. Refresh and try again.");
            if (invalidation is not null)
                await invalidation.NotifyAsync(recipients.Select(recipient => recipient.Key)).ConfigureAwait(false);
            return Ok(Map(reply, actor.Key));
        }).ConfigureAwait(false);
    }

    [HttpPut("{threadKey:guid}")]
    public async Task<IActionResult> EditThread(string kind, Guid resourceKey, Guid threadKey,
        [FromBody] DiscussionEditRequest request, CancellationToken cancellationToken = default)
    {
        string? body = DiscussionRules.NormalizeBody(request.Body);
        if (body is null || request.Version <= 0)
            return BadRequest("Invalid comment or version.");

        return await WithResource(kind, resourceKey, cancellationToken, (resource, actor) =>
            Changed(store.ChangeThread(resource, threadKey, actor, request.Version, DiscussionThreadChange.Edit, body)))
            .ConfigureAwait(false);
    }

    [HttpPut("{threadKey:guid}/resolution")]
    public async Task<IActionResult> ResolveThread(string kind, Guid resourceKey, Guid threadKey,
        [FromBody] DiscussionResolutionRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Version <= 0 || request.Resolved is null)
            return BadRequest("Invalid resolution or version.");

        return await WithResource(kind, resourceKey, cancellationToken, (resource, actor) =>
            Changed(store.ChangeThread(resource, threadKey, actor, request.Version,
                request.Resolved == true ? DiscussionThreadChange.Resolve : DiscussionThreadChange.Reopen, string.Empty)))
            .ConfigureAwait(false);
    }

    [HttpDelete("{threadKey:guid}")]
    public async Task<IActionResult> DeleteThread(string kind, Guid resourceKey, Guid threadKey,
        [FromQuery] int version, CancellationToken cancellationToken = default)
    {
        if (version <= 0)
            return BadRequest("Invalid version.");

        return await WithResource(kind, resourceKey, cancellationToken, (resource, actor) =>
            Changed(store.ChangeThread(resource, threadKey, actor, version, DiscussionThreadChange.Delete, string.Empty)))
            .ConfigureAwait(false);
    }

    [HttpPut("{threadKey:guid}/replies/{replyKey:guid}")]
    public async Task<IActionResult> EditReply(string kind, Guid resourceKey, Guid threadKey, Guid replyKey,
        [FromBody] DiscussionEditRequest request, CancellationToken cancellationToken = default)
    {
        string? body = DiscussionRules.NormalizeBody(request.Body);
        if (body is null || request.Version <= 0)
            return BadRequest("Invalid reply or version.");

        return await WithResource(kind, resourceKey, cancellationToken, (resource, actor) =>
            Changed(store.ChangeReply(resource, threadKey, replyKey, actor, request.Version, body, false)))
            .ConfigureAwait(false);
    }

    [HttpDelete("{threadKey:guid}/replies/{replyKey:guid}")]
    public async Task<IActionResult> DeleteReply(string kind, Guid resourceKey, Guid threadKey, Guid replyKey,
        [FromQuery] int version, CancellationToken cancellationToken = default)
    {
        if (version <= 0)
            return BadRequest("Invalid version.");

        return await WithResource(kind, resourceKey, cancellationToken, (resource, actor) =>
            Changed(store.ChangeReply(resource, threadKey, replyKey, actor, version, string.Empty, true)))
            .ConfigureAwait(false);
    }

    private Task<IActionResult> WithResource(string kind, Guid resourceKey, CancellationToken cancellationToken,
        Func<DiscussionResource, DiscussionActor, IActionResult> action) =>
        WithResourceAsync(kind, resourceKey, cancellationToken, (resource, actor) => Task.FromResult(action(resource, actor)));

    private async Task<IActionResult> WithResourceAsync(string kind, Guid resourceKey, CancellationToken cancellationToken,
        Func<DiscussionResource, DiscussionActor, Task<IActionResult>> action)
    {
        // Identity, including authorship, is never accepted from the request body.
        if (User.Identity is not { IsAuthenticated: true } identity ||
            identity.GetUserKey() is not Guid actorKey || actorKey == Guid.Empty)
            return Unauthorized();

        DiscussionResource? resource = DiscussionResource.Create(kind, resourceKey);
        if (resource is null || !await access.CanAccessAsync(actorKey, resource, cancellationToken).ConfigureAwait(false))
            return NotFound();

        cancellationToken.ThrowIfCancellationRequested();
        string name = CollaborationDisplayName.Sanitize(
            User.FindFirstValue(ClaimTypes.GivenName) ?? User.FindFirstValue(ClaimTypes.Name));
        return await action(resource, new DiscussionActor(actorKey, name)).ConfigureAwait(false);
    }

    private static bool ValidMentions(IReadOnlyList<Guid>? keys) =>
        keys is null || (keys.Count <= DiscussionRules.MaximumMentions && keys.All(key => key != Guid.Empty));

    private async Task<IReadOnlyList<DiscussionNotificationRecipient>?> ResolveRecipients(DiscussionResource resource,
        Guid sender, IReadOnlyList<Guid>? mentions, IReadOnlyList<Guid> participants, CancellationToken cancellationToken)
    {
        List<DiscussionNotificationRecipient> recipients = [];
        foreach (Guid key in (mentions ?? []).Distinct().Where(key => key != sender))
        {
            if (!await access.CanAccessAsync(key, resource, cancellationToken).ConfigureAwait(false))
                return null;
            recipients.Add(new(key, "mention"));
        }

        foreach (Guid participant in participants.Where(key => key != Guid.Empty && key != sender && !recipients.Any(item => item.Key == key)))
        {
            if (await access.CanAccessAsync(participant, resource, cancellationToken).ConfigureAwait(false))
                recipients.Add(new(participant, "reply"));
        }

        return DiscussionNotificationRules.Deduplicate(sender, recipients);
    }

    private IActionResult Changed(bool changed) =>
        changed ? NoContent() : Conflict("The discussion changed or this action is not allowed. Refresh and try again.");

    private static DiscussionThreadResponse Map(DiscussionThread thread, Guid viewer) => new(
        thread.ThreadKey, thread.AuthorName, thread.Deleted ? string.Empty : thread.Body,
        thread.Resolved, thread.Deleted, thread.Version, thread.CreatedUtc, thread.UpdatedUtc,
        thread.AuthorKey == viewer && !thread.Deleted);

    private static DiscussionReplyResponse Map(DiscussionReply reply, Guid viewer) => new(
        reply.ReplyKey, reply.AuthorName, reply.Deleted ? string.Empty : reply.Body, reply.Deleted,
        reply.Version, reply.CreatedUtc, reply.UpdatedUtc, reply.AuthorKey == viewer && !reply.Deleted);
}

public sealed record DiscussionBodyRequest(string? Body, IReadOnlyList<Guid>? MentionedUserKeys = null);
public sealed record DiscussionEditRequest(string? Body, int Version);
public sealed record DiscussionResolutionRequest(bool? Resolved, int Version);
public sealed record DiscussionThreadResponse(Guid ThreadKey, string AuthorName, string Body, bool Resolved,
    bool Deleted, int Version, DateTime CreatedUtc, DateTime UpdatedUtc, bool IsAuthor);
public sealed record DiscussionReplyResponse(Guid ReplyKey, string AuthorName, string Body, bool Deleted,
    int Version, DateTime CreatedUtc, DateTime UpdatedUtc, bool IsAuthor);
