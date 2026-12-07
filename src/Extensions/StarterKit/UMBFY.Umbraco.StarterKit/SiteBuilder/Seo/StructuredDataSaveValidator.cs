using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Seo;

/// <summary>
/// Refuses a save whose "Extra Structured Data" (SEO tab) is not usable JSON-LD, with the reason, so the editor finds
/// out in the backoffice rather than from a search console weeks later. The page itself never renders invalid data
/// (<see cref="UmbfyExtraStructuredData"/> drops it).
/// </summary>
public sealed class StructuredDataSaveValidator : INotificationHandler<ContentSavingNotification>
{
    private const string Category = "Structured data";

    public void Handle(ContentSavingNotification notification)
    {
        foreach (IContent content in notification.SavedEntities)
        {
            if (Error(content) is { } error)
            {
                notification.CancelOperation(new EventMessage(Category, $"\"{content.Name}\" was not saved: {error}", EventMessageType.Error));
                return;
            }
        }
    }

    internal static string? Error(IContent content)
    {
        if (!content.Properties.TryGetValue(SiteBuilderAliases.StructuredDataExtra, out IProperty? property) || property is null)
        {
            return null;
        }

        foreach (IPropertyValue value in property.Values)
        {
            if (UmbfyExtraStructuredData.Parse(value.EditedValue as string).Error is { } error)
            {
                return error;
            }
        }

        return null;
    }
}
