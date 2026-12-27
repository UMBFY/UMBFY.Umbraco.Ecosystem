using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.Collaboration.Services;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.Collaboration.Teamwork;

[ApiController]
[Authorize(Policy = "BackOfficeAccess")]
[Route("umbraco/management/api/v1/umbfy/collaboration/tasks")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class EditorialTasksController(IEditorialTaskStore tasks, IDiscussionResourceAccess access,
    ICollaborationResourceDisplayNameLookup names, IDiscussionPropertyAccess properties) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string scope = "assigned", [FromQuery] string? status = null,
        [FromQuery] string? search = null, [FromQuery] string? overdueBefore = null,
        [FromQuery] int skip = 0, [FromQuery] int take = 25, CancellationToken cancellationToken = default)
    {
        if (User.Identity is not { IsAuthenticated: true } identity || identity.GetUserKey() is not Guid actor || actor == Guid.Empty)
            return Unauthorized();
        if (scope is not ("assigned" or "created" or "all") ||
            status is not (null or "active" or "open" or "in-progress" or "awaiting-review" or "resolved" or "cancelled") ||
            search?.Length > 80 || !DiscussionRules.ValidPage(skip, take) ||
            (overdueBefore is not null && !DateOnly.TryParseExact(overdueBefore, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)))
            return BadRequest("Invalid task filters.");
        List<DiscussionCatalogItem> items = [];
        Dictionary<DiscussionResource, bool> permissions = [];
        bool managesTasks = await access.CanManageTasksAsync(actor, cancellationToken).ConfigureAwait(false);
        int permitted = 0, offset = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var batch = tasks.ListTasks(actor, scope, status, search?.Trim(), overdueBefore, offset, 100);
            foreach (DiscussionCatalogCandidate row in batch)
            {
                cancellationToken.ThrowIfCancellationRequested();
                DiscussionThread thread = row.Thread;
                if (EditorialTaskRules.View(thread, actor, managesTasks) is not { } view ||
                    (scope == "assigned" && !view.IsAssignee) || (scope == "created" && !view.IsCreator) ||
                    (!view.IsAssignee && !view.IsCreator)) continue;
                if (!permissions.TryGetValue(row.Resource, out bool allowed))
                {
                    allowed = await access.CanAccessAsync(actor, row.Resource, cancellationToken).ConfigureAwait(false);
                    permissions[row.Resource] = allowed;
                }
                if (!allowed || !await PropertyDiscussionProjection.CanReadAsync(properties, actor, row.Resource, thread, cancellationToken).ConfigureAwait(false))
                    continue;
                if (permitted++ < skip) continue;
                if (items.Count == take) return Ok(new DiscussionCatalogPage(items, true));
                items.Add(new(row.Resource.Kind, row.Resource.Key, thread.ThreadKey,
                    names.TryGetDisplayName(row.Resource.ToCollaborationResource()) ?? "Task resource",
                    view.Title, thread.AuthorName, thread.Status, thread.CreatedUtc, thread.UpdatedUtc,
                    await PropertyDiscussionProjection.ViewAsync(properties, actor, row.Resource, thread, cancellationToken, managesTasks).ConfigureAwait(false), view, thread.ResourceCulture));
            }
            if (batch.Count < 100) return Ok(new DiscussionCatalogPage(items, false));
            offset += batch.Count;
        }
    }
}
