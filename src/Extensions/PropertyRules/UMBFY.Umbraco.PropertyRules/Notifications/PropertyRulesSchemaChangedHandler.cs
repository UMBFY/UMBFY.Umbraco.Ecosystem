using UMBFY.Umbraco.PropertyRules.Caching;
using UMBFY.Umbraco.PropertyRules.Internal;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.PropertyRules.Notifications;

/// <summary>
/// Evicts a content type's cached rules when its schema changes.
/// <para>
/// Necessary because a cached rule set carries aliases resolved from the schema, and because
/// a property that has just been deleted turns its rules into diagnostics. Without this, an
/// administrator would rename a property and keep seeing the old alias until the cache
/// expired.
/// </para>
/// <para>
/// Deliberately does <em>not</em> delete rules that reference a removed property: an
/// administrator decides that, not the engine (ADR-0019 D5).
/// </para>
/// </summary>
public sealed class PropertyRulesSchemaChangedHandler :
    INotificationHandler<ContentTypeSavedNotification>,
    INotificationHandler<ContentTypeDeletedNotification>,
    INotificationHandler<DataTypeSavedNotification>
{
    private readonly IPropertyRuleCache _cache;

    /// <summary>Creates the handler.</summary>
    public PropertyRulesSchemaChangedHandler(IPropertyRuleCache cache) => _cache = Guard.NotNull(cache);

    /// <inheritdoc />
    public void Handle(ContentTypeSavedNotification notification)
    {
        Guard.NotNull(notification);

        foreach (IContentType contentType in notification.SavedEntities)
        {
            // Compositions mean a saved type can change what another type exposes, so evict
            // this type and anything that composes it. Evicting all is cheaper to reason
            // about than walking the composition graph, and a content type save is rare.
            _cache.Invalidate(contentType.Key);
        }

        _cache.InvalidateAll();
    }

    /// <inheritdoc />
    public void Handle(ContentTypeDeletedNotification notification)
    {
        Guard.NotNull(notification);

        foreach (IContentType contentType in notification.DeletedEntities)
        {
            _cache.Invalidate(contentType.Key);
        }
    }

    /// <inheritdoc />
    public void Handle(DataTypeSavedNotification notification)
    {
        // A data type save can change a property's editor alias, which changes which
        // operators apply. Cached rule sets carry that resolution, so drop them.
        _cache.InvalidateAll();
    }
}
