using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.Collaboration.Services;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.Collaboration.Teamwork;

[ApiController]
[Authorize(Policy = "BackOfficeAccess")]
[Route("umbraco/management/api/v1/umbfy/collaboration/discussion-catalog")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DiscussionCatalogController(IDiscussionCatalogStore store, IDiscussionResourceAccess access,
    ICollaborationResourceDisplayNameLookup names, IDiscussionPropertyAccess? properties = null) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? kind = null, [FromQuery] string? status = null,
        [FromQuery] int skip = 0, [FromQuery] int take = 25, CancellationToken cancellationToken = default, [FromQuery] bool mine = false)
    {
        if (User.Identity is not { IsAuthenticated: true } identity || identity.GetUserKey() is not Guid actor || actor == Guid.Empty)
            return Unauthorized();
        if (kind is not (null or "content" or "media") || status is not (null or "open" or "resolved" or "removed") || !DiscussionRules.ValidPage(skip, take))
            return BadRequest("Invalid filter or paging.");

        // Count only authorized results; never expose raw database totals, identifiers or snippets.
        int permitted = 0, offset = 0;
        List<DiscussionCatalogItem> items = [];
        Dictionary<DiscussionResource, bool> permissions = [];
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<DiscussionCatalogCandidate> batch = store.ListCandidates(kind, status, offset, 100);
            foreach (DiscussionCatalogCandidate row in batch)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!permissions.TryGetValue(row.Resource, out bool allowed))
                {
                    allowed = await access.CanAccessAsync(actor, row.Resource, cancellationToken).ConfigureAwait(false);
                    permissions[row.Resource] = allowed;
                }

                if (mine && (EditorialTaskRules.For(row.Thread) is null || row.Thread.Resolved || row.Thread.Deleted ||
                    (row.Thread.AuthorKey != actor && EditorialTaskRules.For(row.Thread)?.AssigneeKey != actor)))
                    continue;
                if (!allowed || !await PropertyDiscussionProjection.CanReadAsync(properties, actor, row.Resource, row.Thread, cancellationToken).ConfigureAwait(false) || permitted++ < skip)
                    continue;
                if (items.Count == take)
                    return Ok(new DiscussionCatalogPage(items, true));

                DiscussionThread thread = row.Thread;
                string preview = thread.Deleted ? "Removed discussion" : thread.Body[..Math.Min(160, thread.Body.Length)];
                items.Add(new(row.Resource.Kind, row.Resource.Key, thread.ThreadKey,
                    names.TryGetDisplayName(row.Resource.ToCollaborationResource()) ?? "Discussion item",
                    preview, thread.AuthorName, thread.Status,
                    thread.CreatedUtc, thread.UpdatedUtc, await PropertyDiscussionProjection.ViewAsync(properties, actor, row.Resource, thread, cancellationToken).ConfigureAwait(false), EditorialTaskRules.View(thread, actor), thread.ResourceCulture));
            }

            if (batch.Count < 100)
                return Ok(new DiscussionCatalogPage(items, false));
            offset += batch.Count;
        }
    }
}

public sealed record DiscussionCatalogItem(string ResourceKind, Guid ResourceKey, Guid ThreadKey, string ResourceName,
    string Preview, string AuthorName, string Status, DateTime CreatedUtc, DateTime UpdatedUtc, PropertyDiscussionView? Property = null, EditorialTaskView? Task = null, string? ResourceCulture = null);
public sealed record DiscussionCatalogPage(IReadOnlyList<DiscussionCatalogItem> Items, bool HasMore);
