using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;

/// <summary>
/// Keeps the Website Settings tree consistent while editors work:
/// <list type="bullet">
/// <item>a new website (Home) gets its own Site Settings automatically;</item>
/// <item>"Website Settings" stays after the websites in the tree;</item>
/// <item>there is only one Website Settings root and one Global Defaults;</item>
/// <item>settings that websites use cannot be deleted or unpublished by accident;</item>
/// <item>the primary domain is checked before it is saved;</item>
/// <item>menus, headers and footers are picked from the same website's settings or Global Defaults.</item>
/// </list>
/// </summary>
public sealed class WebsiteSettingsNotificationHandler :
    INotificationHandler<ContentSavingNotification>,
    INotificationHandler<ContentSavedNotification>,
    INotificationHandler<ContentPublishedNotification>,
    INotificationHandler<ContentMovingToRecycleBinNotification>,
    INotificationHandler<ContentUnpublishingNotification>
{
    private const string Category = "Global Configuration";

    private readonly IWebsiteSettingsProvisioner _provisioner;
    private readonly ILogger<WebsiteSettingsNotificationHandler> _logger;

    public WebsiteSettingsNotificationHandler(IWebsiteSettingsProvisioner provisioner, ILogger<WebsiteSettingsNotificationHandler> logger)
    {
        _provisioner = provisioner;
        _logger = logger;
    }

    public void Handle(ContentSavingNotification notification)
    {
        foreach (IContent content in notification.SavedEntities)
        {
            string alias = content.ContentType.Alias;
            if (alias is SiteBuilderAliases.SiteSettingsDocumentType or SiteBuilderAliases.GlobalSettingsDocumentType &&
                content.GetValue<string>(SiteBuilderAliases.PrimaryDomain) is { Length: > 0 } primary &&
                !string.IsNullOrWhiteSpace(primary) && UmbfySiteDomains.NormalizeOrigin(primary) is null)
            {
                notification.CancelOperation(Error($"\"{primary}\" is not a valid primary domain. Use a domain such as https://www.example.com (no path)."));
                return;
            }

            if (_provisioner.PickScopeProblem(content) is { } scope)
            {
                notification.CancelOperation(Error(scope));
                return;
            }

            if (!content.HasIdentity && alias == SiteBuilderAliases.GlobalSettingsDocumentType && OtherExists(content, alias))
            {
                notification.CancelOperation(Error("There is already a Global Defaults node. Edit that one instead."));
                return;
            }

            if (!content.HasIdentity && alias == SiteBuilderAliases.SettingsRootDocumentType && OtherExists(content, alias))
            {
                notification.CancelOperation(Error("There is already a Global Configuration node."));
                return;
            }

            if (!content.HasIdentity && alias is SiteBuilderAliases.NavigationFolderDocumentType or SiteBuilderAliases.DesignsFolderDocumentType &&
                _provisioner.SiblingFolderExists(content))
            {
                notification.CancelOperation(Error($"This website already has a {content.ContentType.Name} folder. Create the item inside that folder instead."));
                return;
            }

            if (!content.HasIdentity && alias == SiteBuilderAliases.HomeDocumentType &&
                content.Properties.Contains(SiteBuilderAliases.SiteSettings) &&
                string.IsNullOrWhiteSpace(content.GetValue<string>(SiteBuilderAliases.SiteSettings)))
            {
                try
                {
                    IContent settings = _provisioner.CreateSiteSettings(content.Name ?? "Website");
                    content.SetValue(SiteBuilderAliases.SiteSettings, WebsiteSettingsProvisioner.Udi(settings.Key));
                    notification.Messages.Add(new EventMessage(
                        Category,
                        $"Settings \"{settings.Name}\" were created for this site, with Navigation and Designs folders (Content › Global Configuration).",
                        EventMessageType.Info));
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    // Never block creating a page: the site renders with defaults until settings exist.
                    _logger.LogError(ex, "Website Settings could not be created for new site {Name}", content.Name);
                }
            }
        }
    }

    public void Handle(ContentPublishedNotification notification) => EnsureFolders(notification.PublishedEntities);

    /// <summary>
    /// Settings nodes always have their Navigation and Designs folders, also when an editor creates a Site
    /// Settings node by hand; the folders go live with the settings node.
    /// </summary>
    private void EnsureFolders(IEnumerable<IContent> entities)
    {
        foreach (IContent content in entities.Where(c => c.ContentType.Alias is SiteBuilderAliases.SiteSettingsDocumentType or SiteBuilderAliases.GlobalSettingsDocumentType))
        {
            try
            {
                _provisioner.EnsureFolders(content);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger.LogWarning(ex, "Navigation and Designs folders could not be created for {Name}", content.Name);
            }
        }
    }

    public void Handle(ContentSavedNotification notification)
    {
        EnsureFolders(notification.SavedEntities);
        if (notification.SavedEntities.Any(c => c.Level == 1 && c.ContentType.Alias == SiteBuilderAliases.HomeDocumentType))
        {
            try
            {
                _provisioner.EnsureSettingsRootLast();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger.LogWarning(ex, "Could not move Website Settings after the websites");
            }
        }
    }

    public void Handle(ContentMovingToRecycleBinNotification notification)
    {
        foreach (MoveToRecycleBinEventInfo<IContent> move in notification.MoveInfoCollection)
        {
            if (Protection(move.Entity, "deleted") is { } message)
            {
                notification.CancelOperation(Error(message));
                return;
            }
        }
    }

    public void Handle(ContentUnpublishingNotification notification)
    {
        foreach (IContent content in notification.UnpublishedEntities)
        {
            if (Protection(content, "unpublished") is { } message)
            {
                notification.CancelOperation(Error(message));
                return;
            }
        }
    }

    private string? Protection(IContent content, string action)
    {
        switch (content.ContentType.Alias)
        {
            case SiteBuilderAliases.SettingsRootDocumentType:
                return $"Global Configuration holds the settings of every website and cannot be {action}.";
            case SiteBuilderAliases.NavigationFolderDocumentType:
            case SiteBuilderAliases.DesignsFolderDocumentType:
                return $"The {content.Name} folder belongs to its website's settings and cannot be {action}. Delete the items inside it instead.";
            case SiteBuilderAliases.GlobalSettingsDocumentType:
                // Only until the 0.33 upgrade has given every website its values; the upgrade then removes it.
                return $"Global Defaults is still used by websites and cannot be {action}. The Starter Kit upgrade removes it once every website has its values.";
            case SiteBuilderAliases.SiteSettingsDocumentType:
                IReadOnlyList<IContent> sites = _provisioner.SitesUsing(content);
                return sites.Count == 0
                    ? null
                    : $"These settings are used by {string.Join(", ", sites.Select(s => "\"" + s.Name + "\""))} and cannot be {action}. " +
                      "Choose other settings on that site (Home › Configuration) first.";
            default:
                return null;
        }
    }

    private bool OtherExists(IContent content, string alias)
    {
        if (alias == SiteBuilderAliases.SettingsRootDocumentType)
        {
            return _provisioner.FindSettingsRoot() is not null;
        }

        return _provisioner.FindSettingsRoot() is { } root && _provisioner.FindGlobalDefaults(root) is not null;
    }

    private static EventMessage Error(string message) => new(Category, message, EventMessageType.Error);
}
