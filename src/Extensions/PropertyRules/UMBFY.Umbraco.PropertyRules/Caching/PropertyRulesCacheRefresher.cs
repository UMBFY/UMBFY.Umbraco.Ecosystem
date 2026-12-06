using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Sync;

namespace UMBFY.Umbraco.PropertyRules.Caching;

/// <summary>
/// Carries a rule-cache invalidation between servers. A null
/// <see cref="ContentTypeKey"/> means "evict everything", which is what an import or a
/// bulk delete needs.
/// </summary>
public sealed class PropertyRulesCachePayload
{
    /// <summary>The content type to evict, or null for all.</summary>
    public Guid? ContentTypeKey { get; set; }
}

/// <summary>
/// Distributed invalidation for the rule cache, on Umbraco's own cache refresher
/// infrastructure.
/// <para>
/// This is deliberately not Redis or any other new dependency (ADR-0019): it rides the
/// mechanism the CMS already uses to keep its own caches coherent, so an existing
/// load-balanced installation needs no extra infrastructure to run Property Rules.
/// </para>
/// </summary>
public sealed class PropertyRulesCacheRefresher : PayloadCacheRefresherBase<
    PropertyRulesCacheRefresherNotification,
    PropertyRulesCachePayload>
{
    /// <summary>Refresher id, registered with Umbraco's refresher collection.</summary>
    public static readonly Guid UniqueId = PropertyRulesConstants.CacheRefresherId;

    private readonly IPropertyRuleCache _cache;

    /// <summary>Creates the refresher.</summary>
    public PropertyRulesCacheRefresher(
        AppCaches appCaches,
        IJsonSerializer jsonSerializer,
        IEventAggregator eventAggregator,
        ICacheRefresherNotificationFactory factory,
        IPropertyRuleCache cache)
        : base(appCaches, jsonSerializer, eventAggregator, factory) =>
        _cache = cache;

    /// <inheritdoc />
    public override Guid RefresherUniqueId => UniqueId;

    /// <inheritdoc />
    public override string Name => "UMBFY Property Rules cache";

    /// <inheritdoc />
    public override void Refresh(PropertyRulesCachePayload[] payloads)
    {
        ArgumentNullException.ThrowIfNull(payloads);

        foreach (PropertyRulesCachePayload payload in payloads)
        {
            if (payload.ContentTypeKey is { } key)
            {
                _cache.InvalidateLocal(key);
            }
            else
            {
                _cache.InvalidateAllLocal();
            }
        }

        base.Refresh(payloads);
    }

    /// <inheritdoc />
    public override void RefreshAll()
    {
        _cache.InvalidateAllLocal();
        base.RefreshAll();
    }
}

/// <summary>Notification raised when the rule cache is refreshed.</summary>
public sealed class PropertyRulesCacheRefresherNotification : CacheRefresherNotification
{
    /// <summary>Creates the notification.</summary>
    public PropertyRulesCacheRefresherNotification(object messageObject, MessageType messageType)
        : base(messageObject, messageType)
    {
    }
}
