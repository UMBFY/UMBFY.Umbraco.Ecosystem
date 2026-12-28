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
    IDiscussionInboxInvalidation? invalidation = null, IDiscussionPropertyAccess? properties = null, IEditorialTaskStore? tasks = null, ActivityHistoryRecorder? history = null) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(string kind, Guid resourceKey, [FromQuery] bool? resolved = null,
        [FromQuery] int skip = 0, [FromQuery] int take = 25, CancellationToken cancellationToken = default,
        [FromQuery] string? propertyAlias = null, [FromQuery] string? culture = null, [FromQuery] string? resourceCulture = null,
        [FromQuery] Guid? blockKey = null)
    {
        if (!DiscussionRules.ValidPage(skip, take) || (propertyAlias is null && (culture is not null || blockKey is not null)) || blockKey == Guid.Empty ||
            propertyAlias?.Length > 256 || culture?.Length > 80 || !DiscussionRules.ValidCulture(resourceCulture) ||
            (resourceCulture is not null && propertyAlias is not null))
            return BadRequest("Invalid paging, field or language.");

        return await WithResourceAsync(kind, resourceKey, cancellationToken, async (resource, actor) =>
        {
            PropertyDiscussionTarget? field = propertyAlias is not null && properties is not null
                ? await ResolveTargetAsync(actor.Key, resource, propertyAlias, culture, blockKey, cancellationToken).ConfigureAwait(false)
                : null;
            if (propertyAlias is not null && field is null)
                return NotFound();

            string? selected = null;
            if (resourceCulture is not null)
            {
                DiscussionResourceLanguages? available = properties is null ? null :
                    await properties.ResourceLanguagesAsync(actor.Key, resource, cancellationToken).ConfigureAwait(false);
                if (available is null || !available.TryResolve(resourceCulture, out selected)) return NotFound();
            }

            // Filter before counting/paging: a variant-restricted editor cannot infer hidden discussions.
            int offset = 0;
            long total = 0;
            List<DiscussionThreadResponse> items = [];
            Dictionary<(bool WholeItem, string? Culture), bool> languagePermissions = [];
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                DiscussionPage<DiscussionThread> page = store.ListThreads(resource, resolved, offset, 100, field?.PropertyKey, field?.Culture);
                foreach (DiscussionThread thread in page.Items)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    // A property scope excludes block scopes; a block scope matches the exact saved element.
                    if (field is not null && (thread.Property?.BlockKey != field.BlockKey ||
                        thread.Property?.BlockTypeKey != field.BlockTypeKey)) continue;
                    // Shared fields and legacy item-wide threads remain visible in every selected workspace.
                    if (selected is not null && thread.EffectiveCulture is string language &&
                        !string.Equals(language, selected, StringComparison.OrdinalIgnoreCase)) continue;
                    // Cache authorization for the resource and persisted culture during this request.
                    if (thread.Property is not null && thread.ResourceCulture is not null) continue;
                    var permissionKey = (thread.Property is null, thread.EffectiveCulture);
                    if (!languagePermissions.TryGetValue(permissionKey, out bool allowed))
                    {
                        allowed = await PropertyDiscussionProjection.CanReadAsync(properties, actor.Key, resource, thread, cancellationToken).ConfigureAwait(false);
                        languagePermissions[permissionKey] = allowed;
                    }
                    if (!allowed) continue;
                    if (total++ >= skip && items.Count < take)
                        items.Add(await MapAsync(resource, thread, actor, cancellationToken).ConfigureAwait(false));
                }
                if (page.Items.Count < 100 || offset + page.Items.Count >= page.Total)
                    return Ok(new DiscussionPage<DiscussionThreadResponse>(items, total));
                offset += page.Items.Count;
            }
        }).ConfigureAwait(false);
    }

    [HttpGet("languages")]
    public Task<IActionResult> Languages(string kind, Guid resourceKey, CancellationToken cancellationToken = default) =>
        WithResourceAsync(kind, resourceKey, cancellationToken, async (resource, actor) =>
        {
            DiscussionResourceLanguages? available = properties is null ? null :
                await properties.ResourceLanguagesAsync(actor.Key, resource, cancellationToken).ConfigureAwait(false);
            return available is null ? NotFound() : Ok(available);
        });

    [HttpGet("property")]
    public Task<IActionResult> Property(string kind, Guid resourceKey, [FromQuery] string alias,
        [FromQuery] string? culture = null, CancellationToken cancellationToken = default, [FromQuery] Guid? blockKey = null)
    {
        if (string.IsNullOrWhiteSpace(alias) || alias.Length > 256 || culture?.Length > 80 || blockKey == Guid.Empty)
            return Task.FromResult<IActionResult>(BadRequest("Invalid field."));
        return WithResourceAsync(kind, resourceKey, cancellationToken, async (resource, actor) =>
        {
            PropertyDiscussionTarget? resolved = properties is null ? null :
                await ResolveTargetAsync(actor.Key, resource, alias, culture, blockKey, cancellationToken).ConfigureAwait(false);
            return resolved is null ? NotFound() : Ok(resolved);
        });
    }

    [HttpGet("blocks")]
    public Task<IActionResult> Blocks(string kind, Guid resourceKey, [FromQuery] string alias,
        [FromQuery] string? culture = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(alias) || alias.Length > 256 || culture?.Length > 80)
            return Task.FromResult<IActionResult>(BadRequest("Invalid field."));
        return WithResourceAsync(kind, resourceKey, cancellationToken, async (resource, actor) =>
        {
            IReadOnlyList<DiscussionBlock>? blocks = properties is null ? null :
                await properties.ListBlocksAsync(actor.Key, resource, alias, culture, cancellationToken).ConfigureAwait(false);
            return blocks is null ? NotFound() : Ok(blocks);
        });
    }

    private async Task<PropertyDiscussionTarget?> ResolveTargetAsync(Guid actor, DiscussionResource resource,
        string alias, string? culture, Guid? blockKey, CancellationToken cancellationToken)
    {
        if (properties is null) return null;
        PropertyDiscussionTarget? field = await properties.ResolveAsync(actor, resource, alias, culture, cancellationToken).ConfigureAwait(false);
        if (field is null || blockKey is null) return field;
        // A client GUID is only a selector. Its identity, type and display name come from the saved property.
        IReadOnlyList<DiscussionBlock>? blocks = await properties.ListBlocksAsync(actor, resource, alias, field.Culture, cancellationToken, field.PropertyKey).ConfigureAwait(false);
        DiscussionBlock? block = blocks?.SingleOrDefault(candidate => candidate.Key == blockKey);
        return block is null ? null : field with { BlockKey = block.Key, BlockTypeKey = block.TypeKey, BlockName = block.Name };
    }

    [HttpPost]
    public async Task<IActionResult> Create(string kind, Guid resourceKey, [FromBody] DiscussionBodyRequest request,
        CancellationToken cancellationToken = default)
    {
        string? body = DiscussionRules.NormalizeBody(request.Body);
        if (body is null || !ValidMentions(request.MentionedUserKeys) ||
            !DiscussionRules.ValidCulture(request.ResourceCulture) ||
            (request.Property is not null && (!PropertyDiscussionRules.ValidInput(request.Property) || request.ResourceCulture is not null)))
            return BadRequest("Enter a valid comment, field and at most 10 mentions.");

        return await WithResourceAsync(kind, resourceKey, cancellationToken, async (resource, actor) =>
        {
            PropertyDiscussion? anchor = null;
            string? resourceCulture = null;
            if (request.Property is { } input)
            {
                PropertyDiscussionTarget? field = properties is null ? null : await ResolveTargetAsync(
                    actor.Key, resource, input.Alias!, input.Culture, input.BlockKey, cancellationToken).ConfigureAwait(false);
                if (field is null || field.BlockTypeKey != input.BlockTypeKey)
                    return NotFound();

                DiscussionActor? assignee = null;
                if (input.AssigneeKey is Guid assigneeKey)
                {
                    if (assigneeKey == actor.Key || !await CanReceiveAsync(assigneeKey, resource, field.Culture, cancellationToken).ConfigureAwait(false))
                        return BadRequest("Select an editor with access to this field.");
                    assignee = await properties!.FindAssigneeAsync(assigneeKey, cancellationToken).ConfigureAwait(false);
                    if (assignee is null)
                        return BadRequest("A selected editor is no longer available.");
                }

                anchor = new(field.PropertyKey, field.PropertyName, field.Culture, input.RequestType!,
                    assignee?.Key, assignee?.DisplayName, input.RequestType == "change-request" ? "open" : null,
                    field.BlockKey, field.BlockTypeKey, field.BlockName);
            }

            else
            {
                DiscussionResourceLanguages? available = properties is null ? null :
                    await properties.ResourceLanguagesAsync(actor.Key, resource, cancellationToken).ConfigureAwait(false);
                if (available is null) return NotFound();
                if (!available.TryResolve(request.ResourceCulture, out resourceCulture))
                    return BadRequest("Choose an available saved language, or leave language empty for invariant items.");
            }

            IReadOnlyList<DiscussionNotificationRecipient>? recipients = await ResolveRecipients(
                resource, actor.Key, request.MentionedUserKeys, [], cancellationToken, anchor is null ? resourceCulture : anchor.Culture).ConfigureAwait(false);
            if (recipients is null)
                return BadRequest("A selected mention is no longer available.");
            if (anchor?.AssigneeKey is Guid assigned)
                recipients = DiscussionNotificationRules.Deduplicate(actor.Key, recipients.Append(new(assigned, "assignment")));
            DiscussionThread thread = store.CreateThread(resource, actor, body, recipients, anchor, resourceCulture);
            history?.Record(resource, actor.Key, EditorialTaskRules.For(thread) is null ? "discussion-created" : "task-created", thread);
            if (invalidation is not null)
                await invalidation.NotifyAsync(recipients.Select(recipient => recipient.Key)).ConfigureAwait(false);
            return Ok(await MapAsync(resource, thread, actor, cancellationToken).ConfigureAwait(false));
        }).ConfigureAwait(false);
    }

    [HttpPost("tasks")]
    public Task<IActionResult> CreateTask(string kind, Guid resourceKey, [FromBody] EditorialTaskCreate request,
        CancellationToken cancellationToken = default)
    {
        string? body = DiscussionRules.NormalizeBody(request.Body);
        if (body is null || !EditorialTaskRules.ValidDetails(request.Title, request.Priority, request.DueDate) ||
            request.AssigneeKey is not Guid key || key == Guid.Empty || !DiscussionRules.ValidCulture(request.ResourceCulture))
            return Task.FromResult<IActionResult>(BadRequest("Enter a title, description, priority and assignee."));
        return WithResourceAsync(kind, resourceKey, cancellationToken, async (resource, actor) =>
        {
            if (tasks is null || properties is null) return NotFound();
            DiscussionResourceLanguages? available = await properties.ResourceLanguagesAsync(actor.Key, resource, cancellationToken).ConfigureAwait(false);
            if (available is null) return NotFound();
            if (!available.TryResolve(request.ResourceCulture, out string? resourceCulture))
                return BadRequest("Choose an available saved language, or leave language empty for invariant items.");
            if (!await CanReceiveAsync(key, resource, resourceCulture, cancellationToken).ConfigureAwait(false) ||
                await properties.FindAssigneeAsync(key, cancellationToken).ConfigureAwait(false) is not { } assignee)
                return BadRequest("Select an available editor with access to this resource.");
            EditorialTask task = new(assignee.Key, assignee.DisplayName, "open",
                request.Title!.Trim(), request.Priority!, request.DueDate);
            IReadOnlyList<DiscussionNotificationRecipient> recipients = DiscussionNotificationRules.Deduplicate(actor.Key, [new(key, "assignment")]);
            DiscussionThread thread = tasks.CreateTask(resource, actor, body, task, recipients, resourceCulture);
            history?.Record(resource, actor.Key, "task-created", thread);
            if (invalidation is not null) await invalidation.NotifyAsync(recipients.Select(r => r.Key)).ConfigureAwait(false);
            return Ok(await MapAsync(resource, thread, actor, cancellationToken).ConfigureAwait(false));
        });
    }

    [HttpPut("{threadKey:guid}/task")]
    public Task<IActionResult> UpdateTask(string kind, Guid resourceKey, Guid threadKey,
        [FromBody] EditorialTaskUpdate request, CancellationToken cancellationToken = default)
    {
        if (request.Version <= 0 || request.AssigneeKey == Guid.Empty ||
            !EditorialTaskRules.ValidDetails(request.Title, request.Priority, request.DueDate))
            return Task.FromResult<IActionResult>(BadRequest("Invalid task details."));
        return WithThreadAsync(kind, resourceKey, threadKey, cancellationToken, async (resource, actor, thread) =>
        {
            if (tasks is null || properties is null || EditorialTaskRules.For(thread) is not { } existing ||
                thread.Deleted || thread.Resolved || !(actor.ManagesTasks || thread.AuthorKey == actor.Key) || thread.Version != request.Version)
                return Changed(false);
            Guid key = request.AssigneeKey ?? existing.AssigneeKey;
            if ((thread.Property is not null && key == thread.AuthorKey) ||
                !await CanReceiveAsync(key, resource, thread.EffectiveCulture, cancellationToken).ConfigureAwait(false) ||
                await properties.FindAssigneeAsync(key, cancellationToken).ConfigureAwait(false) is not { } assignee)
                return BadRequest("Select an available editor with access to this resource.");
            bool reassigned = key != existing.AssigneeKey;
            EditorialTask task = new(key, assignee.DisplayName, reassigned ? "open" : existing.State,
                request.Title!.Trim(), request.Priority!, request.DueDate);
            List<DiscussionNotificationRecipient> recipients = [new(key, reassigned ? "assignment" : "request-update")];
            if (reassigned && await CanReceiveAsync(existing.AssigneeKey, resource, thread.EffectiveCulture, cancellationToken).ConfigureAwait(false))
                recipients.Add(new(existing.AssigneeKey, "request-update"));
            // An administrator changed it for the creator, who should know when still around.
            if (thread.AuthorKey != actor.Key && await CanReceiveAsync(thread.AuthorKey, resource, thread.EffectiveCulture, cancellationToken).ConfigureAwait(false))
                recipients.Add(new(thread.AuthorKey, "request-update"));
            var deduped = DiscussionNotificationRules.Deduplicate(actor.Key, recipients);
            bool changed = tasks.UpdateTask(resource, threadKey, actor, request.Version, task, reassigned, deduped);
            if (changed) history?.Record(resource, actor.Key, "task-updated", thread);
            if (changed && invalidation is not null) await invalidation.NotifyAsync(deduped.Select(r => r.Key)).ConfigureAwait(false);
            return Changed(changed);
        });
    }

    [HttpGet("{threadKey:guid}")]
    public Task<IActionResult> Find(string kind, Guid resourceKey, Guid threadKey, CancellationToken cancellationToken = default) =>
        WithResourceAsync(kind, resourceKey, cancellationToken, async (resource, actor) =>
        {
            DiscussionThread? thread = await ReadThreadAsync(resource, threadKey, actor.Key, cancellationToken).ConfigureAwait(false);
            return thread is null ? NotFound() : Ok(await MapAsync(resource, thread, actor, cancellationToken).ConfigureAwait(false));
        });

    [HttpGet("mentions")]
    public Task<IActionResult> Mentions(string kind, Guid resourceKey, [FromQuery] string? search,
        CancellationToken cancellationToken = default, [FromQuery] string? propertyAlias = null,
        [FromQuery] string? culture = null, [FromQuery] Guid? threadKey = null, [FromQuery] string? resourceCulture = null)
    {
        string query = search?.Trim() ?? string.Empty;
        if (query.Length is < 2 or > 80 || !ValidPeopleScope(propertyAlias, culture, threadKey, resourceCulture))
            return Task.FromResult<IActionResult>(BadRequest("Enter 2–80 characters and a valid scope."));
        return WithPeopleScopeAsync(kind, resourceKey, propertyAlias, culture, threadKey, resourceCulture, cancellationToken,
            async (resource, actor, _, canRead) =>
            {
                IReadOnlyList<DiscussionMention> candidates = directory is null ? [] :
                    await directory.SearchAsync(actor.Key, resource, query, cancellationToken).ConfigureAwait(false);
                List<DiscussionMention> visible = [];
                foreach (DiscussionMention candidate in candidates)
                    if (await canRead(candidate.Key, cancellationToken).ConfigureAwait(false))
                        visible.Add(candidate);
                return Ok(visible);
            });
    }

    /// <summary>
    /// Users this item can be assigned to, with their user groups. Umbraco's own user list needs access to the
    /// Users section, which most editors do not have.
    /// </summary>
    [HttpGet("assignees")]
    public Task<IActionResult> Assignees(string kind, Guid resourceKey, [FromQuery] string? search = null,
        [FromQuery] Guid? after = null, [FromQuery] int take = 25, CancellationToken cancellationToken = default,
        [FromQuery] string? propertyAlias = null, [FromQuery] string? culture = null, [FromQuery] Guid? threadKey = null,
        [FromQuery] string? resourceCulture = null)
    {
        string query = search?.Trim() ?? string.Empty;
        if (query.Length > 80 || !DiscussionRules.ValidPage(0, take) ||
            !ValidPeopleScope(propertyAlias, culture, threadKey, resourceCulture))
            return Task.FromResult<IActionResult>(BadRequest("Invalid search, paging or scope."));
        return WithPeopleScopeAsync(kind, resourceKey, propertyAlias, culture, threadKey, resourceCulture, cancellationToken,
            async (resource, actor, thread, canRead) => Ok(directory is null
                ? new DiscussionAssigneePage([], null, false)
                : await directory.BrowseAssigneesAsync(actor.Key, resource, query, after, take,
                    // A field request cannot be assigned to its creator, also when an administrator edits it.
                    async (user, token) => !(thread?.Property is not null && user == thread.AuthorKey) &&
                        await canRead(user, token).ConfigureAwait(false),
                    cancellationToken).ConfigureAwait(false)));
    }

    [HttpGet("{threadKey:guid}/replies")]
    public async Task<IActionResult> Replies(string kind, Guid resourceKey, Guid threadKey,
        [FromQuery] int skip = 0, [FromQuery] int take = 25, CancellationToken cancellationToken = default)
    {
        if (!DiscussionRules.ValidPage(skip, take))
            return BadRequest("Invalid paging.");

        return await WithResourceAsync(kind, resourceKey, cancellationToken, async (resource, actor) =>
        {
            if (await ReadThreadAsync(resource, threadKey, actor.Key, cancellationToken).ConfigureAwait(false) is null)
                return NotFound();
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
        if (body is null || !ValidMentions(request.MentionedUserKeys) || request.Property is not null)
            return BadRequest("Enter a reply of at most 4000 characters and at most 10 mentions.");

        return await WithResourceAsync(kind, resourceKey, cancellationToken, async (resource, actor) =>
        {
            DiscussionThread? thread = await ReadThreadAsync(resource, threadKey, actor.Key, cancellationToken).ConfigureAwait(false);
            if (thread is null) return NotFound();
            if (thread.Deleted || thread.Resolved)
                return Conflict("Discussion is unavailable or resolved. Refresh and try again.");
            IReadOnlyList<DiscussionNotificationRecipient>? recipients = await ResolveRecipients(
                resource, actor.Key, request.MentionedUserKeys,
                store.ListThreadParticipants(resource, threadKey).Prepend(thread.AuthorKey).Concat(EditorialTaskRules.For(thread)?.AssigneeKey is Guid assignee ? [assignee] : Array.Empty<Guid>()).Distinct().ToArray(), cancellationToken, thread.EffectiveCulture).ConfigureAwait(false);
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

        return await WithThreadAsync(kind, resourceKey, threadKey, cancellationToken, (resource, actor, _) =>
            Task.FromResult(Changed(store.ChangeThread(resource, threadKey, actor, request.Version, DiscussionThreadChange.Edit, body))))
            .ConfigureAwait(false);
    }

    [HttpPut("{threadKey:guid}/resolution")]
    public async Task<IActionResult> ResolveThread(string kind, Guid resourceKey, Guid threadKey,
        [FromBody] DiscussionResolutionRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Version <= 0 || request.Resolved is null)
            return BadRequest("Invalid resolution or version.");

        return await WithThreadAsync(kind, resourceKey, threadKey, cancellationToken, async (resource, actor, thread) =>
        {
            if (EditorialTaskRules.For(thread) is not null)
                return await TransitionAsync(resource, thread, actor, request.Version,
                    request.Resolved == true ? "resolved" : "open", cancellationToken).ConfigureAwait(false);
            bool changed = store.ChangeThread(resource, threadKey, actor, request.Version,
                request.Resolved == true ? DiscussionThreadChange.Resolve : DiscussionThreadChange.Reopen, string.Empty);
            if (changed) history?.Record(resource, actor.Key, request.Resolved == true ? "discussion-resolved" : "discussion-reopened", thread);
            return Changed(changed);
        })
            .ConfigureAwait(false);
    }

    [HttpDelete("{threadKey:guid}")]
    public async Task<IActionResult> DeleteThread(string kind, Guid resourceKey, Guid threadKey,
        [FromQuery] int version, CancellationToken cancellationToken = default)
    {
        if (version <= 0)
            return BadRequest("Invalid version.");

        return await WithThreadAsync(kind, resourceKey, threadKey, cancellationToken, (resource, actor, _) =>
            Task.FromResult(Changed(store.ChangeThread(resource, threadKey, actor, version, DiscussionThreadChange.Delete, string.Empty))))
            .ConfigureAwait(false);
    }

    [HttpPut("{threadKey:guid}/replies/{replyKey:guid}")]
    public async Task<IActionResult> EditReply(string kind, Guid resourceKey, Guid threadKey, Guid replyKey,
        [FromBody] DiscussionEditRequest request, CancellationToken cancellationToken = default)
    {
        string? body = DiscussionRules.NormalizeBody(request.Body);
        if (body is null || request.Version <= 0)
            return BadRequest("Invalid reply or version.");

        return await WithThreadAsync(kind, resourceKey, threadKey, cancellationToken, (resource, actor, _) =>
            Task.FromResult(Changed(store.ChangeReply(resource, threadKey, replyKey, actor, request.Version, body, false))))
            .ConfigureAwait(false);
    }

    [HttpDelete("{threadKey:guid}/replies/{replyKey:guid}")]
    public async Task<IActionResult> DeleteReply(string kind, Guid resourceKey, Guid threadKey, Guid replyKey,
        [FromQuery] int version, CancellationToken cancellationToken = default)
    {
        if (version <= 0)
            return BadRequest("Invalid version.");

        return await WithThreadAsync(kind, resourceKey, threadKey, cancellationToken, (resource, actor, _) =>
            Task.FromResult(Changed(store.ChangeReply(resource, threadKey, replyKey, actor, version, string.Empty, true))))
            .ConfigureAwait(false);
    }

    [HttpPut("{threadKey:guid}/request-status")]
    public Task<IActionResult> RequestStatus(string kind, Guid resourceKey, Guid threadKey,
        [FromBody] DiscussionRequestStatus request, CancellationToken cancellationToken = default)
    {
        if (request.Version <= 0 || request.Status is not ("open" or "in-progress" or "awaiting-review" or "resolved" or "cancelled"))
            return Task.FromResult<IActionResult>(BadRequest("Invalid request status or version."));
        return WithThreadAsync(kind, resourceKey, threadKey, cancellationToken, (resource, actor, thread) =>
            TransitionAsync(resource, thread, actor, request.Version, request.Status!, cancellationToken));
    }

    private async Task<IActionResult> TransitionAsync(DiscussionResource resource, DiscussionThread thread,
        DiscussionActor actor, int version, string status, CancellationToken cancellationToken)
    {
        if (thread.Version != version || !PropertyDiscussionRules.Actions(thread, actor.Key, actor.ManagesTasks).Contains(status))
            return Changed(false);
        List<DiscussionNotificationRecipient> recipients = [];
        foreach (Guid key in new[] { thread.AuthorKey, EditorialTaskRules.For(thread)?.AssigneeKey ?? Guid.Empty }.Distinct())
        {
            if (key != actor.Key && key != Guid.Empty && await CanReceiveAsync(key, resource, thread.EffectiveCulture, cancellationToken).ConfigureAwait(false))
                recipients.Add(new(key, "request-update"));
        }
        bool changed = store.ChangeRequestStatus(resource, thread.ThreadKey, actor, version, thread.Status, status, recipients);
        if (changed) history?.Record(resource, actor.Key, "task-status-changed", thread);
        if (changed && invalidation is not null)
            await invalidation.NotifyAsync(recipients.Select(recipient => recipient.Key)).ConfigureAwait(false);
        return Changed(changed);
    }

    private async Task<DiscussionThread?> ReadThreadAsync(DiscussionResource resource, Guid threadKey, Guid actor,
        CancellationToken cancellationToken)
    {
        DiscussionThread? thread = store.FindThread(resource, threadKey);
        if (thread is not null && !await PropertyDiscussionProjection.CanReadAsync(properties, actor, resource, thread, cancellationToken).ConfigureAwait(false))
            return null;
        return thread;
    }

    private Task<IActionResult> WithThreadAsync(string kind, Guid resourceKey, Guid threadKey, CancellationToken cancellationToken,
        Func<DiscussionResource, DiscussionActor, DiscussionThread, Task<IActionResult>> action) =>
        WithResourceAsync(kind, resourceKey, cancellationToken, async (resource, actor) =>
        {
            DiscussionThread? thread = await ReadThreadAsync(resource, threadKey, actor.Key, cancellationToken).ConfigureAwait(false);
            return thread is null ? NotFound() : await action(resource, actor, thread).ConfigureAwait(false);
        });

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
        bool managesTasks = await access.CanManageTasksAsync(actorKey, cancellationToken).ConfigureAwait(false);
        return await action(resource, new DiscussionActor(actorKey, name, managesTasks)).ConfigureAwait(false);
    }

    private static bool ValidPeopleScope(string? propertyAlias, string? culture, Guid? threadKey, string? resourceCulture) =>
        !(propertyAlias?.Length > 256) && !(culture?.Length > 80) && (culture is null || propertyAlias is not null) &&
        DiscussionRules.ValidCulture(resourceCulture) &&
        (resourceCulture is null || (!threadKey.HasValue && propertyAlias is null));

    /// <summary>Resolve the field, thread or item language people are picked for, and who may read its language.</summary>
    private Task<IActionResult> WithPeopleScopeAsync(string kind, Guid resourceKey, string? propertyAlias, string? culture,
        Guid? threadKey, string? resourceCulture, CancellationToken cancellationToken,
        Func<DiscussionResource, DiscussionActor, DiscussionThread?, Func<Guid, CancellationToken, Task<bool>>, Task<IActionResult>> action) =>
        WithResourceAsync(kind, resourceKey, cancellationToken, async (resource, actor) =>
        {
            string? fieldCulture = null;
            DiscussionThread? thread = null;
            if (threadKey.HasValue)
            {
                thread = await ReadThreadAsync(resource, threadKey.Value, actor.Key, cancellationToken).ConfigureAwait(false);
                if (thread is null) return NotFound();
                fieldCulture = thread.EffectiveCulture;
            }
            else if (propertyAlias is not null)
            {
                PropertyDiscussionTarget? field = properties is null ? null :
                    await properties.ResolveAsync(actor.Key, resource, propertyAlias, culture, cancellationToken).ConfigureAwait(false);
                if (field is null) return NotFound();
                fieldCulture = field.Culture;
            }
            else
            {
                DiscussionResourceLanguages? available = properties is null ? null :
                    await properties.ResourceLanguagesAsync(actor.Key, resource, cancellationToken).ConfigureAwait(false);
                if (available is null) return NotFound();
                if (!available.TryResolve(resourceCulture, out fieldCulture))
                    return BadRequest("Choose an available saved language first.");
            }

            return await action(resource, actor, thread, async (user, token) => fieldCulture is null ||
                (properties is not null && await properties.CanReadAsync(user, fieldCulture, token).ConfigureAwait(false)))
                .ConfigureAwait(false);
        });

    private static bool ValidMentions(IReadOnlyList<Guid>? keys) =>
        keys is null || (keys.Count <= DiscussionRules.MaximumMentions && keys.All(key => key != Guid.Empty));

    private async Task<IReadOnlyList<DiscussionNotificationRecipient>?> ResolveRecipients(DiscussionResource resource,
        Guid sender, IReadOnlyList<Guid>? mentions, IReadOnlyList<Guid> participants, CancellationToken cancellationToken, string? culture = null)
    {
        List<DiscussionNotificationRecipient> recipients = [];
        foreach (Guid key in (mentions ?? []).Distinct().Where(key => key != sender))
        {
            if (!await CanReceiveAsync(key, resource, culture, cancellationToken).ConfigureAwait(false))
                return null;
            recipients.Add(new(key, "mention"));
        }

        foreach (Guid participant in participants.Where(key => key != Guid.Empty && key != sender && !recipients.Any(item => item.Key == key)))
        {
            if (await CanReceiveAsync(participant, resource, culture, cancellationToken).ConfigureAwait(false))
                recipients.Add(new(participant, "reply"));
        }

        return DiscussionNotificationRules.Deduplicate(sender, recipients);
    }

    private IActionResult Changed(bool changed) =>
        changed ? NoContent() : Conflict("The discussion changed or this action is not allowed. Refresh and try again.");

    private async Task<bool> CanReceiveAsync(Guid key, DiscussionResource resource, string? culture,
        CancellationToken cancellationToken) =>
        await access.CanAccessAsync(key, resource, cancellationToken).ConfigureAwait(false) &&
        (culture is null || (properties is not null && await properties.CanReadAsync(key, culture, cancellationToken).ConfigureAwait(false)));

    private async Task<DiscussionThreadResponse> MapAsync(DiscussionResource resource, DiscussionThread thread, DiscussionActor viewer,
        CancellationToken cancellationToken)
    {
        PropertyDiscussionView? view = thread.Property is { } property && properties is not null
            ? new(await properties.DescribeAsync(viewer.Key, resource, property, cancellationToken).ConfigureAwait(false),
                property.RequestType, property.AssigneeName, property.AssigneeKey == viewer.Key, thread.Status,
                PropertyDiscussionRules.Actions(thread, viewer.Key, viewer.ManagesTasks)) : null;
        return new(thread.ThreadKey, thread.AuthorName, thread.Deleted ? string.Empty : thread.Body,
            thread.Resolved, thread.Deleted, thread.Version, thread.CreatedUtc, thread.UpdatedUtc,
            thread.AuthorKey == viewer.Key && !thread.Deleted, view, EditorialTaskRules.View(thread, viewer.Key, viewer.ManagesTasks), thread.ResourceCulture);
    }

    private static DiscussionReplyResponse Map(DiscussionReply reply, Guid viewer) => new(
        reply.ReplyKey, reply.AuthorName, reply.Deleted ? string.Empty : reply.Body, reply.Deleted,
        reply.Version, reply.CreatedUtc, reply.UpdatedUtc, reply.AuthorKey == viewer && !reply.Deleted && reply.ActivityType is null, reply.ActivityType);
}

public sealed record EditorialTaskCreate(string? Title, string? Body, string? Priority, string? DueDate, Guid? AssigneeKey, string? ResourceCulture = null);
public sealed record DiscussionBodyRequest(string? Body, IReadOnlyList<Guid>? MentionedUserKeys = null, PropertyDiscussionInput? Property = null, string? ResourceCulture = null);
public sealed record DiscussionEditRequest(string? Body, int Version);
public sealed record DiscussionResolutionRequest(bool? Resolved, int Version);
public sealed record DiscussionThreadResponse(Guid ThreadKey, string AuthorName, string Body, bool Resolved,
    bool Deleted, int Version, DateTime CreatedUtc, DateTime UpdatedUtc, bool IsAuthor, PropertyDiscussionView? Property = null, EditorialTaskView? Task = null, string? ResourceCulture = null);
public sealed record DiscussionReplyResponse(Guid ReplyKey, string AuthorName, string Body, bool Deleted,
    int Version, DateTime CreatedUtc, DateTime UpdatedUtc, bool IsAuthor, string? ActivityType = null);
