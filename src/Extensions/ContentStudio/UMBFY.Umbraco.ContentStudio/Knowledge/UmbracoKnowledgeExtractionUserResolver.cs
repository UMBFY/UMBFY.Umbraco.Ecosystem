using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentStudio.Knowledge;

public sealed class UmbracoKnowledgeExtractionUserResolver : IKnowledgeExtractionUserResolver
{
    private readonly IUserService _users;

    public UmbracoKnowledgeExtractionUserResolver(IUserService users)
    {
        _users = users ?? throw new ArgumentNullException(nameof(users));
    }

    public async Task<IUser?> ResolveAsync(Guid userKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (userKey == Guid.Empty)
            return null;

        IUser? user = await _users.GetAsync(userKey).ConfigureAwait(false);
        if (user is null || !user.IsApproved || user.IsLockedOut)
            return null;
        return user;
    }
}
