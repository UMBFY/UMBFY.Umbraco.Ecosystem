using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Umbraco.Extensions;
using UMBFY.Umbraco.Collaboration.Services;

namespace UMBFY.Umbraco.Collaboration.Teamwork;

[ApiController]
[Authorize(Policy = "BackOfficeAccess")]
[Route("umbraco/management/api/v1/umbfy/collaboration/inbox")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DiscussionInboxController(IDiscussionInboxStore store, IDiscussionResourceAccess access, IDiscussionStore discussions,
    ICollaborationResourceDisplayNameLookup? names = null, IDiscussionInboxInvalidation? invalidation = null,
    IDiscussionPropertyAccess? properties = null) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid? after = null, [FromQuery] bool unreadOnly = false,
        [FromQuery] int take = 25, CancellationToken cancellationToken = default)
    {
        if (Recipient() is not Guid recipient)
            return Unauthorized();
        if (!DiscussionRules.ValidPage(0, take))
            return BadRequest("Invalid paging.");

        long? cursor = after.HasValue ? store.FindCursor(recipient, after.Value) : long.MaxValue;
        if (!cursor.HasValue)
            return NotFound();

        // Filter before pagination, so unauthorized rows cannot inflate totals or expose resource keys.
        bool managesTasks = await access.CanManageTasksAsync(recipient, cancellationToken).ConfigureAwait(false);
        List<DiscussionInboxResponse> items = [];
        Dictionary<DiscussionResource, bool> permissions = [];
        Dictionary<Guid, DiscussionThread?> threads = [];
        long before = cursor.Value;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<DiscussionInboxItem> batch = store.List(recipient, before, unreadOnly, 100);
            foreach (DiscussionInboxItem item in batch)
            {
                cancellationToken.ThrowIfCancellationRequested();
                before = item.Id;
                if (!permissions.TryGetValue(item.Resource, out bool allowed))
                {
                    allowed = await access.CanAccessAsync(recipient, item.Resource, cancellationToken).ConfigureAwait(false);
                    permissions[item.Resource] = allowed;
                }

                if (!allowed || !await CanReadThreadAsync(item, recipient, threads, cancellationToken).ConfigureAwait(false))
                    continue;
                if (items.Count == take)
                    return Ok(new DiscussionInboxPage(items, items[^1].Key));
                items.Add(new(item.Key, item.Resource.Kind, item.Resource.Key, item.ThreadKey,
                    item.EventType, item.CreatedUtc, item.Read, names?.TryGetDisplayName(item.Resource.ToCollaborationResource()) ?? "Discussion item",
                    threads.TryGetValue(item.ThreadKey, out DiscussionThread? thread) && thread is not null
                        ? await PropertyDiscussionProjection.ViewAsync(properties, recipient, item.Resource, thread, cancellationToken, managesTasks).ConfigureAwait(false) : null,
                    thread is not null ? EditorialTaskRules.View(thread, recipient, managesTasks) : null, thread?.ResourceCulture));
            }

            if (batch.Count < 100)
                return Ok(new DiscussionInboxPage(items, null));
        }
    }

    [HttpGet("unread-count")]
    public async Task<IActionResult> UnreadCount(CancellationToken cancellationToken = default)
    {
        if (Recipient() is not Guid recipient)
            return Unauthorized();

        long count = 0, before = long.MaxValue;
        Dictionary<DiscussionResource, bool> permissions = [];
        Dictionary<Guid, DiscussionThread?> threads = [];
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<DiscussionInboxItem> batch = store.List(recipient, before, true, 100);
            foreach (DiscussionInboxItem item in batch)
            {
                cancellationToken.ThrowIfCancellationRequested();
                before = item.Id;
                if (!permissions.TryGetValue(item.Resource, out bool allowed))
                {
                    allowed = await access.CanAccessAsync(recipient, item.Resource, cancellationToken).ConfigureAwait(false);
                    permissions[item.Resource] = allowed;
                }

                if (allowed && await CanReadThreadAsync(item, recipient, threads, cancellationToken).ConfigureAwait(false))
                    count++;
            }

            if (batch.Count < 100)
                return Ok(new DiscussionUnreadCount(count));
        }
    }

    [HttpPut("{key:guid}")]
    public async Task<IActionResult> Change(Guid key, [FromBody] DiscussionInboxChange request,
        CancellationToken cancellationToken = default)
    {
        if (Recipient() is not Guid recipient)
            return Unauthorized();
        if (request.Action is not ("read" or "unread" or "dismiss"))
            return BadRequest("Invalid inbox action.");

        DiscussionInboxItem? item = store.Find(recipient, key);
        if (item is null || !await access.CanAccessAsync(recipient, item.Resource, cancellationToken).ConfigureAwait(false) ||
            !await CanReadThreadAsync(item, recipient, [], cancellationToken).ConfigureAwait(false))
            return NotFound();

        cancellationToken.ThrowIfCancellationRequested();
        if (!store.Change(recipient, key, request.Action))
            return NotFound();
        if (invalidation is not null)
            await invalidation.NotifyAsync([recipient]).ConfigureAwait(false);
        return NoContent();
    }

    private async Task<bool> CanReadThreadAsync(DiscussionInboxItem item, Guid recipient,
        Dictionary<Guid, DiscussionThread?> threads, CancellationToken cancellationToken)
    {
        // Never expose a missing, deleted or culture-restricted thread.
        if (!threads.TryGetValue(item.ThreadKey, out DiscussionThread? thread))
        {
            thread = discussions.FindThread(item.Resource, item.ThreadKey);
            threads[item.ThreadKey] = thread;
        }
        return thread is { Deleted: false } &&
            (!EditorialTaskReminderRules.IsReminder(item.EventType) ||
             EditorialTaskReminderRules.EventKey(thread, recipient, item.EventType) == item.Key) &&
            await PropertyDiscussionProjection.CanReadAsync(properties, recipient, item.Resource, thread, cancellationToken).ConfigureAwait(false);
    }

    private Guid? Recipient() =>
        User.Identity is { IsAuthenticated: true } identity && identity.GetUserKey() is Guid key && key != Guid.Empty
            ? key : null;
}

public sealed record DiscussionInboxChange(string Action);

public sealed record DiscussionUnreadCount(long Count);
