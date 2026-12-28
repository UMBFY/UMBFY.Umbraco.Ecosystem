using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.Collaboration.Teamwork;

public sealed class UmbracoDiscussionMentionDirectory(IUserService users, IDiscussionResourceAccess access)
    : IDiscussionMentionDirectory
{
    private const int BatchSize = 100;

    /// <summary>Permission checks allowed per request, so a large directory cannot turn one call into a full scan.</summary>
    private const int MaximumChecks = 1000;

    public async Task<IReadOnlyList<DiscussionMention>> SearchAsync(Guid sender, DiscussionResource resource,
        string search, CancellationToken cancellationToken)
    {
        // Only expose active editors' sanitized display names, not login names, email addresses
        // or directory totals. Recheck native resource permission on each candidate.
        List<DiscussionMention> result = [];
        foreach (IUser user in users.GetAll(0, 100, out _, "name", Direction.Ascending, filter: search))
        {
            cancellationToken.ThrowIfCancellationRequested();
            string name = CollaborationDisplayName.Sanitize(user.Name);
            if (user.Key == sender || !user.IsApproved || user.IsLockedOut ||
                !name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                !await access.CanAccessAsync(user.Key, resource, cancellationToken).ConfigureAwait(false))
                continue;

            result.Add(new(user.Key, name));
            if (result.Count == 20)
                break;
        }

        return result;
    }

    public async Task<DiscussionAssigneePage> BrowseAssigneesAsync(Guid sender, DiscussionResource resource, string search,
        Guid? after, int take, Func<Guid, CancellationToken, Task<bool>> canRead, CancellationToken cancellationToken)
    {
        List<DiscussionAssignee> items = [];
        bool started = after is null;
        int checks = 0;
        for (long page = 0; ; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IUser[] batch = users.GetAll(page, BatchSize, out _, "name", Direction.Ascending,
                filter: search.Length == 0 ? null : search).ToArray();
            foreach (IUser user in batch)
            {
                if (!started)
                {
                    started = user.Key == after;
                    continue;
                }

                // Umbraco also matches login names and email addresses. Only a match on the shown name may be returned.
                string name = CollaborationDisplayName.Sanitize(user.Name);
                if (user.Key == sender || !user.IsApproved || user.IsLockedOut ||
                    !name.Contains(search, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (++checks > MaximumChecks)
                    return new(items, null, true);

                if (!await access.CanAccessAsync(user.Key, resource, cancellationToken).ConfigureAwait(false) ||
                    !await canRead(user.Key, cancellationToken).ConfigureAwait(false))
                    continue;

                if (items.Count == take)
                    return new(items, items[^1].Key, false);

                items.Add(new(user.Key, name, user.Groups
                    .Select(group => group.Name)
                    .OfType<string>()
                    .Where(group => group.Length > 0)
                    .Order(StringComparer.CurrentCultureIgnoreCase)
                    .ToArray()));
            }

            if (batch.Length < BatchSize)
                return new(items, null, false);
        }
    }
}
