using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Services;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.Collaboration.Teamwork;

public sealed class UmbracoDiscussionResourceAccess(
    ICollaborationResourceAuthorizationService authorization,
    IContentService contentService,
    IMediaService mediaService,
    IUserService userService) : IDiscussionResourceAccess
{
    public async Task<bool> CanManageTasksAsync(Guid actorKey, CancellationToken cancellationToken) =>
        actorKey != Guid.Empty &&
        await userService.GetAsync(actorKey).ConfigureAwait(false) is { IsApproved: true, IsLockedOut: false } user &&
        user.IsAdmin();

    public async Task<bool> CanAccessAsync(
        Guid actorKey, DiscussionResource resource, CancellationToken cancellationToken)
    {
        if (actorKey == Guid.Empty || DiscussionResource.Create(resource.Kind, resource.Key) is null)
            return false;

        IUser? user = await userService.GetAsync(actorKey).ConfigureAwait(false);
        if (user is null || !user.IsApproved || user.IsLockedOut)
            return false;

        if (!await authorization.CanAccessAsync(
                actorKey.ToString("D"), resource.ToCollaborationResource(), cancellationToken).ConfigureAwait(false))
            return false;

        // Do not resurrect archived discussion data through a recycled or missing resource.
        return resource.Kind switch
        {
            "content" => UmbracoResourceEntityLookup.GetContentByKey(contentService, resource.Key) is { Trashed: false },
            "media" => UmbracoResourceEntityLookup.GetMediaByKey(mediaService, resource.Key) is { Trashed: false },
            _ => false,
        };
    }
}
