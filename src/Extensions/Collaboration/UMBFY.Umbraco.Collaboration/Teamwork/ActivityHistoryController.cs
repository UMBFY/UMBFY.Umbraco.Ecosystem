using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Services;
using UMBFY.Umbraco.Collaboration.Teamwork.Persistence;
using Umbraco.Cms.Core.Services;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.Collaboration.Teamwork;

[ApiController]
[Authorize(Policy = "BackOfficeAccess")]
[Route("umbraco/management/api/v1/umbfy/collaboration/activity")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ActivityHistoryController(ActivityHistoryStore store, ActivityHistorySettings settings,
    IDiscussionResourceAccess access, IDiscussionPropertyAccess properties, IDiscussionStore discussions,
    ICollaborationResourceDisplayNameLookup names, IUserService users, TimeProvider clock,
    IOptionsMonitor<CollaborationOptions> collaboration) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? kind = null, [FromQuery] string? eventType = null,
        [FromQuery] bool mine = false, [FromQuery] DateOnly? from = null, [FromQuery] DateOnly? to = null,
        [FromQuery] int skip = 0, [FromQuery] int take = 25, CancellationToken cancellationToken = default)
    {
        if (User.Identity is not { IsAuthenticated: true } identity || identity.GetUserKey() is not Guid actor || actor == Guid.Empty)
            return Unauthorized();
        if (kind is not (null or "content" or "media") || (eventType is not null && !ActivityHistoryRecorder.ValidEvent(eventType)) ||
            !DiscussionRules.ValidPage(skip, take) || (from is not null && to is not null && from > to) || to == DateOnly.MaxValue)
            return BadRequest("Invalid activity filter or paging.");

        ActivityHistoryOptions policy = settings.Get();
        if (!policy.Enabled || !collaboration.CurrentValue.Enabled) return Ok(new ActivityHistoryPage(false, [], false));
        DateTime cutoff = clock.GetUtcNow().UtcDateTime.AddDays(-policy.RetentionDays);
        if (from is { } start && start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) > cutoff)
            cutoff = start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        DateTime? until = to?.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        List<ActivityHistoryItem> items = [];
        long before = long.MaxValue;
        int permitted = 0;
        Dictionary<Guid, string> editors = [];
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<ActivityHistoryRow> batch = store.List(before, cutoff, until, kind, eventType, mine ? actor : null);
            foreach (ActivityHistoryRow row in batch)
            {
                cancellationToken.ThrowIfCancellationRequested();
                DiscussionResource? resource = DiscussionResource.Create(row.ResourceType, row.ResourceKey);
                if (resource is null || !await access.CanAccessAsync(actor, resource, cancellationToken).ConfigureAwait(false)) continue;
                DiscussionResourceLanguages? languages = await properties.ResourceLanguagesAsync(actor, resource, cancellationToken).ConfigureAwait(false);
                if (languages is null || !languages.TryResolve(row.Culture, out _)) continue;
                if (row.ThreadKey is Guid threadKey)
                {
                    DiscussionThread? thread = discussions.FindThread(resource, threadKey);
                    if (thread is null || thread.Deleted ||
                        !string.Equals(row.Culture, thread.EffectiveCulture, StringComparison.OrdinalIgnoreCase) ||
                        !await PropertyDiscussionProjection.CanReadAsync(properties, actor, resource, thread, cancellationToken).ConfigureAwait(false)) continue;
                }
                if (permitted++ < skip) continue;
                if (items.Count == take) return Ok(new ActivityHistoryPage(true, items, true));
                if (!editors.TryGetValue(row.ActorKey, out string? editor))
                {
                    var user = await users.GetAsync(row.ActorKey).ConfigureAwait(false);
                    editor = user is null ? "Former editor" : CollaborationDisplayName.Sanitize(user.Name);
                    editors[row.ActorKey] = editor;
                }
                items.Add(new(row.ResourceType, row.ResourceKey, languages.IsVariant ? "Variant document" : names.TryGetDisplayName(resource.ToCollaborationResource()) ?? "Editorial item",
                    row.ThreadKey, row.Culture, row.EventType, editor, DateTime.SpecifyKind(row.CreatedUtc, DateTimeKind.Utc)));
            }
            if (batch.Count < 100) return Ok(new ActivityHistoryPage(true, items, false));
            before = batch[^1].Id;
        }
    }
}

public sealed record ActivityHistoryItem(string ResourceKind, Guid ResourceKey, string ResourceName, Guid? ThreadKey,
    string? ResourceCulture, string EventType, string Editor, DateTime CreatedUtc);
public sealed record ActivityHistoryPage(bool Enabled, IReadOnlyList<ActivityHistoryItem> Items, bool HasMore);
