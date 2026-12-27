using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Snapshots;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.EnvironmentManager.Security;

/// <summary>
/// Keeps deploying within the start nodes of the person who does it. An item that this site does not have, or no longer
/// has, has no place to check, so it takes access to the whole tree.
/// </summary>
public sealed class ContentScopeAccess(
    IContentService contents,
    IMediaService medias,
    IEntityService entities,
    AppCaches caches)
{
    public bool Allows(IUser user, ContentScope scope) =>
        scope.Documents.Concat(scope.AlsoDocuments).All(key => AllowsDocument(user, key))
        && scope.Media.Concat(scope.AlsoMedia).All(key => AllowsMedia(user, key));

    /// <summary>Also where each item would end up: the other site can have it in a place this person may not change.</summary>
    public bool Allows(IUser user, IEnumerable<EnvironmentDifference> differences)
    {
        foreach (SnapshotItem item in differences.SelectMany(d => new[] { d.Source, d.Target }).OfType<SnapshotItem>())
        {
            if (item.Kind is not (SnapshotItemKind.Content or SnapshotItemKind.Media))
            {
                continue;
            }

            ContentPayload payload = ContentPayload.Parse(item.CanonicalData);
            Func<IUser, Guid, bool> allows = item.Kind == SnapshotItemKind.Media ? AllowsMedia : AllowsDocument;

            // The item itself may be new here, in which case its parent decides; a start node may sit at the root.
            bool allowed = Exists(item.Kind, payload.Key)
                ? allows(user, payload.Key)
                    && (payload.ParentKey is not Guid moved || IsParentOf(item.Kind, payload.Key, moved) || allows(user, moved))
                : allows(user, payload.ParentKey ?? ContentScope.Root);
            if (!allowed)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>A stored snapshot can hold content; that takes the same as deploying it.</summary>
    public bool MayRead(IUser user, EnvironmentSnapshot snapshot) =>
        snapshot.Scope is null
        || (EnvironmentManagerPermissions.Has(user, EnvironmentManagerPermissions.ExecutePromotion) && Allows(user, snapshot.Scope));

    public bool MayRead(IUser user, EnvironmentComparison comparison)
    {
        EnvironmentDifference[] content = comparison.Differences
            .Where(d => d.Kind is SnapshotItemKind.Content or SnapshotItemKind.Media)
            .ToArray();
        return content.Length == 0
            || (EnvironmentManagerPermissions.Has(user, EnvironmentManagerPermissions.ExecutePromotion) && Allows(user, content));
    }

    private bool AllowsDocument(IUser user, Guid key) =>
        key != ContentScope.Root && contents.ByKey(key) is IContent document
            ? user.HasPathAccess(document, entities, caches)
            : user.CalculateContentStartNodeIds(entities, caches)?.Contains(Constants.System.Root) == true;

    private bool AllowsMedia(IUser user, Guid key) =>
        key != ContentScope.Root && medias.ByKey(key) is IMedia media
            ? user.HasPathAccess(media, entities, caches)
            : user.CalculateMediaStartNodeIds(entities, caches)?.Contains(Constants.System.Root) == true;

    private bool Exists(SnapshotItemKind kind, Guid key) =>
        kind == SnapshotItemKind.Media ? medias.ByKey(key) is not null : contents.ByKey(key) is not null;

    /// <summary>Someone whose start node this item is cannot reach its parent, and does not have to when it stays there.</summary>
    private bool IsParentOf(SnapshotItemKind kind, Guid key, Guid parentKey) => kind == SnapshotItemKind.Media
        ? medias.ByKey(key)?.ParentId is int media && medias.ByKey(parentKey)?.Id == media
        : contents.ByKey(key)?.ParentId is int document && contents.ByKey(parentKey)?.Id == document;
}
