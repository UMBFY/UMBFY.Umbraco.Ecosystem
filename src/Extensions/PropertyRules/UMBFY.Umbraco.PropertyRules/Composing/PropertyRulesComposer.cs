using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.PropertyRules.Caching;
using UMBFY.Umbraco.PropertyRules.Configuration;
using UMBFY.Umbraco.PropertyRules.Domain.Schema;
using UMBFY.Umbraco.PropertyRules.Notifications;
using UMBFY.Umbraco.PropertyRules.Persistence;
using UMBFY.Umbraco.PropertyRules.Schema;
using UMBFY.Umbraco.PropertyRules.Services;
using UMBFY.Umbraco.PropertyRules.Validation;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.PropertyRules.Composing;

/// <summary>
/// Registers everything the package needs.
/// <para>
/// Note what is absent: no Hub registration, no licence context, no portal client, no
/// telemetry sink and no HTTP client. Property Rules is a free standalone package and this
/// composer is the single place that would betray otherwise (ADR-0019 D1).
/// </para>
/// </summary>
public sealed class PropertyRulesComposer : IComposer
{
    /// <inheritdoc />
    public void Compose(IUmbracoBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services
            .AddOptions<PropertyRulesOptions>()
            .Bind(builder.Config.GetSection(PropertyRulesConstants.ConfigurationSection))
            .ValidateDataAnnotations();

        // Singletons: the cache holds state for the process, and the repository and schema
        // provider are stateless over services the CMS itself registers as singletons.
        builder.Services.AddSingleton<IPropertyRuleCache, PropertyRuleCache>();
        builder.Services.AddSingleton<IPropertyRuleRepository, NPocoPropertyRuleRepository>();
        builder.Services.AddSingleton<IContentTypeSchemaProvider, UmbracoContentTypeSchemaProvider>();
        builder.Services.AddSingleton<IPropertyRuleService, PropertyRuleService>();
        builder.Services.AddSingleton<IRuleTransferService, RuleTransferService>();
        builder.Services.AddSingleton<ContentRuleValidator>();
        builder.Services.AddSingleton<IContentRuleValidator>(
            provider => provider.GetRequiredService<ContentRuleValidator>());

        // Distributed invalidation rides Umbraco's own cache refresher infrastructure, so a
        // load-balanced installation needs no extra infrastructure.
        builder.CacheRefreshers().Add<PropertyRulesCacheRefresher>();

        // Publish enforcement. Registered as an async handler so rule evaluation, which
        // reads schema and may hit the database on a cache miss, never blocks a thread.
        builder.AddNotificationAsyncHandler<ContentPublishingNotification, PropertyRulesPublishingHandler>();

        // Schema changes invalidate cached rule sets, which carry aliases resolved from the
        // schema.
        builder.AddNotificationHandler<ContentTypeSavedNotification, PropertyRulesSchemaChangedHandler>();
        builder.AddNotificationHandler<ContentTypeDeletedNotification, PropertyRulesSchemaChangedHandler>();
        builder.AddNotificationHandler<DataTypeSavedNotification, PropertyRulesSchemaChangedHandler>();
    }
}
