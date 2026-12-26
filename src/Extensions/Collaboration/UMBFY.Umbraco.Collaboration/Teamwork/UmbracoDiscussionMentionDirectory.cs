using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.Collaboration.Teamwork;

public sealed class UmbracoDiscussionMentionDirectory(IUserService users, IDiscussionResourceAccess access)
    : IDiscussionMentionDirectory
{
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
}
