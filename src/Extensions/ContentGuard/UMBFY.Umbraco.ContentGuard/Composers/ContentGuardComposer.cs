using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.ContentGuard.Configuration;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index.Notifications;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index.Persistence;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.ContentGuard.Composers;

public sealed class ContentGuardComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services
            .AddOptions<ContentGuardOptions>()
            .Bind(builder.Config.GetSection(ContentGuardOptions.SectionName))
            .ValidateOnStart();

        builder.Services.AddSingleton<IContentGuardModule, ContentGuardModule>();

        builder.Services.AddSingleton<TraversalLimits>();
        builder.Services.AddSingleton<IElementPropertySchema, UmbracoElementPropertySchema>();
        builder.Services.AddSingleton<IContentDependencyScanner, ContentPickerScanner>();
        builder.Services.AddSingleton<IContentDependencyScanner, MultiNodeTreePickerScanner>();
        builder.Services.AddSingleton<IContentDependencyScanner, MediaPickerScanner>();
        builder.Services.AddSingleton<IContentDependencyScanner, BlockListScanner>();
        builder.Services.AddSingleton<IContentDependencyScanner, BlockGridScanner>();
        builder.Services.AddSingleton<IContentDependencyScanner, RichTextScanner>();
        builder.Services.AddSingleton<IDependencyEngine, DependencyEngine>();

        builder.Services.AddSingleton<IDependencyIndexStore, NPocoDependencyIndexStore>();
        builder.Services.AddSingleton<IDependencyIndexContentEnumerator, UmbracoDependencyIndexContentEnumerator>();
        builder.Services.AddSingleton<IDependencyIndex, DependencyIndex>();

        builder.Services.AddSingleton<IWhereUsedAuthorizationService, WhereUsedAuthorizationService>();
        builder.Services.AddSingleton<IWhereUsedSourceResolver, WhereUsedSourceResolver>();
        builder.Services.AddSingleton<IWhereUsedService, WhereUsedService>();

        builder.AddNotificationAsyncHandler<ContentSavedNotification, ContentGuardContentSavedIndexHandler>();
        builder.AddNotificationAsyncHandler<MediaSavedNotification, ContentGuardMediaSavedIndexHandler>();
        builder.AddNotificationAsyncHandler<ContentMovedToRecycleBinNotification, ContentGuardContentMovedToRecycleBinIndexHandler>();
        builder.AddNotificationAsyncHandler<ContentDeletedNotification, ContentGuardContentDeletedIndexHandler>();
        builder.AddNotificationAsyncHandler<MediaDeletedNotification, ContentGuardMediaDeletedIndexHandler>();
    }
}
